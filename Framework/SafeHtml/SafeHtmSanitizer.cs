/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace SafeHtml
{
	public sealed class SafeHtmSanitizer
	{
		/// <summary>
		/// Private constructor to prevent instantiation.
		/// </summary>
		private SafeHtmSanitizer()
		{
		}

		/// <summary>
		/// Get a safe version of a given string representing an HTML fragment.
		/// </summary>
		/// <param name="currentHtml">HTML string to make a safe version of</param>
		/// <returns>The safe HTML string.</returns>
		public static string GetSafeHtml(string currentHtml)
		{
			return HtmlSanitizerPolicy.Sanitize(currentHtml);
		}
	}
}
