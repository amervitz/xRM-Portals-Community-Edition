/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.ServiceBusInvalidation
{
	using System;
	using Adxstudio.Xrm.Threading;

	/// <summary>
	/// A continuous job for consuming the Service Bus topic.
	/// </summary>
	public class ServiceBusJob : FluentSchedulerJob
	{
		/// <summary>
		/// The mutex lock.
		/// </summary>
		private static readonly object JobLock = new object();

		/// <summary>
		/// The Service Bus job manager.
		/// </summary>
		public ServiceBusJobManager Manager { get; private set; }

		/// <summary>
		/// Initializes a new instance of the <see cref="ServiceBusJob" /> class.
		/// </summary>
		/// <param name="manager">The Service Bus job manager.</param>
		public ServiceBusJob(ServiceBusJobManager manager)
		{
			this.Manager = manager;
		}

		/// <summary>
		/// The body.
		/// </summary>
		/// <param name="id">The activity id.</param>
		protected override void ExecuteInternal(Guid id)
		{
			bool isSearchSubscription = this.Manager.Settings.SubscriptionType == ServiceBusSubscriptionType.SearchSubscription;

			// Received messages are deleted from the subscription, and each is checked against the portal's
			// organization. Without it, valid messages would be discarded, so they are left in the
			// subscription until the organization can be retrieved.
			var organizationId = this.Manager.OrganizationId;

			if (organizationId == Guid.Empty)
			{
				ADXTrace.Instance.TraceWarning(TraceCategory.Application, "Skipping the Service Bus receive: the portal's organization could not be retrieved.");
				return;
			}

			var receiver = this.Manager.Receiver;

			if (receiver != null)
			{
				lock (JobLock)
				{
					try
					{
						ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Subscription = '{0}'", receiver.EntityPath));

						// take N at a time
						var messages = receiver
							.ReceiveMessagesAsync(this.Manager.Settings.ReceiveBatchMessageCount, this.Manager.Settings.ReceiveBatchServerWaitTime);

						foreach (var message in ServiceBusJobManager.Wait(messages))
						{
							// The batch is already deleted from the subscription, so an error in one message must not
							// stop the others from being queued.
							try
							{
								var crmSubscriptionMessage = CrmSubscriptionMessageFactory.Create(message, organizationId);

								if (crmSubscriptionMessage != null)
								{
									NotificationUpdateManager.Instance.UpdateNotificationMessageTable(crmSubscriptionMessage, isSearchSubscription);
								}
							}
							catch (Exception e)
							{
								ADXTrace.Instance.TraceError(TraceCategory.Application, string.Format("Could not queue MessageId: {0}. {1}", message.MessageId, e));
							}
						}
					}
					catch (Exception e)
					{
						this.Manager.Reset();
						ADXTrace.Instance.TraceInfo(TraceCategory.Application, e.ToString());
					}
				}
			}
		}
	}
}
