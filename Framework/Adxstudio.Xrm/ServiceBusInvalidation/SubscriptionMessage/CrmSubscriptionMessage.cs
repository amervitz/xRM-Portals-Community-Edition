/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.ServiceBusInvalidation
{
	using System;

	/// <summary>
	/// Class used for storing message information from an Azure Topic subscription
	/// </summary>
	public abstract class CrmSubscriptionMessage : ICrmSubscriptionMessage
	{
		private MessageType messageType;

		public CrmSubscriptionMessage()
		{
			this.Received = DateTime.UtcNow;
		}

		/// <summary>
		/// Sets the timestamps used for latency telemetry.
		/// </summary>
		/// <param name="operationCreatedOn">Time in UTC when Dataverse created the operation that posted the message.</param>
		/// <param name="enqueuedTopicTimeUtc">Time in UTC when the message was enqueued in the topic.</param>
		internal void AppendProperties(DateTime operationCreatedOn, DateTime enqueuedTopicTimeUtc)
		{
			// The Dataverse times measure Dataverse's part: from when it created the operation to when the
			// message reached the topic. The Topic times measure the wait in the subscription.
			this.EnqueuedDataverseTimeUtc = operationCreatedOn;
			this.DequeuedDataverseTimeUtc = enqueuedTopicTimeUtc;
			this.EnqueuedTopicTimeUtc = enqueuedTopicTimeUtc;
			this.DequeuedTopicTimeUtc = this.Received;
		}

		/// <summary>
		/// Returns true if the properties are all present, otherwise false
		/// </summary>
		internal bool IsValid
		{
			get { return this.ValidMessage; }
		}

		public DateTime Received { get; }

		/// <summary>
		/// Time in UTC in which the message was enqueued in the Topic
		/// </summary>
		public DateTime EnqueuedTopicTimeUtc { get; private set; }

		/// <summary>
		/// Time in UTC in which the message was dequeued from the Topic
		/// </summary>
		public DateTime DequeuedTopicTimeUtc { get; private set; }

		/// <summary>
		/// Time in UTC in which Dataverse created the operation that posted the message
		/// </summary>
		public DateTime EnqueuedDataverseTimeUtc { get; private set; }

		/// <summary>
		/// Time in UTC in which Dataverse posted the message to the Topic
		/// </summary>
		public DateTime DequeuedDataverseTimeUtc { get; private set; }

		/// <summary>
		/// OrganizationId
		/// </summary>
		public Guid OrganizationId { get; set; }

		/// <summary>
		/// MessageId
		/// </summary>
		public Guid MessageId { get; set; }

		/// <summary>
		/// MessageName
		/// 	Create, Update, Delete, Associate, MetadataChange, Disassociate
		/// </summary>
		public string MessageName { get; set; }

		/// <summary>
		/// Returns true if the properties are all present, otherwise false
		/// </summary>
		protected virtual bool ValidMessage
		{
			get
			{
				return this.OrganizationId != default(Guid)
						&& !string.IsNullOrEmpty(this.MessageName);
			}
		}

		/// <summary>
		/// Returns the message type
		/// </summary>
		public MessageType MessageType
		{
			get
			{
				if (this.messageType == MessageType.Unknown)
					if (!Enum.TryParse(this.MessageName, true, out messageType))
						this.messageType = MessageType.Other;

				return messageType;
			}
		}
	}
}
