/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ChatAuthController.cs" company="Microsoft">
//   Copyright (c) Microsoft Corporation.  All rights reserved.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Site.Areas.Chat.Controllers
{
	using System;
	using System.Collections.Generic;
	using System.Formats.Asn1;
	using System.Globalization;
	using System.IdentityModel.Tokens.Jwt;
	using System.IO;
	using System.Linq;
	using System.Net;
	using System.Security.Claims;
	using System.Security.Cryptography;
	using System.Web.Mvc;
	using Adxstudio.Xrm;
	using Adxstudio.Xrm.Web;
	using Adxstudio.Xrm.Configuration;
	using Microsoft.IdentityModel.Tokens;
	using Microsoft.Xrm.Portal.Configuration;
	using Microsoft.Xrm.Sdk;
	using Models;
	using Models.LivePerson;
	using Newtonsoft.Json;

	/// <summary>
	///     The chat auth controller.
	/// </summary>
	public class ChatAuthController : Controller
	{
		/// <summary>
		/// Retrieve Portal Public Key
		/// </summary>
		/// <returns>Encoded public key</returns>
		[HttpGet]
		[AllowAnonymous]
		public ActionResult PublicKey()
		{
			using (var cryptoServiceProvider = ChatAuthController.GetCryptoProvider(false))
			{
				var stringWriter = new StringWriter();
				ChatAuthController.ExportPublicKey(cryptoServiceProvider, stringWriter);
				return this.Content(stringWriter.ToString(), "text/plain");
			}
		}

		/// <summary>
		/// Return JWT Auth token for current user to provide authenticated data to Chat
		/// </summary>
		/// <param name="client_id">Optional client ID, which must be registered in the ImplicitGrantFlow/RegisteredClientId site setting</param>
		/// <returns>JWT Auth token for current user</returns>
		/// <remarks>No anti-forgery check: this doesn't change any data, and by default browsers don't let other sites read the response.</remarks>
		[HttpPost]
		public ActionResult Token(string client_id)
		{
			IList<Claim> claims;

			if (this.HttpContext.User.Identity.IsAuthenticated)
			{
				claims = this.GetUserClaims();
			}
			else
			{
				ADXTrace.Instance.TraceInfo(TraceCategory.Application, "User not logged in");

				return new HttpStatusCodeResult(HttpStatusCode.Unauthorized);
			}

			if (!string.IsNullOrEmpty(client_id) && !this.IsRegisteredClientId(client_id))
			{
				return this.InvalidClientId();
			}

			var tokenString = GetTokenString(claims, this.GetIssuer(), client_id);

			return this.Content(tokenString, "application/jwt");
			
		}

		/// <summary>
		/// Check whether a client ID is registered in the ImplicitGrantFlow/RegisteredClientId site setting, which holds a list separated by semicolons
		/// </summary>
		/// <param name="clientId">client ID to check</param>
		/// <returns>true if the client ID is registered</returns>
		private bool IsRegisteredClientId(string clientId)
		{
			var registeredClientIds = this.HttpContext.GetWebsite().Settings.Get<string>("ImplicitGrantFlow/RegisteredClientId") ?? string.Empty;

			return registeredClientIds.Split(';').Any(id => string.Equals(id.Trim(), clientId, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>
		/// Get the error response for a client ID that isn't registered
		/// </summary>
		/// <returns>JSON error with status 400</returns>
		private ActionResult InvalidClientId()
		{
			var correlationId = Guid.NewGuid();

			ADXTrace.Instance.TraceWarning(TraceCategory.Application, string.Format("Client ID isn't registered. CorrelationId: {0}", correlationId));

			this.Response.StatusCode = (int)HttpStatusCode.BadRequest;
			this.Response.TrySkipIisCustomErrors = true;

			return this.Json(new
			{
				ErrorId = "PortalSTS0001",
				ErrorMessage = "The client ID isn't registered for this portal.",
				Timestamp = DateTime.UtcNow.ToString(CultureInfo.InvariantCulture),
				CorrelationId = correlationId
			});
		}

		/// <summary>
		/// Get the token issuer, which is the PortalDomainName app setting or, if it isn't set, the host name of the request
		/// </summary>
		/// <returns>domain name of the portal</returns>
		private string GetIssuer()
		{
			return string.IsNullOrEmpty(PortalSettings.Instance.DomainName)
				? this.Request.Url.Authority
				: PortalSettings.Instance.DomainName;
		}

		/// <summary>
		/// Export a public key in PEM format
		/// </summary>
		/// <param name="csp">Crypto Service Provider with key to export</param>
		/// <param name="outputStream">output stream to write key to</param>
		private static void ExportPublicKey(RSACryptoServiceProvider csp, TextWriter outputStream)
		{
			var keyParams = csp.ExportParameters(false);
			var rsaKey = new AsnWriter(AsnEncodingRules.DER);
			using (rsaKey.PushSequence())
			{
				rsaKey.WriteIntegerUnsigned(keyParams.Modulus);
				rsaKey.WriteIntegerUnsigned(keyParams.Exponent);
			}

			// SubjectPublicKeyInfo: rsaEncryption with NULL parameters, then the RSA public key.
			var publicKey = new AsnWriter(AsnEncodingRules.DER);
			using (publicKey.PushSequence())
			{
				using (publicKey.PushSequence())
				{
					publicKey.WriteObjectIdentifier("1.2.840.113549.1.1.1");
					publicKey.WriteNull();
				}
				publicKey.WriteBitString(rsaKey.Encode());
			}

			outputStream.WriteLine("-----BEGIN PUBLIC KEY-----");
			var base64 = Convert.ToBase64String(publicKey.Encode());
			for (var offset = 0; offset < base64.Length; offset += 64)
			{
				outputStream.WriteLine(base64.Substring(offset, Math.Min(64, base64.Length - offset)));
			}
			outputStream.WriteLine("-----END PUBLIC KEY-----");
		}

		/// <summary>
		/// Get a crypto service provider for portal keys
		/// </summary>
		/// <param name="includePrivateKey">flag indicating whether to include private key in provider</param>
		/// <returns>RSACryptoServiceProvider initialized with appropriate keys</returns>
		private static RSACryptoServiceProvider GetCryptoProvider(bool includePrivateKey)
		{
			var cert = PortalSettings.Instance.Certificate.FindCertificates().FirstOrDefault();

			if (cert == null)
			{
				ADXTrace.Instance.TraceError(TraceCategory.Application, "Unable to find a valid certificate");
				throw new CertificateNotFoundException();
			}

			var csp = includePrivateKey
				? (RSACryptoServiceProvider)cert.PrivateKey
				: (RSACryptoServiceProvider)cert.PublicKey.Key;

			if (includePrivateKey)
			{
				// need to move key into enhanced crypto provider without exporting key
				var rsa256Csp = new RSACryptoServiceProvider().CspKeyContainerInfo;
				var cspParams = new CspParameters(rsa256Csp.ProviderType, rsa256Csp.ProviderName, csp.CspKeyContainerInfo.KeyContainerName)
				{
					// open the key in the store it came from; without this, a LocalMachine\My certificate's key name opens a new key in the user's store
					Flags = csp.CspKeyContainerInfo.MachineKeyStore ? CspProviderFlags.UseMachineKeyStore : CspProviderFlags.NoFlags
				};

				return new RSACryptoServiceProvider(2048, cspParams) { PersistKeyInCsp = true };
			}
			else
			{
				return csp;
			}
		}

		/// <summary>
		/// Get encoded JWT token for given claims
		/// </summary>
		/// <param name="claims">list of claims to include in token</param>
		/// <param name="issuer">domain name of the portal</param>
		/// <param name="clientId">client ID the token is for, or null</param>
		/// <returns>string representation of JWT token</returns>
		private static string GetTokenString(IList<Claim> claims, string issuer, string clientId)
		{
			string tokenString = null;
			using (var cryptoServiceProvider = GetCryptoProvider(true))
			{
				DateTime notBefore = DateTime.Now;
				DateTime expires = notBefore.AddHours(1);

				var tokenHandler = new JwtSecurityTokenHandler();
				var signingCredentials = new SigningCredentials(new RsaSecurityKey(cryptoServiceProvider),
					SecurityAlgorithms.RsaSha256Signature, SecurityAlgorithms.Sha256Digest)
				{
					// the key is disposed after each token, so don't let the library cache a signer that uses it
					CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
				};

				// need to explicitly add "iat" claim
				DateTime unixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc);
				var iat = Convert.ToInt64((TimeZoneInfo.ConvertTimeToUtc(notBefore) - unixEpoch).TotalSeconds - 1);
				claims.Add(new Claim("iat", iat.ToString(), ClaimValueTypes.Integer));

				var header = new JwtHeader(signingCredentials);
				var payload = new JwtPayload(issuer, null, claims, notBefore, expires);

				// Need to adjust this because Claim class ignores value type
				payload["iat"] = Convert.ToInt64(payload["iat"]);

				// set these directly because JwtPayload leaves out an empty audience
				payload["aud"] = clientId ?? string.Empty;
				payload["appid"] = clientId ?? string.Empty;

				var jwtToken = new JwtSecurityToken(header, payload);

				tokenString = tokenHandler.WriteToken(jwtToken);
			}
			return tokenString;
		}

		/// <summary>
		/// The details of the customer.
		/// </summary>
		/// <returns>
		/// The <see cref="ChatUserModel"/>.
		/// </returns>
		private ChatUserModel GetChatUserData()
		{
			var portalContext = PortalCrmConfigurationManager.CreatePortalContext();

			if (portalContext.User == null)
			{
				ADXTrace.Instance.TraceWarning(TraceCategory.Application, "portalContext.User is null");
				return null;
			}

			var result = new ChatUserModel
			{
				Username = portalContext.User.GetAttributeValue<string>("adx_identity_username"),
				Id = portalContext.User.GetAttributeValue<Guid>("contactid"),
				FirstName = portalContext.User.GetAttributeValue<string>("firstname"),
				LastName = portalContext.User.GetAttributeValue<string>("lastname"),
				Email = portalContext.User.GetAttributeValue<string>("emailaddress1"),
				Phone = portalContext.User.GetAttributeValue<string>("telephone1")
			};

			var customerType = portalContext.User.GetAttributeValue<OptionSetValue>("customertypecode");
			if (customerType != null)
			{
				result.CustomerType = customerType.Value;
			}
			else
			{
				ADXTrace.Instance.TraceError(TraceCategory.Application, "customertypecode not set");
				throw new NullReferenceException("customertypecode");
			}

			return result;
		}

		/// <summary>
		/// Get list of claims 
		/// </summary>
		/// <returns>list of claims for user</returns>
		private IList<Claim> GetUserClaims()
		{
			var userData = this.GetChatUserData();

			IList<Claim> claims = new List<Claim>
			{
				new Claim("sub", userData.Id.ToString()),
				new Claim("preferred_username", userData.Username ?? string.Empty),
				new Claim("phone_number", userData.Phone ?? string.Empty),
				new Claim("given_name", userData.FirstName ?? string.Empty),
				new Claim("family_name", userData.LastName ?? string.Empty),
				new Claim("email", userData.Email ?? string.Empty)
			};

			var lpSdes = new LivePersonSdesCustomerInfo()
			{
				CustomerInfo = new LivePersonCustomerInfo()
				{
					Type = "contact",
					Id = userData.Id.ToString(),
					Imei = userData.Phone ?? string.Empty,
					UserName = userData.Username ?? string.Empty
				}
			};

			var custInfo = JsonConvert.SerializeObject(new object[] { lpSdes });
			claims.Add(new Claim("lp_sdes", custInfo, "JSON_ARRAY"));
			return claims;
		}
	}
}
