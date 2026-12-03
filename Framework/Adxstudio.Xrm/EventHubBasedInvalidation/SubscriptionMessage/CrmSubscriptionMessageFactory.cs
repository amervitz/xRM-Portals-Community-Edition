/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.EventHubBasedInvalidation
{
	using System;
	using System.IO;
	using System.Linq;
	using Azure.Messaging.ServiceBus;
	using Microsoft.Xrm.Sdk;
	using Adxstudio.Xrm.Cms;
	using Newtonsoft.Json;
	using Newtonsoft.Json.Linq;

	/// <summary>
	/// Factory class to generate ICrmSubscriptionMessages from the messages that the Dataverse Azure-aware plug-in posts.
	/// </summary>
	/// <remarks>
	/// The service endpoint must use the JSON message format. The message body is then the JSON serialization of
	/// the plug-in's RemoteExecutionContext.
	/// </remarks>
	internal sealed class CrmSubscriptionMessageFactory
	{
		/// <summary>
		/// Factory method that generates an ICrmSubscriptionMessage
		/// </summary>
		/// <param name="message">The Service Bus message.</param>
		/// <param name="organizationId">The portal's organization. Messages from other organizations are ignored.</param>
		/// <returns>ICrmSubscriptionMessage, or null if the message is not relevant or not valid.</returns>
		public static ICrmSubscriptionMessage Create(ServiceBusReceivedMessage message, Guid organizationId)
		{
			if (message == null)
				return null;

			try
			{
				if (message.ContentType == null || !message.ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
				{
					ADXTrace.Instance.TraceWarning(TraceCategory.Application, string.Format("Unexpected content type '{0}'. MessageId: {1}. Set the Dataverse service endpoint message format to JSON.", message.ContentType, message.MessageId));
					return null;
				}

				var context = Parse(message.Body.ToString());

				ADXTrace.Instance.TraceInfo(TraceCategory.Application, string.Format("Received Dataverse message {0} for {1}. MessageId: {2}", (string)context["MessageName"], (string)context["PrimaryEntityName"], message.MessageId));

				ICrmSubscriptionMessage subscriptionMessage = Create(context, message, organizationId);

				if (subscriptionMessage != null)
				{
					CmsEventSource.Log.LatencyInfo(subscriptionMessage);
				}

				return subscriptionMessage;
			}
			catch (Exception e)
			{
				ADXTrace.Instance.TraceError(TraceCategory.Application, string.Format("Could not process MessageId: {0}. {1}", message.MessageId, e));
				return null;
			}
		}

		/// <summary>
		/// Parses the execution context, leaving strings that look like dates as strings.
		/// </summary>
		/// <param name="body">The message body.</param>
		/// <returns>The execution context.</returns>
		private static JObject Parse(string body)
		{
			using (var reader = new JsonTextReader(new StringReader(body)) { DateParseHandling = DateParseHandling.None })
			{
				return JObject.Load(reader);
			}
		}

		/// <summary>
		/// Converts the execution context to a subscription message.
		/// </summary>
		/// <param name="context">The execution context.</param>
		/// <param name="message">The Service Bus message.</param>
		/// <param name="portalOrganizationId">The portal's organization.</param>
		/// <returns>ICrmSubscriptionMessage, or null if the message is not relevant or not valid.</returns>
		private static ICrmSubscriptionMessage Create(JObject context, ServiceBusReceivedMessage message, Guid portalOrganizationId)
		{
			var messageName = (string)context["MessageName"];
			var organizationId = GetGuid(context["OrganizationId"]);

			if (string.IsNullOrEmpty(messageName))
			{
				ADXTrace.Instance.TraceWarning(TraceCategory.Application, string.Format("Unexpected message format. MessageId: {0} ", message.MessageId));
				return null;
			}

			if (organizationId == Guid.Empty || organizationId != portalOrganizationId)
			{
				ADXTrace.Instance.TraceWarning(TraceCategory.Application, string.Format("Ignoring MessageId: {0} from organization {1}.", message.MessageId, organizationId));
				return null;
			}

			CrmSubscriptionMessage result;

			switch (messageName)
			{
				case "Publish":
				case "PublishAll":
					result = new MetadataMessage();
					break;
				case "Create":
				case "Update":
				case "Delete":
					result = new EntityRecordMessage
					{
						EntityName = (string)context["PrimaryEntityName"],
						ObjectId = GetGuid(context["PrimaryEntityId"]),
						PrimaryName = GetPrimaryName(context),
					};
					break;
				case "Associate":
				case "Disassociate":
					result = CreateAssociateDisassociateMessage(context);
					break;
				default:
					ADXTrace.Instance.TraceWarning(TraceCategory.Application, string.Format("Unexpected message type: {0} ", messageName));
					return null;
			}

			if (result == null)
			{
				return null;
			}

			result.OrganizationId = organizationId;
			result.MessageName = messageName;
			result.MessageId = GetMessageId(context, message);

			if (!result.IsValid)
			{
				ADXTrace.Instance.TraceWarning(TraceCategory.Application, string.Format("Incomplete {0} message. MessageId: {1}", messageName, message.MessageId));
				return null;
			}

			result.AppendProperties(GetDate(context["OperationCreatedOn"]), message.EnqueuedTime.UtcDateTime);

			return result;
		}

		/// <summary>
		/// Creates a message for a relationship change from the request's target, relationship and related records.
		/// </summary>
		/// <param name="context">The execution context.</param>
		/// <returns>The message.</returns>
		private static CrmSubscriptionMessage CreateAssociateDisassociateMessage(JObject context)
		{
			var target = GetEntityReference(GetInputParameter(context, "Target"));
			var relationship = GetInputParameter(context, "Relationship") as JObject;
			var related = (GetInputParameter(context, "RelatedEntities") as JArray ?? new JArray())
				.Select(GetEntityReference)
				.Where(reference => reference != null)
				.ToList();

			// Dataverse serializes an unspecified role as Referencing, so the role is kept only for a
			// self-referencing relationship, where it distinguishes the two sides.
			EntityRole? role = null;
			var roleToken = relationship == null ? null : relationship["PrimaryEntityRole"];

			if (target != null && roleToken != null && roleToken.Type == JTokenType.Integer
				&& related.Any(reference => reference.LogicalName == target.LogicalName))
			{
				role = (EntityRole)(int)roleToken;
			}

			return new AssociateDisassociateMessage
			{
				EntityName = target == null ? null : target.LogicalName,
				ObjectId = target == null ? Guid.Empty : target.Id,
				RelationshipName = relationship == null ? null : (string)relationship["SchemaName"],
				PrimaryEntityRole = role,
				RelatedEntities = related,
			};
		}

		/// <summary>
		/// Converts a serialized entity reference.
		/// </summary>
		/// <param name="token">The token.</param>
		/// <returns>The entity reference, or null.</returns>
		private static EntityReference GetEntityReference(JToken token)
		{
			var reference = token as JObject;
			var logicalName = reference == null ? null : (string)reference["LogicalName"];
			var id = reference == null ? Guid.Empty : GetGuid(reference["Id"]);

			return string.IsNullOrEmpty(logicalName) || id == Guid.Empty ? null : new EntityReference(logicalName, id);
		}

		/// <summary>
		/// Returns the record's primary name from the image that Dataverse adds to asynchronous steps:
		/// a post-image for Create and Update, and a pre-image for Delete.
		/// </summary>
		/// <param name="context">The execution context.</param>
		/// <returns>The primary name, or null if the message has no such image, for example when it was too large.</returns>
		private static string GetPrimaryName(JObject context)
		{
			var image = new[] { "PostEntityImages", "PreEntityImages" }
				.Select(key => context[key] as JArray)
				.Where(images => images != null)
				.SelectMany(images => images.OfType<JObject>())
				.FirstOrDefault(entry => (string)entry["key"] == "AsynchronousStepPrimaryName");
			var attributes = image == null ? null : image["value"]?["Attributes"] as JArray;

			// The image holds the primary name and the primary key.
			return attributes == null
				? null
				: attributes.OfType<JObject>()
					.Select(attribute => attribute["value"])
					.Where(value => value != null && value.Type == JTokenType.String && !Guid.TryParse((string)value, out _))
					.Select(value => (string)value)
					.FirstOrDefault();
		}

		/// <summary>
		/// Returns the value of a named input parameter.
		/// </summary>
		/// <param name="context">The execution context.</param>
		/// <param name="key">The parameter name.</param>
		/// <returns>The parameter value, or null.</returns>
		private static JToken GetInputParameter(JObject context, string key)
		{
			var parameters = context["InputParameters"] as JArray;

			return parameters?
				.OfType<JObject>()
				.FirstOrDefault(parameter => string.Equals((string)parameter["key"], key, StringComparison.Ordinal))?["value"];
		}

		/// <summary>
		/// Returns the Dataverse operation Id, which identifies the change, or else the Service Bus message Id.
		/// </summary>
		/// <param name="context">The execution context.</param>
		/// <param name="message">The Service Bus message.</param>
		/// <returns>The message Id.</returns>
		private static Guid GetMessageId(JObject context, ServiceBusReceivedMessage message)
		{
			var operationId = GetGuid(context["OperationId"]);
			Guid messageId;

			return operationId != Guid.Empty
				? operationId
				: Guid.TryParse(message.MessageId, out messageId) ? messageId : Guid.Empty;
		}

		/// <summary>
		/// Converts a token to a Guid.
		/// </summary>
		/// <param name="token">The token.</param>
		/// <returns>The Guid, or Guid.Empty.</returns>
		private static Guid GetGuid(JToken token)
		{
			Guid result;

			return token != null && token.Type == JTokenType.String && Guid.TryParse((string)token, out result) ? result : Guid.Empty;
		}

		/// <summary>
		/// Converts a WCF JSON date, such as "/Date(1795409758000+0000)/", to UTC.
		/// </summary>
		/// <param name="token">The token.</param>
		/// <returns>The date, or the default date.</returns>
		private static DateTime GetDate(JToken token)
		{
			if (token == null || token.Type != JTokenType.String)
			{
				return default(DateTime);
			}

			try
			{
				var value = JsonConvert.DeserializeObject<DateTime>(JsonConvert.ToString((string)token), new JsonSerializerSettings { DateTimeZoneHandling = DateTimeZoneHandling.Utc });
				return value;
			}
			catch (JsonException)
			{
				return default(DateTime);
			}
		}
	}
}
