/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

using System.Linq;
using Microsoft.Xrm.Client.Services.Messages;

namespace Adxstudio.Xrm.EventHubBasedInvalidation
{
	/// <summary>
	/// Utility class to convert a Subscription message into a Portal Cache message
	/// </summary>
	internal sealed class NotificationMessageTransformer
	{
		private static NotificationMessageTransformer notificationMessageTransformer;

		/// <summary>
		/// Gets the instance of this class
		/// </summary>
		public static NotificationMessageTransformer Instance
		{
			get
			{
				return NotificationMessageTransformer.notificationMessageTransformer ??
						(NotificationMessageTransformer.notificationMessageTransformer = new NotificationMessageTransformer());
			}
		}

		/// <summary>
		/// private constructor
		/// </summary>
		private NotificationMessageTransformer() { }

		/// <summary>
		/// Creates a Metadata refresh message
		/// </summary>
		/// <returns>NotificationMessage</returns>
		internal PluginMessage CreateMetadataMessage()
		{
			return new PluginMessage
			{
				MessageName = Constants.Metadata,
			};
		}

		/// <summary>
		/// Converts a received notification to the portal cache message for the same request: the message name,
		/// target and, for relationship changes, the relationship and related records.
		/// </summary>
		/// <param name="message">The notification.</param>
		/// <returns>Portal cache message.</returns>
		internal PluginMessage Convert(EntityRecordMessage message)
		{
			var result = new PluginMessage
			{
				MessageName = message.MessageName,
				Target = new PluginMessageEntityReference
				{
					Id = message.ObjectId,
					LogicalName = message.EntityName,
					Name = message.PrimaryName,
				},
			};

			var association = message as AssociateDisassociateMessage;

			if (association != null)
			{
				result.Relationship = new PluginMessageRelationship
				{
					SchemaName = association.RelationshipName,
					PrimaryEntityRole = association.PrimaryEntityRole,
				};
				result.RelatedEntities = association.RelatedEntities
					.Select(related => new PluginMessageEntityReference { Id = related.Id, LogicalName = related.LogicalName })
					.ToList();
			}

			return result;
		}
	}
}
