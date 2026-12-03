/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.ServiceBusInvalidation
{
	using System;
	using System.Collections.Generic;
	using System.Linq;
	using System.Threading;
	using System.Threading.Tasks;
	using Azure.Messaging.ServiceBus;
	using Azure.Messaging.ServiceBus.Administration;
	using Microsoft.Crm.Sdk.Messages;
	using Microsoft.Xrm.Sdk.Organization;
	using Adxstudio.Xrm.AspNet;
	using Adxstudio.Xrm.Web;

	/// <summary>
	/// Manages the Service Bus topic subscription that receives the messages posted by the Dataverse Azure-aware plug-in.
	/// </summary>
	public class ServiceBusJobManager : IDisposable
	{
		/// <summary>
		/// The application property the Dataverse Azure-aware plug-in sets to the organization's host name.
		/// </summary>
		internal const string OrganizationProperty = "http://schemas.microsoft.com/xrm/2011/Claims/Organization";

		/// <summary>
		/// The settings.
		/// </summary>
		public ServiceBusJobSettings Settings { get; private set; }

		/// <summary>
		/// The organization service context.
		/// </summary>
		private readonly CrmDbContext context;

		/// <summary>
		/// The organization Id field.
		/// </summary>
		private readonly Lazy<Guid> organizationId;

		/// <summary>
		/// The client that owns the AMQP connection.
		/// </summary>
		private readonly Lazy<ServiceBusClient> client;

		/// <summary>
		/// Set once the subscription has been initialized, so that a later reset does not recreate it and lose messages.
		/// </summary>
		private bool subscriptionInitialized;

		/// <summary>
		/// The organization Id.
		/// </summary>
		public Guid OrganizationId
		{
			get
			{
				try
				{
					return this.organizationId.Value;
				}
				catch (Exception e)
				{
					WebEventSource.Log.GenericErrorException(e);

					return Guid.Empty;
				}
			}
		}

		/// <summary>
		/// The administration client field.
		/// </summary>
		private Lazy<ServiceBusAdministrationClient> administrationClient;

		/// <summary>
		/// The administration client.
		/// </summary>
		public ServiceBusAdministrationClient AdministrationClient
		{
			get
			{
				try
				{
					return this.administrationClient.Value;
				}
				catch (Exception e)
				{
					WebEventSource.Log.GenericErrorException(e);

					return null;
				}
			}
		}

		/// <summary>
		/// The topic exists field.
		/// </summary>
		private Lazy<bool> topicExists;

		/// <summary>
		/// The topic exists flag.
		/// </summary>
		public bool TopicExists
		{
			get
			{
				try
				{
					return this.topicExists.Value;
				}
				catch (Exception e)
				{
					WebEventSource.Log.GenericErrorException(e);

					return false;
				}
			}
		}

		/// <summary>
		/// The subscription field.
		/// </summary>
		private Lazy<SubscriptionProperties> subscription;

		/// <summary>
		/// The subscription.
		/// </summary>
		public SubscriptionProperties Subscription
		{
			get
			{
				try
				{
					return this.subscription.Value;
				}
				catch (Exception e)
				{
					WebEventSource.Log.GenericErrorException(e);

					return null;
				}
			}
		}

		/// <summary>
		/// The receiver field.
		/// </summary>
		private Lazy<ServiceBusReceiver> receiver;

		/// <summary>
		/// The subscription receiver.
		/// </summary>
		public ServiceBusReceiver Receiver
		{
			get
			{
				try
				{
					return this.receiver.Value;
				}
				catch (Exception e)
				{
					WebEventSource.Log.GenericErrorException(e);

					return null;
				}
			}
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="ServiceBusJobManager" /> class.
		/// </summary>
		/// <param name="context">The organization service context.</param>
		/// <param name="settings">The settings.</param>
		public ServiceBusJobManager(CrmDbContext context, ServiceBusJobSettings settings)
		{
			this.Settings = settings;
			this.context = context;

			this.organizationId = new Lazy<Guid>(() => GetOrganizationId(context), LazyThreadSafetyMode.PublicationOnly);
			this.client = new Lazy<ServiceBusClient>(() => new ServiceBusClient(settings.ConnectionString), LazyThreadSafetyMode.ExecutionAndPublication);
			this.Reset();
		}

		/// <summary>
		/// Resets the properties. The receiver is recreated; the subscription is checked again but not recreated.
		/// </summary>
		public void Reset()
		{
			var previousReceiver = this.receiver;

			this.administrationClient = new Lazy<ServiceBusAdministrationClient>(() => new ServiceBusAdministrationClient(this.Settings.ConnectionString), LazyThreadSafetyMode.PublicationOnly);
			this.topicExists = new Lazy<bool>(() => this.GetTopicExists(this.Settings), LazyThreadSafetyMode.PublicationOnly);
			this.subscription = new Lazy<SubscriptionProperties>(() => this.GetSubscription(this.Settings), LazyThreadSafetyMode.PublicationOnly);
			// PublicationOnly does not cache exceptions, so a failed setup is retried on the next job run.
			this.receiver = new Lazy<ServiceBusReceiver>(() => this.CreateReceiver(this.Settings), LazyThreadSafetyMode.PublicationOnly);

			if (previousReceiver != null && previousReceiver.IsValueCreated)
			{
				CloseReceiver(previousReceiver.Value);
			}
		}

		/// <summary>
		/// Retrieves the organization Id.
		/// </summary>
		/// <param name="context">The organization service context.</param>
		/// <returns>The organization Id.</returns>
		private static Guid GetOrganizationId(CrmDbContext context)
		{
			var response = context.Service.Execute(new WhoAmIRequest()) as WhoAmIResponse;
			return response.OrganizationId;
		}

		/// <summary>
		/// Retrieves the host name that the Azure-aware plug-in sets in the organization application property.
		/// </summary>
		/// <returns>The host name, or null if it cannot be determined.</returns>
		private string GetOrganizationHost()
		{
			try
			{
				var response = (RetrieveCurrentOrganizationResponse)this.context.Service.Execute(new RetrieveCurrentOrganizationRequest());
				string url;

				if (response.Detail.Endpoints.TryGetValue(EndpointType.WebApplication, out url) && !string.IsNullOrWhiteSpace(url))
				{
					return new Uri(url).Host.ToLowerInvariant();
				}
			}
			catch (Exception e)
			{
				WebEventSource.Log.GenericWarningException(e, "Could not retrieve the organization web application endpoint.");
			}

			return null;
		}

		/// <summary>
		/// Initializes the topic exists field.
		/// </summary>
		/// <param name="settings">The settings.</param>
		/// <returns>The topic exists flag.</returns>
		private bool GetTopicExists(ServiceBusJobSettings settings)
		{
			var topicPath = settings.Subscription.TopicName;
			var exists = Wait(this.AdministrationClient.TopicExistsAsync(topicPath)).Value;

			if (!exists)
			{
				throw new InvalidOperationException(string.Format("The topic '{0}' does not exist.", topicPath));
			}

			return true;
		}

		/// <summary>
		/// Initializes the subscription field.
		/// </summary>
		/// <param name="settings">The settings.</param>
		/// <returns>The subscription.</returns>
		private SubscriptionProperties GetSubscription(ServiceBusJobSettings settings)
		{
			var topicPath = settings.Subscription.TopicName;
			var subscriptionName = settings.Subscription.SubscriptionName;

			if (!this.TopicExists)
			{
				throw new InvalidOperationException(string.Format("The topic '{0}' does not exist.", topicPath));
			}

			var subscriptionExists = Wait(this.AdministrationClient.SubscriptionExistsAsync(topicPath, subscriptionName)).Value;
			SubscriptionProperties result;

			if (!subscriptionExists)
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Creating Subscription '{0}' for topic '{1}'.", subscriptionName, topicPath));

				result = this.CreateSubscription(settings.Subscription);
			}
			else if (settings.RecreateSubscription && !this.subscriptionInitialized)
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Deleting Subscription '{0}' for topic '{1}'.", subscriptionName, topicPath));

				Wait(this.AdministrationClient.DeleteSubscriptionAsync(topicPath, subscriptionName));

				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Creating Subscription '{0}' for topic '{1}'.", subscriptionName, topicPath));

				result = this.CreateSubscription(settings.Subscription);
			}
			else
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Using Subscription '{0}' for topic '{1}'.", subscriptionName, topicPath));

				result = Wait(this.AdministrationClient.GetSubscriptionAsync(topicPath, subscriptionName)).Value;

				if (!this.subscriptionInitialized)
				{
					// A reused subscription may have been created with other options or for another organization host.
					result = this.UpdateSubscription(result, settings.Subscription);
					this.UpdateRules(topicPath, subscriptionName);
				}
			}

			this.subscriptionInitialized = true;

			return result;
		}

		/// <summary>
		/// Applies the configured options to an existing subscription.
		/// </summary>
		/// <param name="subscription">The existing subscription.</param>
		/// <param name="options">The configured options.</param>
		/// <returns>The subscription.</returns>
		private SubscriptionProperties UpdateSubscription(SubscriptionProperties subscription, CreateSubscriptionOptions options)
		{
			if (subscription.AutoDeleteOnIdle == options.AutoDeleteOnIdle
				&& subscription.DefaultMessageTimeToLive == options.DefaultMessageTimeToLive
				&& subscription.DeadLetteringOnMessageExpiration == options.DeadLetteringOnMessageExpiration
				&& subscription.EnableDeadLetteringOnFilterEvaluationExceptions == options.EnableDeadLetteringOnFilterEvaluationExceptions
				&& subscription.EnableBatchedOperations == options.EnableBatchedOperations
				&& subscription.MaxDeliveryCount == options.MaxDeliveryCount)
			{
				return subscription;
			}

			ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Updating the options of Subscription '{0}' for topic '{1}'.", subscription.SubscriptionName, subscription.TopicName));

			subscription.AutoDeleteOnIdle = options.AutoDeleteOnIdle;
			subscription.DefaultMessageTimeToLive = options.DefaultMessageTimeToLive;
			subscription.DeadLetteringOnMessageExpiration = options.DeadLetteringOnMessageExpiration;
			subscription.EnableDeadLetteringOnFilterEvaluationExceptions = options.EnableDeadLetteringOnFilterEvaluationExceptions;
			subscription.EnableBatchedOperations = options.EnableBatchedOperations;
			subscription.MaxDeliveryCount = options.MaxDeliveryCount;

			return Wait(this.AdministrationClient.UpdateSubscriptionAsync(subscription)).Value;
		}

		/// <summary>
		/// Makes the subscription's only rule the organization rule, updating the default rule in place so
		/// that the subscription keeps receiving messages throughout.
		/// </summary>
		/// <param name="topicPath">The topic.</param>
		/// <param name="subscriptionName">The subscription.</param>
		private void UpdateRules(string topicPath, string subscriptionName)
		{
			var expected = this.CreateRule();
			var expectedExpression = GetSqlExpression(expected.Filter);
			var rules = new List<RuleProperties>();
			var pages = this.AdministrationClient.GetRulesAsync(topicPath, subscriptionName).AsPages().GetAsyncEnumerator();

			try
			{
				while (Wait(pages.MoveNextAsync().AsTask()))
				{
					rules.AddRange(pages.Current.Values);
				}
			}
			finally
			{
				Wait(pages.DisposeAsync().AsTask());
			}

			var defaultRule = rules.FirstOrDefault(rule => rule.Name == CreateRuleOptions.DefaultRuleName);

			if (defaultRule == null)
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Creating the organization rule of Subscription '{0}'.", subscriptionName));
				Wait(this.AdministrationClient.CreateRuleAsync(topicPath, subscriptionName, expected));
			}
			else if (GetSqlExpression(defaultRule.Filter) != expectedExpression || defaultRule.Action != null)
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Updating the organization rule of Subscription '{0}'.", subscriptionName));
				defaultRule.Filter = expected.Filter;
				defaultRule.Action = null;
				Wait(this.AdministrationClient.UpdateRuleAsync(topicPath, subscriptionName, defaultRule));
			}

			foreach (var rule in rules.Where(rule => rule.Name != CreateRuleOptions.DefaultRuleName))
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Deleting rule '{0}' of Subscription '{1}'.", rule.Name, subscriptionName));
				Wait(this.AdministrationClient.DeleteRuleAsync(topicPath, subscriptionName, rule.Name));
			}
		}

		/// <summary>
		/// Returns a filter's SQL expression, or null for another kind of filter.
		/// </summary>
		/// <param name="filter">The filter.</param>
		/// <returns>The expression.</returns>
		private static string GetSqlExpression(RuleFilter filter)
		{
			var sql = filter as SqlRuleFilter;

			return sql == null ? null : sql.SqlExpression;
		}

		/// <summary>
		/// Creates the subscription.
		/// </summary>
		/// <param name="options">The subscription options.</param>
		/// <returns>The subscription.</returns>
		private SubscriptionProperties CreateSubscription(CreateSubscriptionOptions options)
		{
			try
			{
				return Wait(this.AdministrationClient.CreateSubscriptionAsync(options, this.CreateRule())).Value;
			}
			catch (ServiceBusException e) when (e.Reason == ServiceBusFailureReason.MessagingEntityAlreadyExists)
			{
				WebEventSource.Log.GenericWarningException(e, string.Format("MessagingEntityAlreadyExists: Using Subscription '{0}' for topic '{1}'.", options.SubscriptionName, options.TopicName));
				return Wait(this.AdministrationClient.GetSubscriptionAsync(options.TopicName, options.SubscriptionName)).Value;
			}
		}

		/// <summary>
		/// Creates the rule that limits the subscription to messages from the current organization.
		/// </summary>
		/// <returns>The rule.</returns>
		private CreateRuleOptions CreateRule()
		{
			var host = this.GetOrganizationHost();

			if (host == null)
			{
				// Messages from other organizations are still ignored when they are processed.
				ADXTrace.Instance.TraceWarning(TraceCategory.Application, "The subscription receives messages from all organizations.");

				return new CreateRuleOptions(CreateRuleOptions.DefaultRuleName, new TrueRuleFilter());
			}

			var filter = new SqlRuleFilter(string.Format("[{0}] = '{1}'", OrganizationProperty, host.Replace("'", "''")));

			return new CreateRuleOptions(CreateRuleOptions.DefaultRuleName, filter);
		}

		/// <summary>
		/// Creates the subscription receiver.
		/// </summary>
		/// <param name="settings">The settings.</param>
		/// <returns>The receiver.</returns>
		private ServiceBusReceiver CreateReceiver(ServiceBusJobSettings settings)
		{
			if (this.Subscription != null)
			{
				// ReceiveAndDelete: Service Bus deletes each message as soon as the job receives it, so messages
				// don't need to be completed afterwards.
				//
				// Prefetching is left off on purpose. With prefetching, Service Bus would send messages to a local
				// buffer before the job asks for them, and delete them from the subscription at that point. If the
				// receiver were then closed, for example by Reset() after an error, the buffered messages would be
				// lost and their cache entries would never be invalidated.
				return this.client.Value.CreateReceiver(this.Subscription.TopicName, this.Subscription.SubscriptionName, new ServiceBusReceiverOptions
				{
					ReceiveMode = ServiceBusReceiveMode.ReceiveAndDelete,
				});
			}

			throw new InvalidOperationException(string.Format("The subscription '{0}' for topic '{1}' is not ready.", settings.Subscription.SubscriptionName, settings.Subscription.TopicName));
		}

		/// <summary>
		/// Waits for a Service Bus operation. The jobs run on scheduler threads without a synchronization context.
		/// </summary>
		/// <typeparam name="T">The result type.</typeparam>
		/// <param name="task">The operation.</param>
		/// <returns>The result.</returns>
		internal static T Wait<T>(Task<T> task)
		{
			return task.ConfigureAwait(false).GetAwaiter().GetResult();
		}

		/// <summary>
		/// Waits for a Service Bus operation. The jobs run on scheduler threads without a synchronization context.
		/// </summary>
		/// <param name="task">The operation.</param>
		internal static void Wait(Task task)
		{
			task.ConfigureAwait(false).GetAwaiter().GetResult();
		}

		/// <summary>
		/// Closes a receiver that is no longer used.
		/// </summary>
		/// <param name="previous">The receiver.</param>
		private static void CloseReceiver(ServiceBusReceiver previous)
		{
			previous.DisposeAsync().AsTask().ContinueWith(
				task => WebEventSource.Log.GenericWarningException(task.Exception, "Could not close the Service Bus receiver."),
				TaskContinuationOptions.OnlyOnFaulted);
		}

		/// <summary>
		/// Internal use only.
		/// </summary>
		void IDisposable.Dispose()
		{
			// IDisposable is only required to satisfy the IdentityFactoryOptions<T> constraint.
			// The OWIN context disposes this instance after every request, so the client must not be closed here.
		}
	}
}
