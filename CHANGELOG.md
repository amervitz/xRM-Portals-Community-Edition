# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added

- Added optional CDN URLs for shared JavaScript and CSS bundles through the existing `/url/cdn` website setting. An HTTPS base URL can include a path prefix. Setup loads the existing local jQuery Unobtrusive Ajax and jQuery Validate scripts directly.

Build

- Added GitHub Actions Debug and Release build validation for pull requests targeting `dev` and pushes to `dev` or `ci/**` branches, with manual runs available for other branches.
- Added a build check, `Build/BlockSharpZipLib.targets`, imported by the MasterPortal project, that fails if SharpZipLib comes back, in its own or a referenced project's `packages.config` or `obj\project.assets.json`, or among the assemblies the portal deploys. Versions before 1.3.3 have known vulnerabilities, and installing, updating or reinstalling Lucene.Net, or migrating a project to `PackageReference`, would otherwise bring back 0.86.0. To use SharpZipLib on purpose, remove the import, delete the file, and reference version 1.4.2 or later.
- Added a default VS Code build task, `.vscode/tasks.json`, that finds Visual Studio's MSBuild with `vswhere`, restores `packages.config` packages to the repository's `packages` folder, and builds `Portals.sln`.
- Added npm restore of the portal's client-side libraries. The root `package.json` pins each library and `package-lock.json` records its registry integrity hash. `MasterPortal.csproj` lists the files it serves as `Content` items linked from `node_modules`, and the imported targets in `Build/ClientBundles.targets` run `npm ci --include=dev --ignore-scripts` when either file changes and copy those npm files to their `Link` paths for local runs. Publishing uses the same paths. The copied files are no longer committed. Building now needs Node.js 20 or later with npm. GitHub Actions sets up Node.js 24.

Code

- Added the `OrganizationServiceType` app setting to select the legacy `OrganizationServiceProxy`, Dataverse `ServiceClient`, or on-premises `CrmServiceClient`.
- Added the `PortalBaseSolution` app setting for base-solution detection and schema version filtering. Supported values are `MicrosoftCrmPortalBase` (the default when unset) and `MicrosoftPortalBase` (for online environments using the legacy data model).
- Added Service Bus cache and search invalidation driven by Dataverse's Azure-aware (OOB) Service Bus plug-in, replacing the Event Hub-based implementation, which depended on Microsoft-internal hosting. Dataverse posts each change to the `adxportaltopic` topic, and the portal invalidates its cache and search index from each message. It's enabled by setting the `ServiceBus` connection string. See the [Service Bus configuration guide](docs/design/service-bus-configuration.md) for setup.
- Added `Scripts/ServiceBus/Register-ServiceBusNotifications.ps1` to register the Dataverse service endpoint and plug-in steps for the portal's tables.

Dependencies

- Added System.Formats.Asn1 11.0.1 for chat authentication public-key export and the Dataverse client, with its required System.Memory 4.6.3, System.Buffers 4.6.1, System.Numerics.Vectors 4.6.1, System.Runtime.CompilerServices.Unsafe 6.1.2 and System.ValueTuple 4.6.2 dependencies and matching binding redirects.
- Added System.IO.Pipelines 11.0.1, required by System.Text.Json 11.0.1.
- Added jQuery UI 1.13.2 with its base theme to the shared script and stylesheet bundles loaded on every page, restored from the npm `jquery-ui` package (`js/jquery-ui.min.js`, `css/jquery-ui.min.css` and its icon images in `css/images/`). Site scripts can use its widgets and effects. The Bootstrap script loads after it, so `.tooltip()` and `.button()` remain Bootstrap's.
- Replaced the committed legacy jQuery Unobtrusive Ajax file with the Apache-2.0-licensed 3.2.6 release restored from the npm `jquery-ajax-unobtrusive` package. It remains available at the existing `/js/jquery.unobtrusive-ajax.min.js` path.
- Replaced the bundled Open XML SDK 2.5 DLL with the MIT-licensed `DocumentFormat.OpenXml` 3.5.1 NuGet package and its framework package for entity-list Excel exports.
- Replaced the Office 2013 `osafehtm.dll` binaries with `HtmlSanitizer` 11.0.90 for [rich-text submissions](docs/design/html-sanitization.md). The portal uses the package defaults with support for email links and font faces, and removes form controls and selected CSS layout properties.

Docs

