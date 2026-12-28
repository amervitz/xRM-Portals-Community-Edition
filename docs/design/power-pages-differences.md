# Differences from Power Pages

The portal aims to behave like Microsoft Power Pages. This page lists where it deliberately doesn't.

| Area | Difference |
| --- | --- |
| [Clickjacking protection](#clickjacking-protection) | Sends `X-Frame-Options: SAMEORIGIN` when the site setting doesn't exist |
| [Rich-text editor](#rich-text-editor) | Uses Trumbowyg instead of an editor based on CKEditor |
| [Rich-text submissions](#rich-text-submissions) | Uses a different HTML sanitizer |

## Clickjacking protection

Clickjacking is when another site loads the portal in a hidden frame and tricks visitors into clicking it. The `X-Frame-Options` header tells browsers which sites may show the portal in a frame. The value comes from the `HTTP/X-Frame-Options` site setting. `SAMEORIGIN` allows only the portal's own pages, such as its dialogs.

| `HTTP/X-Frame-Options` site setting | Power Pages | xRM Portals |
| --- | --- | --- |
| Has a value | Sends the value | Sends the value |
| Exists but is empty | No header | No header |
| Missing or inactive | No header | `SAMEORIGIN` |

The default protects sites that don't have the setting. It only affects a site without the setting that another site shows in a frame. To allow that, do one of the following:

- **Allow specific sites (recommended).** Add them to `frame-ancestors` in the `HTTP/Content-Security-Policy` site setting, for example `frame-ancestors 'self' https://www.contoso.com`. Keep `'self'` so that the portal's own dialogs still work. Browsers that support `frame-ancestors` ignore `X-Frame-Options`.
- **Turn the header off.** Create the `HTTP/X-Frame-Options` site setting and leave its value empty. Any site can then show the portal in a frame.

## Rich-text editor

The rich-text fields for forum posts, ideas, issues and comments use the open source Trumbowyg editor. Power Pages uses Microsoft's own editor, which is based on CKEditor. The portal used CKEditor 4 before, but its latest open source version has known vulnerabilities, and newer versions have a GPL or commercial license that doesn't suit this project's MIT license.

- **For visitors.** The editor looks different, and its toolbar and the HTML it produces may differ.
- **For custom scripts.** Scripts that use the CKEditor API, such as `CKEDITOR.instances`, don't work and need changing.

## Rich-text submissions

The portal cleans submitted HTML with the open source HtmlSanitizer library, so the saved HTML may differ from Power Pages. See [HTML sanitization](html-sanitization.md#functional-compatibility).
