namespace Site
{
	using System;
	using System.Collections.Generic;
	using System.Globalization;
	using System.IO;
	using System.Web;
	using Adxstudio.Xrm.AspNet.Cms;
	using Adxstudio.Xrm.Web;
	using Newtonsoft.Json;

	/// <summary>
	/// URLs of the script and stylesheet bundles in bin\ClientBundles.json, which Build\bundle.mjs writes.
	/// </summary>
	/// <remarks>
	/// The manifest is read once. A changed manifest in bin restarts the application, so its bundle names stay current.
	/// </remarks>
	public static class BundlePaths
	{
		private const string ManifestFileName = "ClientBundles.json";

		private const int DefaultTimeAgoLcid = 1033;

		private static readonly Lazy<Manifest> Current = new Lazy<Manifest>(Load);

		public static string Preform => FromManifest(Current.Value.Preform);

		public static string Bootstrap => FromManifest(Current.Value.Bootstrap);

		public static string PostPreform => FromManifest(Current.Value.PostPreform);

		public static string App => FromManifest(Current.Value.App);

		public static string FontAwesome => FromManifest(Current.Value.FontAwesome);

		public static string PreformCss => FromManifest(Current.Value.PreformCss);

		/// <summary>
		/// The timeago translation for the current culture's CRM language ID, or English when there is none.
		/// </summary>
		public static string TimeAgoForCurrentCulture()
		{
			var lcid = ContextLanguageInfo.ResolveCultureLcid(CultureInfo.CurrentCulture.LCID);
			var timeAgo = Current.Value.TimeAgo;

			if (!timeAgo.TryGetValue(lcid, out var path))
			{
				path = timeAgo[DefaultTimeAgoLcid];
			}

			return FromManifest(path);
		}

		private static string FromManifest(string path)
		{
			return Resolve("~/" + path, HttpContext.Current.GetSiteSetting("/url/cdn"), HttpRuntime.AppDomainAppVirtualPath);
		}

		/// <summary>
		/// The URL of an application path, on the CDN when the /url/cdn site setting is a valid HTTPS base URL.
		/// </summary>
		internal static string Resolve(string path, string cdn, string applicationPath)
		{
			if (!Uri.TryCreate(cdn, UriKind.Absolute, out var origin)
				|| origin.Scheme != Uri.UriSchemeHttps
				|| origin.UserInfo.Length != 0 || origin.Query.Length != 0 || origin.Fragment.Length != 0)
			{
				return VirtualPathUtility.ToAbsolute(path, applicationPath);
			}

			// The CDN base includes any origin prefix. Keep /dist/ and omit the local IIS application path.
			return origin.AbsoluteUri.TrimEnd('/') + path.Substring(1);
		}

		private static Manifest Load()
		{
			var path = Path.Combine(HttpRuntime.BinDirectory, ManifestFileName);

			if (!File.Exists(path))
			{
				throw new FileNotFoundException("The client bundle manifest is missing. Build MasterPortal to create it.", path);
			}

			var manifest = JsonConvert.DeserializeObject<Manifest>(File.ReadAllText(path));
			Manifest.Validate(manifest, path);

			return manifest;
		}

		private sealed class Manifest
		{
			public string Preform { get; set; }

			public string Bootstrap { get; set; }

			public string PostPreform { get; set; }

			public string App { get; set; }

			public string FontAwesome { get; set; }

			public string PreformCss { get; set; }

			public Dictionary<int, string> TimeAgo { get; set; }

			/// <summary>
			/// Throws when the manifest is empty, or a bundle or the default timeago translation is missing.
			/// </summary>
			public static void Validate(Manifest manifest, string path)
			{
				if (manifest == null
					|| string.IsNullOrEmpty(manifest.Preform)
					|| string.IsNullOrEmpty(manifest.Bootstrap)
					|| string.IsNullOrEmpty(manifest.PostPreform)
					|| string.IsNullOrEmpty(manifest.App)
					|| string.IsNullOrEmpty(manifest.FontAwesome)
					|| string.IsNullOrEmpty(manifest.PreformCss)
					|| manifest.TimeAgo == null
					|| !manifest.TimeAgo.ContainsKey(DefaultTimeAgoLcid))
				{
					throw new InvalidDataException("The client bundle manifest " + path + " is incomplete. Build MasterPortal to recreate it.");
				}
			}
		}
	}
}
