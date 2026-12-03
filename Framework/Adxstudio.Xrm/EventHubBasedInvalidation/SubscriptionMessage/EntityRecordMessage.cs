/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.EventHubBasedInvalidation
{
	using System;

	/// <summary>
	/// CrmSubscriptionMessage indicating a CRM Entity Record change
	/// </summary>
	public class EntityRecordMessage : CrmSubscriptionMessage
	{
		/// <summary>
		/// ObjectId
		/// </summary>
		public Guid ObjectId { get; set; }

		/// <summary>
		/// EntityName
		/// 	Entity logical name for the entity
		/// </summary>
		public string EntityName { get; set; }

		/// <summary>
		/// ObjectType
		/// 	ObjectTypeCode of the entity. The Dataverse Azure-aware plug-in does not provide it, so it is 0.
		/// </summary>
		public int ObjectType { get; set; }

		/// <summary>
		/// Value of the record's primary name attribute, if the message includes it
		/// </summary>
		public string PrimaryName { get; set; }

		/// <summary>
		/// Returns true if the properties are all present, otherwise false
		/// </summary>
		protected override bool ValidMessage
		{
			get
			{
				return this.ObjectId != default(Guid)
						&& !string.IsNullOrEmpty(this.EntityName)
						&& base.ValidMessage;
			}
		}
	}
}
