/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.Services.Cache
{
	using System;
	using System.ComponentModel;
	using System.Linq;
	using System.Runtime.Caching;
	using System.Threading;
	using Adxstudio.Xrm.AspNet;
	using Adxstudio.Xrm.ServiceBusInvalidation;
	using Adxstudio.Xrm.Json;
	using Adxstudio.Xrm.Web;
	using FluentScheduler;
	using global::Owin;
	using Microsoft.Owin.BuilderProperties;
	using Microsoft.Xrm.Client.Configuration;
	using Microsoft.Xrm.Sdk;

	/// <summary>
	/// Helper functions for the current namespace.
	/// </summary>
	public static class Extensions
	{
		#region Service Bus

		/// <summary>
		/// Configure Service Bus based cache invalidation.
		/// </summary>
		/// <param name="app">The app.</param>
		/// <param name="websiteId">Current website id.</param>
		/// <param name="createContext">The context generator.</param>
		/// <param name="cacheServiceBusJobSettings">The cache Service Bus job settings.</param>
		/// <param name="searchServiceBusJobSettings">The search Service Bus job settings.</param>
		/// <param name="cacheInvalidationJobSettings">The cache invalidation job settings.</param>
		public static void ConfigureServiceBusCacheInvalidation(this IAppBuilder app, Guid websiteId, Func<CrmDbContext> createContext, ServiceBusJobSettings cacheServiceBusJobSettings, ServiceBusJobSettings searchServiceBusJobSettings, CacheInvalidationJobSettings cacheInvalidationJobSettings)
		{
			WebAppConfigurationProvider.GetPortalEntityList();

			if (!cacheServiceBusJobSettings.IsEnabled || !searchServiceBusJobSettings.IsEnabled)
			{
				ADXTrace.Instance.TraceWarning(TraceCategory.Application, "Service Bus is not configured.");

				return;
			}

			var cacheManager = new ServiceBusJobManager(createContext(), cacheServiceBusJobSettings);
			var searchManager = new ServiceBusJobManager(createContext(), searchServiceBusJobSettings);

			if (cacheManager.Receiver != null)
			{
				// warm up the client
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Subscription = '{0}'", cacheManager.Receiver.EntityPath));
			}

			Schedule schedule = null;
			schedule = new Schedule(
				() =>
				{
					if (schedule.NextRun <= DateTime.Now) return;

					new ServiceBusJob(cacheManager).Execute();
					new ServiceBusJob(searchManager).Execute();
					new CacheInvalidationJob(cacheInvalidationJobSettings, createContext(), websiteId).Execute();
				}, run => run.Now().AndEvery(cacheServiceBusJobSettings.JobInterval).Seconds());
			schedule.Start();

			app.CreatePerOwinContext(() => cacheManager);

			WebAppConfigurationProvider.AppStartTime = cacheInvalidationJobSettings.StartedOn.ToString("MM/dd/yyyy HH:mm:ss");
		}

		#endregion

		/// <summary>
		/// Configures cache warmup.
		/// </summary>
		/// <param name="app">The app.</param>
		/// <param name="createContext">The context generator.</param>
		/// <param name="settings">The settings.</param>
		public static void WarmupCache(this IAppBuilder app, Func<CrmDbContext> createContext, WarmupCacheSettings settings)
		{
			var json = CrmJsonConvert.SerializeObject(settings);
			ADXTrace.Instance.TraceInfo(TraceCategory.Application, json);

			if (settings.IsEnabled)
			{
				if (settings.AsyncWarmupEnabled)
				{
					// run warmup job as a scheduled job
					var schedule = new Schedule(() => new WarmupCacheJob(createContext(), settings).Execute(),
						run => run.OnceIn(settings.AsyncWarmupDelay).Seconds());
					schedule.Start();
				}
				else
				{
					try
					{
						// run warmup job synchronously
						new WarmupCacheJob(createContext(), settings).Execute();
					}
					catch (Exception e)
					{
						WebEventSource.Log.GenericErrorException(e);
					}
				}

				// register application shutdown job

				if (settings.PersistOnAppDisposing)
				{
					var properties = new AppProperties(app.Properties);
					var token = properties.OnAppDisposing;

					if (token != CancellationToken.None)
					{
						token.Register(() => ExecutePersistCachedRequestsJob(settings));
					}
				}

				// register scheduled job

				if (settings.PersistOnSchedule)
				{
					Schedule schedule = null;
					schedule = new Schedule(() =>
					{
						if (schedule.NextRun <= DateTime.Now) return;

						new PersistCachedRequestsJob(GetCache("Xrm"), settings).Execute();
					}, run => run.Now().AndEvery(settings.JobInterval).Seconds());
					schedule.Start();
				}
			}
		}

		/// <summary>
		/// Executes a <see cref="PersistCachedRequestsJob"/>.
		/// </summary>
		/// <param name="settings">The settings.</param>
		private static void ExecutePersistCachedRequestsJob(WarmupCacheSettings settings)
		{
			try
			{
				new PersistCachedRequestsJob(GetCache("Xrm"), settings).Execute();
			}
			catch (Exception e)
			{
				WebEventSource.Log.GenericErrorException(e);
			}
		}

		/// <summary>
		/// Retrieves the <see cref="ObjectCache"/>.
		/// </summary>
		/// <param name="objectCacheName">The configuration name of the cache.</param>
		/// <returns>The cache.</returns>
		private static ObjectCache GetCache(string objectCacheName)
		{
			var cache = CrmConfigurationManager.GetObjectCaches(objectCacheName).FirstOrDefault()
					?? CrmConfigurationManager.CreateObjectCache(objectCacheName);

			return cache;
		}
	}
}
