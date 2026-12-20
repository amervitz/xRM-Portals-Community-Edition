# HTML sanitization

The portal sanitizes user-submitted rich text on the server before saving it to Dataverse. This reduces the risk of stored cross-site scripting (XSS) when another visitor views a comment, idea, issue or forum post.

## API

Call the [SafeHtmSanitizer wrapper](../../Framework/SafeHtml/SafeHtmSanitizer.cs) in the submission handler before persisting an HTML fragment.

```csharp
var sanitizedCopy = SafeHtml.SafeHtmSanitizer.GetSafeHtml(copy);
```

Null and empty inputs return `string.Empty`. See [IdeaController](../../Samples/MasterPortal/Areas/Ideas/Controllers/IdeaController.cs) and [HtmlForumPostSubmission](../../Framework/Adxstudio.Xrm/Forums/HtmlForumPostSubmission.cs) for examples.

Use the result as HTML element content. Avoid decoding or rewriting it after sanitization. JavaScript strings, attribute values and URLs require context-specific handling. For plain text, use output encoding.

## Policy

[HtmlSanitizerPolicy](../../Framework/SafeHtml/HtmlSanitizerPolicy.cs) creates one shared [HtmlSanitizer](https://github.com/mganss/HtmlSanitizer) instance. Configure it at initialization and leave the settings unchanged during requests.

The library parses HTML and filters tags, attributes, URL schemes and CSS. Its defaults remove scripts, inline event handlers, direct `javascript:` links, stylesheets and `plaintext` elements. The portal keeps those defaults and adjusts four allow-lists.

| Allow-list | Change | Purpose |
| --- | --- | --- |
| URL schemes | Add `mailto` | Preserve email links |
| Attributes | Add `face` | Preserve font choices from the editor |
| Tags | Remove `form`, `input`, `button`, `select`, `option`, `optgroup`, `textarea` and `keygen` | Prevent embedded forms and controls |
| CSS properties | Remove `position`, `z-index`, `top`, `right`, `bottom`, `left`, `display` and `visibility` | Limit interference with page layout |

Removing a disallowed element can discard its entire subtree. For example, text inside a form is lost. The defaults also strip `class`, `id` and arbitrary `data-*` attributes. A table can retain its cells and alignment while losing class-based styling.

## API compatibility

Existing calls to `SafeHtml.SafeHtmSanitizer.GetSafeHtml(string)` require no changes. The overload that accepted `SafeHtmlFlags` and returned `wasBad` through an output parameter has been removed.

## Functional compatibility

Reproducing the behavior of Office `osafehtm.dll` required too many custom rules for individual attributes, legacy elements and malformed HTML to maintain reliably. The simpler policy builds on HtmlSanitizer's defaults and aims to cover most formatting produced by the [editor toolbar](../../Samples/MasterPortal/js/html-editor.js).

Sanitized output may differ from Power Pages.

If your deployment requires strict compatibility, investigate the behavior of your target Power Pages site using representative submissions. Compare both the sanitized HTML and the rendered result. Research and test any policy changes your application needs, including their impact on XSS protection and page layout.

Upgrades leave existing Dataverse records unchanged. Review previously stored HTML and any integration that writes directly to Dataverse outside the submission handlers.
