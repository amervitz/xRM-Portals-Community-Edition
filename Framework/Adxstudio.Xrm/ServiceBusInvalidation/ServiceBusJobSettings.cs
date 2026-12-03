/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.ServiceBusInvalidation
{
	using System;
	using System.Configuration;
	using Azure.Messaging.ServiceBus.Administration;

	/// <summary>
	/// Settings for the <see cref="ServiceBusJob"/>.
	/// </summary>
	public class ServiceBusJobSettings
	{
		/// <summary>
		/// The Service Bus connection string.
		/// </summary>
		public string ConnectionString { get; set; }

		/// <summary>
		/// The interval between running the job in seconds.
		/// </summary>
		public int JobInterval { get; set; }

		/// <summary>
		/// The subscription settings. For search we create one instance per webapp and for cache we create one subscription per instance of the webapp.
		/// </summary>
		public CreateSubscriptionOptions Subscription { get; set; }

		/// <summary>
		/// The flag indicating that the subscription should be re-created at application startup."
		/// </summary>
		public bool RecreateSubscription { get; set; }

		/// <summary>
		/// The message count of the Service Bus batch request.
		/// </summary>
		public int ReceiveBatchMessageCount { get; set; }

		/// <summary>
		/// The maximum time to wait for the first message when the subscription is empty. Must be greater than zero.
		/// </summary>
		public TimeSpan ReceiveBatchServerWaitTime { get; set; }

		/// <summary>
		/// Indicates that the Service Bus settings are configured.
		/// </summary>
		public bool IsEnabled
		{
			get
			{
				return this.Subscription != null
					&& !string.IsNullOrWhiteSpace(this.ConnectionString)
					&& !string.IsNullOrWhiteSpace(this.Subscription.SubscriptionName)
					&& !string.IsNullOrWhiteSpace(this.Subscription.TopicName);
			}
		}

		/// <summary>
		/// Type of the subscription.
		/// </summary>
		public ServiceBusSubscriptionType SubscriptionType { get; set; }

		/// <summary>
		/// Initializes a new instance of the <see cref="ServiceBusJobSettings" /> class.
		/// </summary>
		/// <param name="subscriptionName">Name of the subscription.</param>
		/// <param name="subscriptionType">Type of subscription.</param>
		public ServiceBusJobSettings(string subscriptionName, ServiceBusSubscriptionType subscriptionType)
		{
			this.SubscriptionType = subscriptionType;
			subscriptionName = subscriptionName == null ? null : subscriptionName.Substring(0, Math.Min(subscriptionName.Length, 50));
			var topicPath = "adxportaltopic";
			var connectionStringCollection = ConfigurationManager.ConnectionStrings["ServiceBus"];
			var connectionString = connectionStringCollection != null ? connectionStringCollection.ConnectionString : null;

			var isCache = subscriptionType == ServiceBusSubscriptionType.CacheSubscription;

			// The cache starts empty, so an instance's cache subscription is recreated at startup and earlier
			// messages are discarded. The search index persists and its subscription is shared by the site's
			// instances, so it is reused: changes made while instances restart are still applied.
			this.RecreateSubscription = isCache;
			this.JobInterval = 2;
			this.ReceiveBatchMessageCount = 100;
			this.ReceiveBatchServerWaitTime = TimeSpan.FromMilliseconds(500);
			this.ConnectionString = connectionString;

			if (!string.IsNullOrWhiteSpace(topicPath) && !string.IsNullOrWhiteSpace(subscriptionName))
			{
				this.Subscription = new CreateSubscriptionOptions(topicPath, subscriptionName)
				{
					EnableDeadLetteringOnFilterEvaluationExceptions = true,
					DeadLetteringOnMessageExpiration = false,
					EnableBatchedOperations = true,
					MaxDeliveryCount = 4000, // for debugging

					// Keep an abandoned subscription from filling the topic, for example after a portal instance
					// is removed or renamed. A running portal receives every 2 seconds, which keeps its
					// subscriptions active. The search subscription keeps a week of changes for a site that is
					// stopped, because the search index isn't rebuilt at startup.
					AutoDeleteOnIdle = isCache ? TimeSpan.FromHours(1) : TimeSpan.FromDays(7),
					DefaultMessageTimeToLive = isCache ? TimeSpan.FromDays(1) : TimeSpan.FromDays(7),
				};
			}
		}
	}

	/// <summary>
	/// All different types of subscriptions.
	/// </summary>
	public enum ServiceBusSubscriptionType
	{
		CacheSubscription,
		SearchSubscription
	}
}
