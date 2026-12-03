/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Adxstudio.Xrm.EventHubBasedInvalidation
{
	/// <summary>
	/// Queues the received notifications until the cache invalidation job processes them.
	/// </summary>
	public class NotificationUpdateManager
	{
		private static volatile NotificationUpdateManager instance;
		private static readonly object syncRoot = new object();
		private static readonly object metadataFlagLock = new object();
		private bool metadataFlag;
		private readonly ConcurrentQueue<EntityRecordMessage> cacheQueue = new ConcurrentQueue<EntityRecordMessage>();
		private readonly ConcurrentQueue<EntityRecordMessage> searchQueue = new ConcurrentQueue<EntityRecordMessage>();

		/// <summary>
		/// Thread safe accessor to the Metadata Dirty Cache Entry
		/// </summary>
		internal bool MetadataDirty
		{
			get
			{
				lock (metadataFlagLock)
				{
					return this.metadataFlag;
				}
			}
			set
			{
				lock (metadataFlagLock)
				{
					this.metadataFlag = value;
				}
			}
		}

		/// <summary>
		/// private constructor
		/// </summary>
		private NotificationUpdateManager()
		{
		}

		/// <summary>
		/// Gets the instance of this class
		/// </summary>
		public static NotificationUpdateManager Instance
		{
			get
			{
				if (NotificationUpdateManager.instance == null)
				{
					lock (syncRoot)
					{
						if (NotificationUpdateManager.instance == null)
							NotificationUpdateManager.instance = new NotificationUpdateManager();
					}
				}

				return NotificationUpdateManager.instance;
			}
		}

		/// <summary>
		/// Queues a received notification for invalidation, if it concerns a table that the portal uses.
		/// </summary>
		/// <param name="crmSubscriptionMessage">Message to queue</param>
		/// <param name="isSearchIndexInvalidationMessage">Whether the message was received from the search subscription</param>
		internal void UpdateNotificationMessageTable(ICrmSubscriptionMessage crmSubscriptionMessage, bool isSearchIndexInvalidationMessage = false)
		{
			if (crmSubscriptionMessage is MetadataMessage)
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Found a MetaData Change {0} in messageId: {1}.", crmSubscriptionMessage.MessageName, crmSubscriptionMessage.MessageId));

				// Set first, so the metadata refresh still happens if reloading the table list below fails.
				this.MetadataDirty = true;

				// A publish can add search views, so reload the list of search-enabled tables. If this fails, the
				// current list is kept.
				WebAppConfigurationProvider.GetPortalEntityList();
				return;
			}

			var message = crmSubscriptionMessage as EntityRecordMessage;

			if (message == null)
			{
				return;
			}

			if (!IsUsedByPortal(message))
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Ignoring MessageId: {0} for entity: {1}, which the portal doesn't use.", message.MessageId, message.EntityName));
				return;
			}

			ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Queuing MessageId: {0} with entity: {1} and message name: {2} for {3} invalidation.", message.MessageId, message.EntityName, message.MessageName, isSearchIndexInvalidationMessage ? "search index" : "cache"));

			(isSearchIndexInvalidationMessage ? this.searchQueue : this.cacheQueue).Enqueue(message);
		}

		/// <summary>
		/// Removes and returns the queued notifications in the order they were received. Repeated changes to a
		/// record are collapsed into one.
		/// </summary>
		/// <param name="isSearchIndexInvalidation">Whether to return the search subscription's notifications.</param>
		/// <returns>The notifications.</returns>
		internal List<EntityRecordMessage> TakeMessages(bool isSearchIndexInvalidation)
		{
			var queue = isSearchIndexInvalidation ? this.searchQueue : this.cacheQueue;
			var result = new List<EntityRecordMessage>();
			var positions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			EntityRecordMessage message;

			while (queue.TryDequeue(out message))
			{
				// Relationship changes are always kept.
				if (message is AssociateDisassociateMessage)
				{
					result.Add(message);
					continue;
				}

				// Repeated changes to a record need only one invalidation. The latest change is kept, at the position
				// of the first, because it has the record's current primary name.
				var key = string.Join(":", message.MessageName, message.EntityName, message.ObjectId);
				int position;

				if (positions.TryGetValue(key, out position))
				{
					result[position] = message;
				}
				else
				{
					positions.Add(key, result.Count);
					result.Add(message);
				}
			}

			return result;
		}

		/// <summary>
		/// Returns whether the message concerns a table that the portal has queried.
		/// </summary>
		/// <param name="message">The message.</param>
		/// <returns>True if the portal uses the target table, or for a relationship change, any related table.</returns>
		private static bool IsUsedByPortal(EntityRecordMessage message)
		{
			var portalUsedEntities = WebAppConfigurationProvider.PortalUsedEntities;
			var association = message as AssociateDisassociateMessage;

			return portalUsedEntities.ContainsKey(message.EntityName)
				|| (association != null && association.RelatedEntities.Any(related => portalUsedEntities.ContainsKey(related.LogicalName)));
		}
	}
}