- Added the [Microsoft Entra ID sign-in configuration guide](docs/design/entra-id-configuration.md), covering the application registration, the portal certificate on IIS and Azure App Service, the Microsoft Graph email lookup at registration, and the app settings and site settings.
- Added a [NuGet package guide](docs/design/nuget-packages.md) that lists the packages pinned below their latest version, the deprecated packages still in use and the packages kept out of the solution, with the reason for each.
- Documented [Bootstrap security fixes](docs/design/bootstrap-security.md), including how to verify and update the Debian patches.

### Changed

Code

- Retargeted all projects to .NET Framework 4.8.1.
- Updated CRM SDK dependencies and binding redirects for both clients, preserving the portal's connection and caching wrappers.
- Made profile marketing lists optional through the `Profile/ShowMarketingListsPanel` site setting (defaults to `false`) because the `adx_website_list` relationship may not exist.
- Switched SharePoint Online document operations to certificate-based Microsoft Entra app authentication.
- OWIN authentication cookies are written through ASP.NET's response cookie collection by a new `AuthenticationCookieManager`, used by the application, external sign-in and two-factor cookies and by the OpenID Connect, Microsoft, Google, Facebook and Twitter providers. It always marks `SameSite=None` cookies, such as Katana's correlation and nonce cookies, `Secure`, so browsers accept them when the portal is behind a TLS-terminating proxy or runs on `http://localhost`.
- Replaced Enterprise Library retry policies with Polly resilience pipelines for App_Data, search indexing, cache invalidation and Dataverse calls. Existing retry counts, transient-error filters and immediate first retries are retained. Named `retryStrategyName` configurations are no longer supported; use `retryCount` and `retryInterval` instead. Public retry-policy APIs now use Polly types.
- Renamed the `Adxstudio.Xrm.EventHubBasedInvalidation` namespace to `Adxstudio.Xrm.ServiceBusInvalidation`, and its `EventHubJob`, `EventHubJobManager`, `EventHubJobSettings`, `EventHubSubscriptionType` and `EventHubInvalidationErrorDetectionStrategy` types to `ServiceBus…`. `ConfigureEventHubCacheInvalidation` is now `ConfigureServiceBusCacheInvalidation`. The `EnqueuedEventhubTimeUtc` and `DequeuedEventhubTimeUtc` message properties are now `EnqueuedDataverseTimeUtc` and `DequeuedDataverseTimeUtc`, and the `LatencyInfo` event's fields are renamed to match.
- Moved Azure Blob Storage access from the deprecated WindowsAzure.Storage SDK to Azure.Storage.Blobs. Public APIs that exposed the old SDK's types now use the new ones.
- Moved `CrmTokenManager`'s certificate-based Azure AD token requests, used for the directory lookup at Azure AD registration, from the retired ADAL library to MSAL. `ICrmTokenManager`, `CrmTokenManager` and `AuthenticationExtensions` now use MSAL's `AuthenticationResult`, and Azure AD errors reach `PortalAdalServiceException`, renamed to `PortalMsalServiceException`, as `MsalServiceException`.
- Changed the email a new contact gets at Azure AD registration. Previously, when the sign-in had no email claim, xRM Portals looked the user up through the retired Azure AD Graph API and gave the contact the user's `mail`, else the first of `otherMails`, else the user principal name. Now it looks the user up through Microsoft Graph, with a new `PortalGraphClient` that reads the signed-in user from `/me`, and gives the contact the user's `mail`, else the user principal name, ignoring `otherMails`. As before, the lookup runs only when `Azure.Graph.RootUrl` is set, and it needs a certificate registered on the Azure AD application (`Azure.Certificate.ThumbprintPrimary` or `Azure.Certificate.ThumbprintSecondary`). `Azure.Graph.RootUrl` must now be the Microsoft Graph root URL, `https://graph.microsoft.com`, in place of the retired `https://graph.windows.net`.
- Changed the lookup of the portal's certificate (`Azure.Certificate.ThumbprintPrimary` and `Azure.Certificate.ThumbprintSecondary`), used for Entra ID tokens, the Microsoft Graph email lookup, chat authentication and search index encryption, to also search `LocalMachine\My`. Previously the certificate had to be in the `CurrentUser\My` store of the account the portal runs as, where Azure App Service loads certificates but which is hard to reach for an IIS application pool identity. `CurrentUser\My` is still searched first.
- Changed the lookup of the SharePoint Online certificate (`CertificateThumbprint` in the `SharePoint` connection string) to search `CurrentUser\My` before `LocalMachine\My`, so SharePoint document grids also work on Azure App Service, which loads certificates into `CurrentUser\My`. Previously the certificate had to be in `LocalMachine\My`. The portal uses the first match that has a private key and is currently valid.
- Changed the composite Full Name and Address controls on entity forms (`js/portal.js`) to give their popover copies of the existing elements rather than an HTML string. Bootstrap 3.4.1 sanitizes popover HTML given as a string, which removed the controls' labels, inputs and Done button and left the popover empty.
- Changed the `/_services/auth/token` endpoint from GET to POST. Custom scripts that call it with GET need to switch to POST, as in Microsoft's [token endpoint sample](https://github.com/microsoft/PowerApps-Samples/blob/master/portals/TokenEndpoint.js).
- Changed the `/_services/auth/token` endpoint to support client IDs. [Register them](https://learn.microsoft.com/en-us/power-pages/security/oauth-implicit-grant-flow#register-client-id-for-implicit-grant-flow) in the `ImplicitGrantFlow/RegisteredClientId` site setting. Tokens now always include the issuer, which is the portal's host name unless the `PortalDomainName` app setting is set.

Dependencies

- Updated Common.Logging and Common.Logging.Core, dependencies of BoboBrowse.Net (the faceted search library built on Lucene.Net), from 3.0.0 to 3.4.1, with binding redirects from the 3.0.0.0 assemblies BoboBrowse.Net is compiled against.
- Updated HtmlAgilityPack from 1.4.9 to 1.13.1.
- Updated ASP.NET MVC from 5.2.3 to 5.3.0, ASP.NET Razor and ASP.NET Web Pages from 3.2.3 to 3.3.0, and Microsoft.Web.Infrastructure from 1.0.0.0 to 2.0.1, with a binding redirect from the 1.0.0.0 assembly that MVC, Web Pages and System.Web.Optimization are compiled against.
- Updated ASP.NET Identity Core and ASP.NET Identity Owin from 2.2.1 to 2.2.4.
- Updated DotLiquid from 2.0.64 to 2.0.385, a best guess at the version Power Pages uses, to match its Liquid behavior, and pinned it there with `allowedVersions` in `packages.config` so NuGet updates leave it alone.
- Updated FluentScheduler from 5.0.0 to 6.0.0, using its native non-overlapping schedules and discarding stale recurring executions while running the latest due occurrence, with a single inline `NextRun` check. Removed the unsupported `Reentrant` property from cache warmup, Event Hub job and cache invalidation settings.
- Updated Newtonsoft.Json from 13.0.1 to 13.0.4; existing binding redirects remain valid because the assembly version stays 13.0.0.0.
- Updated Microsoft.CrmSdk.CoreAssemblies from 9.0.2.51 and Microsoft.CrmSdk.Workflow from 9.0.2.42 to 9.0.2.60. Microsoft.Xrm.Sdk.dll and Microsoft.Crm.Sdk.Proxy.dll continue to come from Microsoft.PowerPlatform.Dataverse.Client 1.2.27; removed unused Workflow binding redirects.
- Updated Microsoft.CrmSdk.XrmTooling.CoreAssembly from 9.1.1.65 to 9.1.1.103 for the CrmServiceClient connection option.
- Updated Microsoft.Identity.Client and Microsoft.Identity.Client.Extensions.Msal to 4.94.0, and Microsoft.IdentityModel.Abstractions to 8.25.0.
- Updated Microsoft.Extensions.Caching.Abstractions, Microsoft.Extensions.Caching.Memory, Microsoft.Extensions.Configuration, Microsoft.Extensions.Configuration.Abstractions, Microsoft.Extensions.Configuration.Binder, Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.DependencyInjection.Abstractions, Microsoft.Extensions.Http, Microsoft.Extensions.Logging, Microsoft.Extensions.Logging.Abstractions, Microsoft.Extensions.Options and Microsoft.Extensions.Primitives to 11.0.1.
- Updated System.Diagnostics.DiagnosticSource and System.Security.Cryptography.ProtectedData to 11.0.1.
- Updated Microsoft.Bcl.AsyncInterfaces, System.Text.Encodings.Web and System.Text.Json to 11.0.1.
- Updated System.ComponentModel.Annotations to 5.0.0, System.Security.AccessControl to 6.0.1 and System.Threading.Tasks.Extensions to 4.6.3.
- Updated System.ServiceModel.Http and System.ServiceModel.Primitives to 10.1.0 (assembly version 10.1.0.0); removed their unused 4.10.3.0 binding redirects.
- Updated binding redirects for the upgraded Dataverse client dependencies.
- Replaced Microsoft.Tpl.Dataflow 4.5.24 with System.Threading.Tasks.Dataflow 11.0.1.
- Replaced the bundled SharePoint client DLLs with Microsoft.SharePointOnline.CSOM 16.1.27911.12000 using its .NET Framework assemblies.
- Replaced Owin.Security.Providers 1.24 with the signed LinkedIn and Yahoo provider packages at 2.26.0.
- Updated Katana/OWIN from 3.1.0 to 4.2.3 and the IdentityModel/JWT stack to 8.25.0, removing the obsolete Microsoft.IdentityModel.Protocol.Extensions package and adding the required Microsoft.Bcl.Cryptography 11.0.1 and Microsoft.Bcl.TimeProvider 11.0.1 dependencies, and Microsoft.Bcl.HashCode 6.0.0, required by Microsoft.Bcl.Cryptography.
- Replaced ITfoxtec.Saml2 1.2.3 with ITfoxtec.Identity.Saml2 4.23.1 and migrated the portal's SAML request, response and token-validation integration to its current API.
- Replaced Enterprise Library Transient Fault Handling, Unity and CommonServiceLocator with Polly.Core 8.9.1.
- Replaced WindowsAzure.ServiceBus 3.1.3, retired on 30 September 2026, with Azure.Messaging.ServiceBus 7.21.0, which uses AMQP. This adds Azure.Core 1.65.1, Azure.Core.Amqp 1.3.1, Microsoft.Azure.Amqp 2.7.5, System.ClientModel 1.18.0, and System.Memory.Data, System.Net.ServerSentEvents, Microsoft.Extensions.Diagnostics.Abstractions, Microsoft.Extensions.FileProviders.Abstractions and Microsoft.Extensions.Hosting.Abstractions 11.0.1, with binding redirects. Removed the `Microsoft.ServiceBus` binding redirects and the unused `Microsoft.ServiceBus.ConnectionString` app setting placeholder.
- Replaced the deprecated WindowsAzure.Storage 7.0.0 with Azure.Storage.Blobs 12.30.2. This adds Azure.Storage.Common 12.29.1, System.IO.Hashing 11.0.1, and Apache.Arrow 23.0.0 with Apache.Arrow.Scalars 23.0.0, a dependency the portal doesn't use, with binding redirects, including one from the Apache.Arrow 22.1.0.0 assembly that Azure.Storage.Blobs is compiled against.
- Replaced ADAL (Microsoft.IdentityModel.Clients.ActiveDirectory 3.19.8), which Microsoft has retired, with MSAL (Microsoft.Identity.Client 4.94.0) for the portal's certificate-based Entra ID token requests, and removed ADAL and its binding redirects from Adxstudio.Xrm. MasterPortal now references Microsoft.Identity.Client 4.94.0, because `ICrmTokenManager` returns MSAL's `AuthenticationResult`. It keeps ADAL 3.19.8 only for the CrmServiceClient connection option, which is built against it, and pins it there with `allowedVersions` in `packages.config` so NuGet updates leave it alone.
- Replaced Microsoft.Azure.ActiveDirectory.GraphClient 2.1.0, the client for the retired Azure AD Graph API, with requests to Microsoft Graph through `HttpClient`, which need no package.
- Moved JavaScript and CSS bundling from ASP.NET to the build, using Terser and clean-css. Pages load the shared scripts and stylesheets from `/dist/`, with content hashes in the filenames for cache versioning, and the timeago translation for the page's language. This replaces the localized all-in-one script.
- Updated Bootstrap from 3.3.6 to 3.4.1 (`js/bootstrap.min.js`, `css/bootstrap.min.css`), restored from npm. 3.4.0 and 3.4.1 fix cross-site scripting vulnerabilities, and 3.4.1 sanitizes HTML given to tooltips and popovers. The Glyphicons fonts are unchanged.
- Updated Underscore.js from 1.8.2 to 1.13.8 (`js/underscore-min.js`), now restored from the npm `underscore` package.
- Updated Handlebars.js from 4.0.5 to 4.7.10 and switched to npm restore, keeping the existing `js/handlebars.js` path.
- Updated URI.js from 1.13.2 to 1.19.11 (`js/URI.min.js`), now restored from the npm `urijs` package. 1.19.11 fixes hostname and protocol parsing vulnerabilities.
- Updated Moment.js from 2.18.1 to 2.31.0 (`js/moment-with-locales.min.js`), now restored from the npm `moment` package. Its locales include Chinese (Hong Kong), so the separate `js/moment-with-locales_zh-hk.js` file is removed.
- Changed inline editing to use the shared jQuery UI 1.13.2 in place of jQuery UI 1.10.0, which fixes cross-site scripting vulnerabilities. The `xrm-adx/js/jquery-ui-1.10.0.min.js` file is removed. The tag field's suggestion list styles in `xrm-adx/css/editable.css` follow jQuery UI 1.13's menu markup.
- Changed the Service311 service requests map page to use the shared jQuery UI 1.13.2 datepicker. Its jQuery UI 1.10.4 datepicker script and stylesheet (`Areas/Service311/js/jquery-ui-1.10.4.datepicker.min.js`, `Areas/Service311/css/jquery-ui-1.10.4.datepicker.min.css`) and the stylesheet's images (`Areas/Service311/css/images/`) are removed.
- Updated jQuery from 1.12.4 to 3.6.2 and jQuery Migrate from 1.4.1 to 3.4.0, restored from npm. Updated portal-owned scripts and maintained third-party plugins for jQuery 3 while retaining unchanged upstream libraries supported through Migrate.
- Switched the Bootstrap Calendar 0.2.4 script, stylesheet and background images to npm restore, preserving their `/Areas/EntityList/` URLs. The portal's calendar templates and translations stay in the repository.
- Replaced the bundled CKEditor 4.5.3 form editor with Trumbowyg 2.31.0 because CKEditor's latest open-source 4.x version has known vulnerabilities and newer CKEditor versions use a GPL/commercial license incompatible with this project's MIT licensing. Removed the classic runtime, base-path and CSS overrides, the obsolete `xrm-adx` editing layer and its CKEditor plug-ins, while retaining migrated toolbar labels for CKEditor's 46 former languages.
- Switched Respond.js 1.4.2 to npm restore, preserving `/js/respond.min.js` and its position in the preform bundle.
- Switched Bootstrap Datetimepicker 4.17.47 to npm restore, preserving its JavaScript and CSS URLs and bundle order.
- Switched RateIt 1.0.24 to npm restore, preserving its public asset URLs and generating its stylesheet with CleanCSS and the portal search rating styles.
- Updated jQuery Validation to 1.22.1 and restored it from npm at `/js/jquery.validate.min.js`.
- Restored Datejs 1.0 Alpha-1 (`js/date.js`) from the npm `datejs` package, version 0.0.2, with no code changes.
- Built jQuery Templates (`js/jquery.tmpl.min.js`) from the author's source, stored in `Build/jquery-tmpl`, with the same version and behavior.
- Updated jQuery BlockUI from 2.56.0 to 2.70.1 (`js/jquery.blockUI.js`), now restored from the npm `block-ui` package.
- Updated Timeago from 0.11.4 to 1.6.7 (`js/timeago/jquery.timeago.js`), now restored from the npm `timeago` package. The translations are unchanged, and timers now stop for dates removed from the page.
- Updated jQuery Cookie from its 2010 version to 1.4.1 (`js/jquery.cookie.js`), now restored from the npm `jquery.cookie` package. `js/jquery.cookie.compat.js` keeps `$.cookie` calls written for the earlier version working.
- Built jQuery Bootstrap Pagination (`js/jquery.bootstrap-pagination.js`) from the author's source and a patch with the portal's changes, both stored in `Build/bootstrap-pagination`, with the same behavior.
- Updated Google Code Prettify (`js/google-code-prettify/prettify.js`) from an unversioned copy to the last version of the author's source, stored in `Build/code-prettify` with a small code scanning fix.
- Updated the date format converter (`js/DateFormat.js`) from an unversioned copy to 1.0.2, now restored from the npm `dateformats` package. `js/DateFormat.compat.js` keeps the portal's changes.
- Built Elastislide 1.1.0 (`Areas/Products/js/jquery.elastislide.js`) from the author's source, stored in `Build/elastislide`, with the same behavior and a small code scanning fix.

Docs

- Clarified the project's current scope and noted that additional use cases may emerge as the renewed development initiative matures.
- Organized CRM connection configuration under design documentation.
- Updated build and runtime documentation for .NET Framework 4.8.1.
- Updated migration guidance to refer to Microsoft Power Pages.
- Updated the README with Visual Studio prerequisites, NuGet restore and MSBuild commands, CRM client selection, removed features, and runtime requirements.
- Added a dedicated SharePoint connection guide with setup examples and connection keys labeled by authentication method.
- Documented the Visual Studio MSBuild command for building MasterPortal and resolving the missing web targets error.
- Documented SharePoint Online app registration, certificate creation, and site-scoped access for MasterPortal, with PowerShell commands for each setup step.
- Split the README's Building section into Visual Studio 2026, command line and VS Code instructions, and explained why `dotnet build` and `dotnet msbuild` can't build the solution.
- Updated the third-party notices to reflect the NuGet packages the portal currently uses.
- Updated the SharePoint connection and app registration guides to cover installing the SharePoint certificate on Azure App Service as well as IIS, and setting the `SharePoint` connection string in the web app's settings.
- Removed libraries the portal no longer includes from the third-party notices, such as AngularJS, Ace and YUI, and added the Silk icons and third-party code and images included in other libraries, such as normalize.css in Bootstrap.

### Fixed

Build

- Stopped repeat Bootstrap downloads on unchanged builds by updating the extracted script’s timestamp after a successful restore.

- Fixed C# Dev Kit in VS Code failing to load MasterPortal with `MSB4019`, because the .NET SDK doesn't include `Microsoft.WebApplication.targets`. The .NET SDK now skips that import so C# Dev Kit can load the project. This doesn't make `dotnet build` work; use the VS Code build task instead. Visual Studio's MSBuild still requires the import, so a build without the web development workload still fails.

Code

- Fixed cloud blob web files failing to download when `adx_cloudblobaddress` holds a fully qualified address. xRM Portals only understood a path relative to the storage account, which it concatenated onto the account's endpoint, so the fully qualified address format used by Power Pages produced a malformed URL. Both forms are now understood, so blob addresses used by either version are served.
- Fixed note attachments failing to save to Azure Blob Storage. After uploading the blob, the annotation was updated through a service context it was never attached to, which threw. The blob metadata is now written through the organization service, matching the create, and sends only the changed attribute.
- Fixed the previous blob not being removed when a note's Azure Blob Storage attachment is replaced. The blob was looked up under a hyphenated record id and under the stored file name, neither of which matches how the blob was written.
- Fixed deleting a note throwing a `NullReferenceException` during content map refresh. A deleted record is retrieved as null, which the annotation relationship check dereferenced.
- Fixed editing a note in the notes or timeline control throwing a `NullReferenceException` when the attachment is left unchanged. No file is posted in that case, so the check for whether a new attachment was supplied threw instead of reporting that there was none.
- Fixed building the search index failing in environments that also have the Power Pages enhanced data model. Its `mspp_*` virtual tables have their own "Portal Search" views, which the indexer picked up, and requesting `modifiedon` from them threw because virtual tables such as `mspp_webpage` don't have it. Views on `mspp_*` tables are now skipped.
- Fixed sign-in sometimes failing with `The anti-forgery cookie token and form field token do not match.` or `The required anti-forgery cookie "__RequestVerificationToken" is not present.`. When a visitor who already had the anti-forgery cookie loaded the sign-in page, the response didn't include the `__RequestVerificationToken` cookie, so it was output cached and shown to later visitors, who then got that visitor's anti-forgery token and no cookie. The sign-in page is no longer output cached.
- Fixed protected pages failing with an empty virtual path when the Access Denied page uses a Web Template, preventing anonymous visitors from being redirected to sign-in.
- Fixed the `Authentication/ApplicationCookie/ReturnUrlParameter` site setting overwriting the authentication cookie domain instead of setting the return URL query parameter name used by OWIN's cookie authentication middleware and the portal's `SiteMapAuthenticationMiddleware`.
- Fixed visitors not returning to the originally requested page after local or external sign-in when `Authentication/ApplicationCookie/ReturnUrlParameter` specifies a custom parameter name. The login controller now reads the configured parameter when no `returnUrl` is supplied. The default `ReturnUrl` behavior is unchanged.
- Added a defensive null check in the OpenID Connect authentication failure handler to preserve the failure-page redirect if no protocol message is supplied. This condition has not been observed in a real authentication flow.
- Fixed the Croatian relative date for one year ago repeating the word for "ago".
- Fixed text files downloaded from SharePoint Server document grids being saved as unreadable compressed data. SharePoint Online downloads weren't affected.

### Security

- Applied Debian's security patches to the Bootstrap 3.4.1 JavaScript during the build to fix cross-site scripting in button state labels (CVE-2024-6485) and tooltip and popover sanitization (CVE-2025-1647).
- Updated prettyPhoto from 3.1.5 to 3.1.6 to fix cross-site scripting through the URL hash (CVE-2015-9478). The author's files are stored in `Build/prettyphoto`, and the build minifies the script and stylesheet.
- Fixed 3 CodeQL code scanning alerts in prettyPhoto 3.1.6. A crafted link can no longer click other elements on the page, and query parameter names are now fully escaped before they're used in a regular expression.
- Updated jQuery Form from 3.51.0 to 4.6.1, restored from npm, to fix four cross-site scripting vulnerabilities (GHSA-x8mc-9vpg-2rc8, GHSA-8395-7m7x-q7q2, GHSA-g7mw-rwc2-4h3g and GHSA-4w39-46xw-8jm2). Check custom scripts that call `ajaxSubmit`, `ajaxForm` or `resetForm` against the [release notes](https://github.com/jquery-form/form/releases).
- Fixed 4 CodeQL code scanning alerts for incomplete string escaping in the chart and faceted search scripts. Faceted search now reads the page address with `URLSearchParams`.
- Fixed a CodeQL code scanning alert for the preview mode cookie. It's now marked `Secure` when the portal is on HTTPS.
- Fixed 15 CodeQL code scanning alerts for missing clickjacking protection. The portal now sends `X-Frame-Options: SAMEORIGIN` when the `HTTP/X-Frame-Options` site setting doesn't exist. Added related documentation to [Differences from Power Pages](docs/design/power-pages-differences.md#clickjacking-protection).
- Fixed 30 CodeQL code scanning alerts for pages that redirect back to themselves. They now check that the address is on the portal, and go to the home page if it isn't.
- Fixed 6 CodeQL code scanning alerts for redirects to a different page.
- Fixed 2 CodeQL code scanning alerts by removing 2 methods the portal doesn't use for redirects between HTTP and HTTPS. If a custom control calls `RedirectToHttpIfNecessary`, remove the call.
- Fixed 5 CodeQL code scanning alerts for page text used as HTML. Selected record names, SharePoint folder paths and chart messages are now shown as plain text.

### Removed

Build

- Removed the unused References.targets shared assembly-reference file, which no project or build target imports.
- Removed the `SetStrongName` build step and the `Framework/Adxstudio.Xrm.Build` folder. It re-signed unsigned package assemblies before each Adxstudio.Xrm build, and all referenced package assemblies are now signed.

Code

- Removed legacy managed-code analysis, StyleCop analyzers, and shared ruleset configuration from all projects.
- Removed the entity list OData feed endpoint (`/_odata`).
- Removed customer journey tracking, which posted portal interaction telemetry to a Microsoft internal Dynamics Customer Insights (DCI) hub provisioned only by Microsoft's portal hosting. This also removes the `FCB.CustomerJourneyTracking` feature flag and the `PortalTracking` and `PortalTracking.*` app settings.
- Removed the Microsoft-internal IFx/MDM metrics pipeline (`AdxMetrics`, `MdmMetrics`, `IfxMetricsReporter`, and `MetricsReportingEvents`), which reported portal metrics to Microsoft's internal Geneva monitoring via IFx (the Microsoft Cloud Instrumentation Framework client API) into MDM (its multidimensional metrics backend), and was unreachable dead code because the framework package is not referenced by the project.
- Removed the unused `FCB.Web2Case` and `FCB.Categories` feature flags, which had no remaining feature checks in the codebase.
- Removed Azure Cloud Services (classic) hosting support, because Azure Cloud Services (classic) was retired on 1 September 2024.
- Removed Windows Live ID Web Authentication, which targeted a long-decommissioned sign-in protocol.
- Removed web page and web file tracking, which Microsoft [retired in version 9.3.4.x](https://learn.microsoft.com/en-us/power-pages/important-changes-deprecations#tracking-for-webpage-and-web-file). Requests for web pages and web files with **Enable Tracking** set no longer create `adx_webpagelog` or `adx_webfilelog` records, and the field is no longer shown when editing either on the portal. This also removes the `asyncTrackingEnabled` attribute of the `adxstudio.xrm` configuration section, which must be deleted from any `Web.config` that sets it.
- Removed the unused `Federation.axd` authentication subsystem and its `Microsoft.Xrm.Portal.IdentityModel` APIs. To enable external sign-in, configure an identity provider in the portal's site settings, such as AD FS with WS-Federation or Microsoft Entra ID with OpenID Connect.
- Removed filling in the name and email of a contact that has none from the directory at Azure AD sign-in. Such a contact now stays unchanged.
- Removed the Employee Self Service licence check at Azure AD sign-in and its `Ess.ValidLicenseSkus` app setting. Sites with `Ess.IsEss` set no longer send users without a listed licence to the "Access Denied - Missing License" page.
- Removed the portal content editor (front-side editor), which Microsoft has [deprecated](https://learn.microsoft.com/en-us/power-pages/important-changes-deprecations#portal-content-editor). Portal pages no longer load the editor's scripts or styles and no longer emit its toolbar or hidden entity-reference controls. Public classes and data attributes that Power Pages still emits are retained; YUI, Select2, and elFinder 1.2 paths are no longer served locally.
- Removed the obsolete package-gallery, package-repository installer, and video-detail feature, including the Flash-based ZeroClipboard copy buttons and gallery-only Lightbox2 assets.
- Removed client-side files that no portal page loads: `Areas/EntityList/js/moment-with-langs.min.js` (Moment.js 2.4.0), the remaining `js/select2/` styles and images with their localized strings, `js/site.js` and `css/tinymce.css`. Site content that links to these paths directly needs its own copy.
- Removed the FormData polyfill (`js/formdata.js`) and the HTML5 shim, which were only for Internet Explorer 9 and older. Current browsers have `FormData` built in.
- Removed json2 (`js/json2.js`, `Areas/Service311/js/json2.min.js` and `xrm-adx/js/json2.min.js`). Current browsers have `JSON` built in.
- Removed the event listener polyfill (`js/eventListener.polyfill.js`), which was only for Internet Explorer 8 and older. Current browsers have `addEventListener` built in.
- Removed Date Format (`Areas/Service311/js/date.format.min.js`). The service request map, its only user, now formats its dates itself, with the same result.
- Removed Modernizr (`Areas/Products/js/modernizr.custom.17475.js`). `Areas/Products/js/jquery.elastislide.compat.js` provides the parts Elastislide, its only user, needs.
- Removed an unused image from FlexSlider (`css/images/bg_direction_nav.png`), which is licensed under GPLv2.
- Removed the `/_services/auth/authorize` and `/_services/auth/authforce` endpoints. Microsoft has [deprecated the authorize endpoint](https://learn.microsoft.com/en-us/power-pages/important-changes-deprecations#oauth-20-implicit-grant-flow-within-your-portal), and `authforce` was only used by it. This also fixes a CodeQL code scanning alert.

Dependencies

- Removed SharpZipLib, a dependency of Lucene.Net that the portal never uses. Lucene.Net loads it only to compress or decompress stored field values, and the search index never stores compressed fields.
- Removed C5, a dependency of BoboBrowse.Net that the portal never uses. BoboBrowse.Net uses it only in its path and virtual facet handlers, and the portal's facets use neither.
- Removed JetBrains.Annotations, which provides attributes read only by ReSharper and Rider code analysis. Its only use was two `[AssertionMethod]` attributes on `MarketingDataAdapter`, which had no effect without an `[AssertionCondition]` parameter.
- Removed SafeNuGet and its build-time vulnerability check; NuGet 6.10+ provides vulnerability auditing for `packages.config`, and GitHub Dependabot provides alerts when enabled.
- Removed Bond.CSharp and Bond.Runtime.CSharp, their assembly references, and build imports. The portal has no Bond schemas or code that uses Bond, and no other deployed assembly depends on it.
- Removed Microsoft.AspNet.WebApi.Client and its assembly references; Azure AD B2C policy redirects now parse issuer query strings with the built-in HttpUtility instead.
- Removed BouncyCastle; its only code use, exporting the chat authentication public key, now uses System.Formats.Asn1 while preserving the PEM format consumed by the chat provider.
- Removed AntiXSS and its unused HTML sanitization library; URL, XML and HTML encoding now use ASP.NET's built-in encoders. Removed the obsolete AntiXssLibrary binding redirects.
- Removed the Microsoft.IdentityModel (WIF 3.5) package and assembly references from all four projects.
- Removed Kentor.OwinCookieSaver, which copied OWIN response cookies into ASP.NET's cookie collection so that ASP.NET couldn't overwrite them. The authentication middleware now writes them there directly through a cookie manager.
- Removed Microsoft.WindowsAzure.ConfigurationManager; app settings are read from `appSettings` through `ConfigurationManager` instead of `CloudConfigurationManager`.
- Removed Microsoft.Azure.KeyVault.Core, a dependency of the replaced WindowsAzure.Storage package.
- Removed Microsoft.Data.OData, Microsoft.Data.Edm, Microsoft.Data.Services.Client and System.Spatial, which were used only by the replaced Azure AD Graph and WindowsAzure.Storage clients.
- Removed unused package declarations and their assembly references from Microsoft.Xrm.Client (Microsoft.Extensions.Configuration, Microsoft.Extensions.Configuration.Binder and System.ComponentModel.Annotations), Adxstudio.Xrm (Microsoft.CrmSdk.Workflow) and Microsoft.Xrm.Portal (Microsoft.CrmSdk.CoreAssemblies). No code used them, and no other package in those projects depends on them.
- Removed Microsoft.AspNet.Web.Optimization and its dependencies WebGrease and Antlr, with their assembly references and binding redirects, after moving bundling to the build.
