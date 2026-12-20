using Ganss.Xss;

namespace SafeHtml
{
	internal static class HtmlSanitizerPolicy
	{
		private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

		internal static string Sanitize(string currentHtml)
		{
			return string.IsNullOrEmpty(currentHtml) ? string.Empty : Sanitizer.Sanitize(currentHtml);
		}

		// Configure once before sharing the sanitizer across portal requests.
		private static HtmlSanitizer CreateSanitizer()
		{
			var sanitizer = new HtmlSanitizer();
			sanitizer.AllowedSchemes.Add("mailto");
			sanitizer.AllowedAttributes.Add("face");

			sanitizer.AllowedTags.ExceptWith(new[]
			{
				"form", "input", "button", "select", "option", "optgroup", "textarea", "keygen"
			});
			sanitizer.AllowedCssProperties.ExceptWith(new[]
			{
				"position", "z-index", "top", "right", "bottom", "left", "display", "visibility"
			});

			return sanitizer;
		}
	}
}
