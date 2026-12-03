/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.ServiceBusInvalidation
{
	using System;
	using System.IO;

	/// <summary>
	/// Error detection strategy for retry policy for Service Bus based Cache / search-Index invalidation.
	/// </summary>
	public class ServiceBusInvalidationErrorDetectionStrategy
	{
		/// <summary>
		/// Flags transient errors.
		/// </summary>
		/// <param name="ex">The error.</param>
		/// <returns>'true' if the error is transient.</returns>
		public bool IsTransient(Exception ex)
		{
			return ex is IOException
					|| ex is UnauthorizedAccessException
					|| ex is TransientNullReferenceException;
		}
	}
}
