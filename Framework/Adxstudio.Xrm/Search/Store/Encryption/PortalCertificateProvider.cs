/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

namespace Adxstudio.Xrm.Search.Store.Encryption
{
	using System;
	using System.Security.Cryptography.X509Certificates;
	using Adxstudio.Xrm.Configuration;

	/// <summary>
	/// This key provider takes keys from Portal certificate which is used for CRM authentication
	/// </summary>
	public class PortalCertificateProvider : ICertificateProvider
	{
		/// <summary>
		/// Contains X509 Portal Certificate
		/// </summary>
		private X509Certificate2 certificate;

		/// <summary>
		/// Initializes a new instance of the <see cref="PortalCertificateProvider" /> class.
		/// </summary>
		public PortalCertificateProvider()
		{
			this.GetCert();
		}

		/// <summary>
		/// Public Key Thumbprint
		/// </summary>
		public string Thumbprint
		{
			get
			{
				return this.certificate.Thumbprint;
			}
		}

		/// <summary>
		/// Gets the certificate provider.
		/// </summary>
		/// <value>
		/// The certificate provider.
		/// </value>
		public X509Certificate2 Certificate
		{
			get
			{
				return this.certificate;
			}
		}

		/// <summary>
		/// Sets the cert.
		/// </summary>
		/// <returns></returns>
		public void GetCert()
		{
			var thumbprint = PortalSettings.Instance.Certificate.ThumbprintPrimary;

			// Searches CurrentUser\My, then LocalMachine\My, like the portal's other certificate lookups.
			var result = thumbprint.FindCertificatesByThumbprint(findByTimeValid: false);

			if (result.Count == 0)
			{
				throw new NotImplementedException("Not able to get encryption certificate");
			}

			this.certificate = result[0];

			if (!this.certificate.HasPrivateKey)
			{
				throw new InvalidOperationException("Certificate does not contain private key");
			}
		}
	}
}
