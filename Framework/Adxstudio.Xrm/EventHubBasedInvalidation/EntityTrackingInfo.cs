/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.EventHubBasedInvalidation
{
	/// <summary>
	/// Cached metadata for an entity.
	/// </summary>
	public class EntityTrackingInfo
	{
		/// <summary>
		/// The primary key attribute.
		/// </summary>
		public string EntityKeyAttribute { get; set; }
	}
}
