/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

using System.Collections.Concurrent;
using Adxstudio.Xrm.Metadata;
using Microsoft.Xrm.Portal.Configuration;
using Microsoft.Xrm.Sdk.Client;

namespace Adxstudio.Xrm.EventHubBasedInvalidation
{
	/// <summary>
	/// Provides entity metadata used when the content map processes invalidation messages.
	/// </summary>
	internal sealed class CrmChangeTrackingManager
	{
		private OrganizationServiceContext organizationServiceContext;
		private static CrmChangeTrackingManager crmChangeTrackingManager;
		private readonly ConcurrentDictionary<string, EntityTrackingInfo> entityInfoList;

		/// <summary>
		/// Gets the instance of this class
		/// </summary>
		public static CrmChangeTrackingManager Instance
		{
			get
			{
				return CrmChangeTrackingManager.crmChangeTrackingManager ??
					   (CrmChangeTrackingManager.crmChangeTrackingManager = new CrmChangeTrackingManager());
			}
		}

		/// <summary>
		/// private constructor
		/// </summary>
		private CrmChangeTrackingManager()
		{
			this.entityInfoList = new ConcurrentDictionary<string, EntityTrackingInfo>();
		}

		/// <summary>
		/// Returns the primary key for the given entity
		/// </summary>
		/// <param name="entityName">entity to get the primary key for</param>
		/// <returns>primary key attribute name if found, otherwise null</returns>
		internal string TryGetPrimaryKey(string entityName)
		{
			EntityTrackingInfo trackingInfo;

			if (string.IsNullOrEmpty(entityName))
			{
				ADXTrace.Instance.TraceError(TraceCategory.Application, "TryGetPrimaryKey: the entity name is null");
				return null;
			}

			if (this.entityInfoList.TryGetValue(entityName, out trackingInfo))
			{
				return trackingInfo.EntityKeyAttribute;
			}

			var metadata = this.OrganizationServiceContext.GetEntityMetadata(entityName);

			if (metadata == null)
			{
				return null;
			}

			trackingInfo = new EntityTrackingInfo { EntityKeyAttribute = metadata.PrimaryIdAttribute };
			this.entityInfoList.AddOrUpdate(entityName, trackingInfo, (name, info) => trackingInfo);

			return trackingInfo.EntityKeyAttribute;
		}

		/// <summary>
		/// Returns an instance of the OrganizationServiceContext
		/// </summary>
		public OrganizationServiceContext OrganizationServiceContext
		{
			get { return this.organizationServiceContext ?? (this.organizationServiceContext = PortalCrmConfigurationManager.CreateServiceContext()); }
		}
	}
}
