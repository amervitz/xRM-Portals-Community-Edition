/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.IdentityModel.ActiveDirectory
{
	using System.Security.Cryptography.X509Certificates;
	using System.Threading.Tasks;
	using Adxstudio.Xrm.Configuration;
	using Microsoft.Identity.Client;

	/// <summary>
	/// Helpers related to token management.
	/// </summary>
	public static class AuthenticationExtensions
	{
		/// <summary>
		/// Retrieves a token from the certificate.
		/// </summary>
		/// <param name="certificate">The certificate.</param>
		/// <param name="authenticationSettings">The authentication settings.</param>
		/// <param name="resource">The target resource.</param>
		/// <returns>The token.</returns>
		public static async Task<AuthenticationResult> GetTokenAsync(this X509Certificate2 certificate, IAuthenticationSettings authenticationSettings, string resource)
		{
			var authenticationContext = GetAuthenticationContext(authenticationSettings);

			// Then create the application with the certificate credential.
			var application = authenticationContext.WithCertificate(certificate).WithCacheOptions(CacheOptions.EnableSharedCacheOptions).Build();

			// MSAL includes an in memory cache, so this call will only send a message to the server if the cached token is expired.
			var authResult = await application.AcquireTokenForClient(GetScopes(resource)).ExecuteAsync().ConfigureAwait(false);

			return authResult;
		}

		/// <summary>
		/// Retrieves a token from the certificate for delegated auth
		/// </summary>
		/// <param name="certificate">The application's certificate</param>
		/// <param name="authenticationSettings">Authentication settings</param>
		/// <param name="resource">Requested resource</param>
		/// <param name="authorizationCode">Access code for user assertion</param>
		/// <returns>Authentication result including token</returns>
		public static async Task<AuthenticationResult> GetTokenOnBehalfOfAsync(this X509Certificate2 certificate, IAuthenticationSettings authenticationSettings, string resource, string authorizationCode)
		{
			var authenticationContext = GetAuthenticationContext(authenticationSettings);

			// Then create the application with the certificate credential.
			var application = authenticationContext.WithCertificate(certificate).WithRedirectUri(authenticationSettings.RedirectUri).Build();
			
			// The user's token isn't kept in a shared cache, since an authorization code can only be redeemed once.
			var authResult = await application.AcquireTokenByAuthorizationCode(
				GetScopes(resource),
				authorizationCode)
				.ExecuteAsync()
				.ConfigureAwait(false);

			return authResult;
		}

				/// <summary>
		/// Retrieves a token from the certificate.
		/// </summary>
		/// <param name="certificate">The certificate.</param>
		/// <param name="authenticationSettings">The authentication settings.</param>
		/// <param name="resource">The target resource.</param>
		/// <returns>The token.</returns>
		public static AuthenticationResult GetToken(this X509Certificate2 certificate, IAuthenticationSettings authenticationSettings, string resource)
		{
			var authenticationContext = GetAuthenticationContext(authenticationSettings);

			// Then create the application with the certificate credential.
			var application = authenticationContext.WithCertificate(certificate).WithCacheOptions(CacheOptions.EnableSharedCacheOptions).Build();

			// MSAL includes an in memory cache, so this call will only send a message to the server if the cached token is expired.
			var authResult = application.AcquireTokenForClient(GetScopes(resource)).ExecuteAsync().GetAwaiter().GetResult();

			return authResult;
		}

		/// <summary>
		/// Retrieves a token from the certificate for delegated auth
		/// </summary>
		/// <param name="certificate">The application's certificate</param>
		/// <param name="authenticationSettings">Authentication settings</param>
		/// <param name="resource">Requested resource</param>
		/// <param name="authorizationCode">Access code for user assertion</param>
		/// <returns>Authentication result including token</returns>
		public static AuthenticationResult GetTokenOnBehalfOf(this X509Certificate2 certificate, IAuthenticationSettings authenticationSettings, string resource, string authorizationCode)
		{
			var authenticationContext = GetAuthenticationContext(authenticationSettings);

			// Then create the application with the certificate credential.
			var application = authenticationContext.WithCertificate(certificate).WithRedirectUri(authenticationSettings.RedirectUri).Build();
			
			// The user's token isn't kept in a shared cache, since an authorization code can only be redeemed once.
			var authResult = application
				.AcquireTokenByAuthorizationCode(
					GetScopes(resource),
					authorizationCode)
				.ExecuteAsync()
				.GetAwaiter()
				.GetResult();

			return authResult;
		}

		/// <summary>
		/// Creates an authentication context.
		/// </summary>
		/// <param name="authenticationSettings">The authentication settings.</param>
		/// <returns>The context.</returns>
		private static ConfidentialClientApplicationBuilder GetAuthenticationContext(IAuthenticationSettings authenticationSettings)
		{
			return ConfidentialClientApplicationBuilder.Create(authenticationSettings.ClientId)
				.WithAuthority(string.Format("{0}/{1}", authenticationSettings.RootUrl.TrimEnd('/'), authenticationSettings.TenantId));
		}

		/// <summary>
		/// Converts a resource to the scopes that request its configured permissions.
		/// </summary>
		/// <param name="resource">The resource.</param>
		/// <returns>The scopes.</returns>
		private static string[] GetScopes(string resource)
		{
			// Azure AD takes everything before the last slash as the resource, so a trailing slash in the resource is kept.
			return [resource + "/.default"];
		}
	}
}
