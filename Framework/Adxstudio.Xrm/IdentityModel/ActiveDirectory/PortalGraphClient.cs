namespace Adxstudio.Xrm.IdentityModel.ActiveDirectory
{
	using System;
	using System.Net;
	using System.Net.Http;
	using System.Net.Http.Headers;
	using System.Threading;
	using System.Threading.Tasks;
	using Newtonsoft.Json;
	using Newtonsoft.Json.Linq;

	/// <summary>
	/// Reads the signed-in user's email addresses from Microsoft Graph.
	/// </summary>
	public class PortalGraphClient
	{
		/// <summary>
		/// The user properties the portal reads.
		/// </summary>
		private const string MeQuery = "/v1.0/me?$select=mail,userPrincipalName";

		/// <summary>
		/// Shared by all instances, so connections are reused.
		/// </summary>
		private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

		/// <summary>
		/// The JSON settings, independent of any global defaults.
		/// </summary>
		private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings();

		/// <summary>
		/// The Microsoft Graph root URL, without a trailing slash.
		/// </summary>
		private readonly string rootUrl;

		/// <summary>
		/// Gets an access token for Microsoft Graph.
		/// </summary>
		private readonly Func<Task<string>> accessTokenFactory;

		/// <summary>
		/// Initializes a new instance of the <see cref="PortalGraphClient" /> class.
		/// </summary>
		/// <param name="rootUrl">The Microsoft Graph root URL, such as <c>https://graph.microsoft.com</c>.</param>
		/// <param name="accessTokenFactory">Gets an access token for Microsoft Graph.</param>
		public PortalGraphClient(string rootUrl, Func<Task<string>> accessTokenFactory)
		{
			if (string.IsNullOrWhiteSpace(rootUrl))
			{
				throw new ArgumentException("The Microsoft Graph root URL is required.", nameof(rootUrl));
			}

			this.rootUrl = rootUrl.TrimEnd('/');
			this.accessTokenFactory = accessTokenFactory ?? throw new ArgumentNullException(nameof(accessTokenFactory));
		}

		/// <summary>
		/// Retrieves the signed-in user.
		/// </summary>
		/// <param name="cancellationToken">The cancellation token.</param>
		/// <returns>The user.</returns>
		public async Task<PortalGraphUser> GetMeAsync(CancellationToken cancellationToken = default(CancellationToken))
		{
			var accessToken = await this.accessTokenFactory().ConfigureAwait(false);

			using (var request = new HttpRequestMessage(HttpMethod.Get, this.rootUrl + MeQuery))
			{
				request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
				request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

				using (var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false))
				{
					var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

					if (!response.IsSuccessStatusCode)
					{
						throw CreateException(response.StatusCode, body);
					}

					return JsonConvert.DeserializeObject<PortalGraphUser>(body, JsonSettings);
				}
			}
		}

		/// <summary>
		/// Creates an exception from an error response, with the status code and Microsoft Graph's error code and message.
		/// </summary>
		/// <param name="statusCode">The HTTP status code.</param>
		/// <param name="body">The response body.</param>
		/// <returns>The exception.</returns>
		private static HttpRequestException CreateException(HttpStatusCode statusCode, string body)
		{
			string errorCode = null;
			string errorMessage = null;

			try
			{
				var error = JObject.Parse(body)["error"];
				errorCode = (string)error?["code"];
				errorMessage = (string)error?["message"];
			}
			catch (Exception e) when (e is JsonException || e is InvalidOperationException || e is ArgumentException)
			{
				// Not a Microsoft Graph error response; the status code alone describes the failure.
			}

			return new HttpRequestException(string.Format("Microsoft Graph returned {0} ({1}){2}", (int)statusCode, errorCode ?? statusCode.ToString(), errorMessage == null ? "." : ": " + errorMessage));
		}
	}

	/// <summary>
	/// A Microsoft Graph user.
	/// </summary>
	public class PortalGraphUser
	{
		/// <summary>
		/// The primary email address.
		/// </summary>
		[JsonProperty("mail")]
		public string Mail { get; set; }

		/// <summary>
		/// The user principal name.
		/// </summary>
		[JsonProperty("userPrincipalName")]
		public string UserPrincipalName { get; set; }

		/// <summary>
		/// The email address Power Pages gives a new contact: the primary email address, or the user principal name when there is none.
		/// </summary>
		[JsonIgnore]
		public string Email => string.IsNullOrWhiteSpace(this.Mail) ? this.UserPrincipalName : this.Mail;
	}
}
