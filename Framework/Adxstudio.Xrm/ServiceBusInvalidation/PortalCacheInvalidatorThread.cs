/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

using System;
using System.Collections.Generic;
using System.Linq;
using Adxstudio.Xrm.AspNet;
using Adxstudio.Xrm.AspNet.PortalBus;
using Adxstudio.Xrm.Caching;
using Adxstudio.Xrm.Search;
using Adxstudio.Xrm.Cms;
using Adxstudio.Xrm.Core.Flighting;
using Adxstudio.Xrm.Configuration;
using Adxstudio.Xrm.IO;
using Microsoft.Owin;
using Polly;
using Adxstudio.Xrm.Threading;
using Microsoft.Xrm.Client.Services.Messages;
using Microsoft.Xrm.Sdk;

namespace Adxstudio.Xrm.ServiceBusInvalidation
{
	public class PortalCacheInvalidatorThread
	{
		private static readonly bool timeTrackingTelemetry = WebAppConfigurationProvider.GetTimeTrackingTelemetryString();
		private static readonly Lazy<PortalCacheInvalidatorThread> instance = new Lazy<PortalCacheInvalidatorThread>(() => new PortalCacheInvalidatorThread());
		private readonly Lazy<ResiliencePipeline> retryPolicy = new Lazy<ResiliencePipeline>(GetRetryPolicy);
		private static object mutexLockObject = new object();

		/// <summary>
		/// Gets the instance of this class
		/// </summary>
		public static PortalCacheInvalidatorThread Instance
		{
			get { return instance.Value; }
		}

		/// <summary>
		/// private constructor
		/// </summary>
		private PortalCacheInvalidatorThread() { }

		/// <summary>
		/// This is the 'Run' function for this thread.
		/// </summary>
		public void Run(CrmDbContext context, Guid websiteId)
		{
			lock (mutexLockObject)
			{
				ADXTrace.Instance.TraceVerbose(TraceCategory.Application, string.Format("Cache Invalidation lock acquired "));

				// we want to happen this in lock state since order of update is important
				this.InvalidateEntityRecordCache();
				this.InvalidateMetadataCache();

				ADXTrace.Instance.TraceVerbose(TraceCategory.Application, string.Format("Cache Invalidation lock released "));
			}
		}

		/// <summary>
		/// Invalidates the cache, then the search index, for the queued notifications.
		/// </summary>
		private void InvalidateEntityRecordCache()
		{
			this.InvalidateEntityRecordCache(NotificationUpdateManager.Instance.TakeMessages(false), false);
			this.InvalidateEntityRecordCache(NotificationUpdateManager.Instance.TakeMessages(true), true);
		}

		/// <summary>
		/// Posts the notifications, converted to portal cache messages, to the cache or search index.
		/// </summary>
		/// <param name="messages">The notifications, in the order they were received.</param>
		/// <param name="isSearchIndexInvalidation">Whether to invalidate the search index rather than the cache.</param>
		private void InvalidateEntityRecordCache(List<EntityRecordMessage> messages, bool isSearchIndexInvalidation)
		{
			if (!messages.Any())
				return;

			ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Invalidating the {0} for {1} notifications.", isSearchIndexInvalidation ? "search index" : "cache", messages.Count));

			var convertedMessages = messages.Select(message => NotificationMessageTransformer.Instance.Convert(message)).ToList();
			var failed = this.PostRequest(convertedMessages, false, isSearchIndexInvalidation);

			var invalidatedMessages = messages.Where((message, index) => !failed.Contains(convertedMessages[index])).ToList();

			if (invalidatedMessages.Any() && PortalCacheInvalidatorThread.timeTrackingTelemetry)
			{
				this.LogTimeTelemetry(DateTime.UtcNow, invalidatedMessages);
			}
		}

