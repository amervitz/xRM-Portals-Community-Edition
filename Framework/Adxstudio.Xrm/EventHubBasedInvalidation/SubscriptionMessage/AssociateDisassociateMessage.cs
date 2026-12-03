/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.EventHubBasedInvalidation
{
	using System.Collections.Generic;
	using Microsoft.Xrm.Sdk;

	/// <summary>
	/// CrmSubscriptionMessage indicating a CRM Associate Disassociate record change.
	/// <see cref="EntityRecordMessage.EntityName"/> and <see cref="EntityRecordMessage.ObjectId"/> identify the target record.
	/// </summary>
	public sealed class AssociateDisassociateMessage : EntityRecordMessage
	{
		/// <summary>
		/// Schema name of the relationship
		/// </summary>
		public string RelationshipName { get; set; }

		/// <summary>
		/// Role of the target record in a self-referencing relationship, if specified
		/// </summary>
		public EntityRole? PrimaryEntityRole { get; set; }

		/// <summary>
		/// Records associated with or disassociated from the target record
		/// </summary>
		public IList<EntityReference> RelatedEntities { get; set; }

		/// <summary>
		/// Returns true if the properties are all present, otherwise false
		/// </summary>
		protected override bool ValidMessage
		{
			get
			{
				return !string.IsNullOrEmpty(this.RelationshipName)
					&& this.RelatedEntities != null
					&& this.RelatedEntities.Count > 0
					&& base.ValidMessage;
			}
		}
	}
}
