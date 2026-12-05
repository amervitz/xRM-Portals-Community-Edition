/*
  Copyright (c) Microsoft Corporation. All rights reserved.
  Licensed under the MIT License. See License.txt in the project root for license information.
*/

using System;
using System.Configuration;
using System.Web;
using Azure.Storage.Blobs;
using Azure.Storage.Sas;
using Adxstudio.Xrm.Notes;
using Adxstudio.Xrm.Resources;
using Microsoft.Xrm.Sdk;

namespace Adxstudio.Xrm.Web.Handlers
{
	internal class CloudBlobRedirectHandler : IHttpHandler
	{
		private readonly string _blobAddress;

		public CloudBlobRedirectHandler(Entity entity)
		{
			if (entity == null) throw new ArgumentNullException("entity");

			_blobAddress = entity.GetAttributeValue<string>("adx_cloudblobaddress");
		}

		public void ProcessRequest(HttpContext context)
		{
			if (context == null) throw new ArgumentNullException("context");

			if (_blobAddress == null)
			{
				context.Response.StatusCode = 404;
				context.Response.ContentType = "text/plain";
				context.Response.Write(ResourceManager.GetString("Not_Found_Exception"));

				return;
			}

			BlobServiceClient blobServiceClient;

			if (!TryGetBlobServiceClient(context, out blobServiceClient))
			{
				context.Response.StatusCode = 404;
				context.Response.ContentType = "text/plain";
				context.Response.Write(ResourceManager.GetString("Failed_To_Configure_Cloud_Storage_Account"));

				return;
			}

			var blob = GetBlobClient(blobServiceClient, _blobAddress);

			var accessSignature = blob.GenerateSasUri(BlobSasPermissions.Read,
				DateTimeOffset.UtcNow.AddMinutes(55));
			
			context.Response.Redirect(accessSignature.AbsoluteUri);
		}

		public bool IsReusable
		{
			get { return false; }
		}

		internal static BlobClient GetBlobClient(BlobServiceClient serviceClient, string blobAddress)
		{
			if (serviceClient == null) throw new ArgumentNullException("serviceClient");
			if (blobAddress == null) throw new ArgumentNullException("blobAddress");

			// Power Pages stores a fully qualified blob address, while xRM Portals stores a path relative to the account endpoint.
			var blobUri = new Uri(serviceClient.Uri, new Uri(serviceClient.Uri, blobAddress).AbsolutePath);
			var servicePath = serviceClient.Uri.AbsolutePath.TrimEnd('/');
			var blobPath = blobUri.AbsolutePath;

			if (servicePath.Length > 0 && blobPath.StartsWith(servicePath + "/", StringComparison.OrdinalIgnoreCase))
			{
				blobPath = blobPath.Substring(servicePath.Length + 1);
			}
			else
			{
				blobPath = blobPath.TrimStart('/');
			}

			var separator = blobPath.IndexOf('/');
			if (separator <= 0 || separator == blobPath.Length - 1)
			{
				throw new UriFormatException("The cloud blob address must include a container and blob name.");
			}

			var containerName = Uri.UnescapeDataString(blobPath.Substring(0, separator));
			var blobName = Uri.UnescapeDataString(blobPath.Substring(separator + 1));

			return serviceClient.GetBlobContainerClient(containerName).GetBlobClient(blobName);
		}

		protected virtual bool TryGetBlobServiceClient(HttpContext context, out BlobServiceClient blobServiceClient)
		{
			blobServiceClient = null;
			var website = context.GetWebsite();
			var settingValue = website.Settings.Get<string>("WebFiles/CloudStorageAccount");

			blobServiceClient = AnnotationDataAdapter.CreateBlobServiceClient(settingValue);
			if (blobServiceClient != null)
			{
				return true;
			}

			const string configurationKey = "Adxstudio.Xrm.Cms.WebFiles.CloudStorageAccount";

			var appSetting = ConfigurationManager.AppSettings[configurationKey];
			blobServiceClient = AnnotationDataAdapter.CreateBlobServiceClient(appSetting);
			return blobServiceClient != null;
		}

		public static bool IsCloudBlob(Entity entity)
		{
			return entity != null && !string.IsNullOrEmpty(entity.GetAttributeValue<string>("adx_cloudblobaddress"));
		}

		public static bool TryGetCloudBlobHandler(Entity entity, out IHttpHandler handler)
		{
			if (IsCloudBlob(entity))
			{
				handler = new CloudBlobRedirectHandler(entity);

				return true;
			}

			handler = null;

			return false;
		}
	}
}