		/// <summary>
		/// Logs how long changes took to reach the portal and be invalidated.
		/// </summary>
		/// <param name="pushedToCache">When the invalidation completed.</param>
		/// <param name="messages">The notifications invalidated successfully.</param>
		private void LogTimeTelemetry(DateTime pushedToCache, IEnumerable<EntityRecordMessage> messages)
		{
			var entries = messages
				.Where(message => message.EnqueuedDataverseTimeUtc != default(DateTime))
				.Select(message => new TimeTrackingEntry(message.EntityName, pushedToCache, message.EnqueuedDataverseTimeUtc, message.Received));

			foreach (var traceEntry in entries)
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application,
					string.Format("Overall the '{0}' change took {1} to propagate. Message to reach portal through Azure: {2}. Invalidation: {3}",
					traceEntry.EntityLogicalName,
					traceEntry.OverallDelta,
					traceEntry.AzureProcessingDelta,
					traceEntry.InvalidationDelta));
			}
		}

		/// <summary>
		/// Handling for invalidating adx metadata cache
		/// </summary>
		private void InvalidateMetadataCache()
		{
			// short circuit exit
			if (!NotificationUpdateManager.Instance.MetadataDirty)
				return;

			NotificationUpdateManager.Instance.MetadataDirty = false;
			this.PostRequest(new[] { NotificationMessageTransformer.Instance.CreateMetadataMessage() }, true);
		}

		/// <summary>
		/// Posts notifications of entity changes, table by table. A failed notification doesn't stop the others.
		/// </summary>
		/// <param name="messages">List of Notification messages</param>
		/// <param name="isMetadataChangeMessage">True if it is a metadata change notification.</param>
		/// <param name="isSearchIndexInvalidation">True for search index invalidation and false for cache invalidation.</param>
		/// <returns>The notifications whose invalidation failed.</returns>
		private HashSet<PluginMessage> PostRequest(IEnumerable<PluginMessage> messages, bool isMetadataChangeMessage, bool isSearchIndexInvalidation = false)
		{
			var failed = new HashSet<PluginMessage>();
			var batchedMessages = messages
				.Where(mesg => mesg != null)
				.GroupBy(mesg => mesg.Target == null ? string.Empty : mesg.Target.LogicalName);

			foreach (var batchedmessage in batchedMessages)
			{
				try
				{
					failed.UnionWith(this.PostTableRequest(batchedmessage, isMetadataChangeMessage, isSearchIndexInvalidation));
				}
				catch (Exception e)
				{
					ADXTrace.Instance.TraceError(TraceCategory.Application, string.Format("Could not invalidate the {0} for entity: '{1}'. {2}", isSearchIndexInvalidation ? "search index" : "cache", batchedmessage.Key, e));
					failed.UnionWith(batchedmessage);
				}
			}

			return failed;
		}

		/// <summary>
		/// Posts the notifications for one table. A failed notification is logged, and the others are still posted.
		/// </summary>
		/// <param name="batchedmessage">The table's notifications.</param>
		/// <param name="isMetadataChangeMessage">True if it is a metadata change notification.</param>
		/// <param name="isSearchIndexInvalidation">True for search index invalidation and false for cache invalidation.</param>
		/// <returns>The notifications whose invalidation failed.</returns>
		private List<PluginMessage> PostTableRequest(IGrouping<string, PluginMessage> batchedmessage, bool isMetadataChangeMessage, bool isSearchIndexInvalidation)
		{
			var failed = new List<PluginMessage>();
			var batchedPluginMessage = new List<KeyValuePair<PluginMessage, OrganizationServiceCachePluginMessage>>();
			var searchInvalidationDatum = new Dictionary<Guid, SearchIndexBuildRequest.SearchIndexInvalidationData>();

			foreach (var changedItem in batchedmessage)
			{
				try
				{
					if (changedItem.Target != null)
					{
						ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Posting Request for message with Entity: {0} and ChangeType: {1}", changedItem.Target.LogicalName, changedItem.MessageName));
					}

					var restartMessage = new ApplicationRestartPortalBusMessage();

					// Conversion to OrganizationServiceCachePluginMessage type
					var message = new OrganizationServiceCachePluginMessage();
					message.MessageName = changedItem.MessageName;
					message.RelatedEntities = changedItem.RelatedEntities;
					message.Relationship = changedItem.Relationship;
					message.Target = changedItem.Target;

					if (restartMessage.Validate(changedItem))
					{
						// The restart messages should be processed only once when the message is received from Cache subscription.
						if (!isSearchIndexInvalidation)
						{
							// restart the web application
							var task = restartMessage.InvokeAsync(new OwinContext()).WithCurrentCulture();
							task.GetAwaiter().GetResult();
							SearchIndexBuildRequest.ProcessMessage(message);
						}
					}
					else
					{
						if (!isSearchIndexInvalidation && FeatureCheckHelper.IsFeatureEnabled(FeatureNames.CmsEnabledSearching) && message.Target != null && message.Target.Id != Guid.Empty)
						{
							// Get relevant info for search index invalidation from content map before cache invalidation
							// MUST OCCUR BEFORE CACHE INVALIDATION
							if (!searchInvalidationDatum.ContainsKey(message.Target.Id))
							{
								searchInvalidationDatum.Add(message.Target.Id, GetSearchIndexInvalidationData(message));
							}
						}
						batchedPluginMessage.Add(new KeyValuePair<PluginMessage, OrganizationServiceCachePluginMessage>(changedItem, message));
					}
				}
				catch (Exception e)
				{
					this.TraceFailure(batchedmessage.Key, isSearchIndexInvalidation, e);
					failed.Add(changedItem);
				}
			}

			if (batchedPluginMessage.Count > 0)
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Posting {0} Invalidation Requests for {1} with Count {2}", isSearchIndexInvalidation ? "Search Index" : "Cache", batchedmessage.Key, batchedPluginMessage.Count));
			}

			// Each message is posted separately: a batched message only removes the first message's records from the cache.
			foreach (var item in batchedPluginMessage)
			{
				try
				{
					if (isMetadataChangeMessage)
					{
						// Invalidate both search index as well as cache
						try
						{
							this.InvalidateSearchIndex(item.Value, searchInvalidationDatum);
						}
						catch (Exception e)
						{
							// Even if exception occurs, we still need to invalidate cache, hence cathing exception here and logging error.
							ADXTrace.Instance.TraceError(TraceCategory.Exception, e.ToString());
						}
						this.InvalidateCache(item.Value);
					}
					else if (isSearchIndexInvalidation)
					{
						this.InvalidateSearchIndex(item.Value, searchInvalidationDatum);
					}
					else
					{
						this.InvalidateCache(item.Value);
					}
				}
				catch (Exception e)
				{
					this.TraceFailure(batchedmessage.Key, isSearchIndexInvalidation, e);
					failed.Add(item.Key);
				}
			}

			return failed;
		}

		private void TraceFailure(string entityName, bool isSearchIndexInvalidation, Exception e)
		{
			ADXTrace.Instance.TraceError(TraceCategory.Application, string.Format("Could not invalidate the {0} for a notification for entity: '{1}'. {2}", isSearchIndexInvalidation ? "search index" : "cache", entityName, e));
		}

		private void InvalidateCache(OrganizationServiceCachePluginMessage message)
		{
			retryPolicy.Value.Execute(() => CacheInvalidation.ProcessMessage(message));
		}

		private void InvalidateSearchIndex(OrganizationServiceCachePluginMessage message, Dictionary<Guid, SearchIndexBuildRequest.SearchIndexInvalidationData> searchInvalidationDatum)
		{
			if (message.Target == null || SearchMetadataCache.Instance.SearchEnabledEntities.Contains(message.Target.LogicalName))
			{
				SearchIndexBuildRequest.SearchIndexInvalidationData searchInvalidationData = null;

				if (message.Target != null)
				{
					searchInvalidationDatum.TryGetValue(message.Target.Id, out searchInvalidationData);
				}

				retryPolicy.Value.Execute(() => SearchIndexBuildRequest.ProcessMessage(message, searchInvalidationData, CrmChangeTrackingManager.Instance.OrganizationServiceContext));
			}
		}

		/// <summary>
		/// Receives response
		/// </summary>
		/// <param name="request"></param>

		private void MonitorSystemState()
		{
			// Something to see when the last cache was invalidated / change notification observed
			throw new NotImplementedException();
		}

        private SearchIndexBuildRequest.SearchIndexInvalidationData GetSearchIndexInvalidationData(OrganizationServiceCachePluginMessage message)
        {
            if (message.Target == null || string.IsNullOrEmpty(message.Target.LogicalName) || message.Target.Id == Guid.Empty)
            {
                return null;
            }

            var searchIndexInvalidationData  = new SearchIndexBuildRequest.SearchIndexInvalidationData();

            IContentMapProvider contentMapProvider = AdxstudioCrmConfigurationManager.CreateContentMapProvider();
            contentMapProvider.Using(contentMap =>
            {
                if (message.Target.LogicalName == "adx_webpage")
                {
                    WebPageNode webPageNode;

                    if (contentMap.TryGetValue(new EntityReference(message.Target.LogicalName, message.Target.Id), out webPageNode))
                    {
                        searchIndexInvalidationData.PartialUrl = webPageNode.PartialUrl;

                        if (webPageNode.Parent != null)
                        {
                            searchIndexInvalidationData.ParentPage = new EntityReference("adx_webpage", webPageNode.Parent.Id);
                        }

                        if (webPageNode.Website != null)
                        {
                            searchIndexInvalidationData.Website = new EntityReference("adx_website", webPageNode.Website.Id);
                        }

                        if (webPageNode.PublishingState != null)
                        {
                            searchIndexInvalidationData.PublishingState = new EntityReference("adx_publishingstate", webPageNode.PublishingState.Id);
                        }
					}
                }

				if (message.Target.LogicalName == "adx_webpageaccesscontrolrule_webrole")
				{
					WebPageAccessControlRuleToWebRoleNode webAccessControlToWebRoleNode;

					if (contentMap.TryGetValue(new EntityReference(message.Target.LogicalName, message.Target.Id), out webAccessControlToWebRoleNode))
					{
						WebPageAccessControlRuleNode webAccessControlNode = webAccessControlToWebRoleNode.WebPageAccessControlRule;
						if (webAccessControlNode != null && webAccessControlNode.WebPage != null)
						{
							searchIndexInvalidationData.WebPage = new EntityReference("adx_webpage", webAccessControlNode.WebPage.Id);
						}
					}
				}

				if (message.Target.LogicalName == "adx_webpageaccesscontrolrule")
				{
					WebPageAccessControlRuleNode webAccessControlNode;

					if (contentMap.TryGetValue(new EntityReference(message.Target.LogicalName, message.Target.Id), out webAccessControlNode))
					{
						if (webAccessControlNode.WebPage != null)
						{
							searchIndexInvalidationData.WebPage = new EntityReference("adx_webpage", webAccessControlNode.WebPage.Id);
						}
					}
				}

				if (message.Target.LogicalName == "adx_communityforumaccesspermission")
				{
					ForumAccessPermissionNode forumAccessNode;

					if (contentMap.TryGetValue(new EntityReference(message.Target.LogicalName, message.Target.Id), out forumAccessNode))
					{
						if (forumAccessNode.Forum != null)
						{
							searchIndexInvalidationData.Forum = new EntityReference("adx_communityforum", forumAccessNode.Forum.Id);
						}
					}
				}
			});

            return searchIndexInvalidationData;
        }

		private static ResiliencePipeline GetRetryPolicy()
		{
			var detection = new ServiceBusInvalidationErrorDetectionStrategy();
			var retryPolicy = RetryPolicies.Create(5, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), detection.IsTransient);

			return retryPolicy;
		}
    }
}
