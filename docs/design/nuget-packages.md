# Pinned, deprecated and excluded NuGet packages

Most of the solution's NuGet packages are at their latest stable release. The packages below are deliberately kept at an older version, or kept out of the solution. Check this list before updating packages, and update it when a reason changes.

## Pinned packages

These packages have an `allowedVersions` range in `packages.config` that allows only the current version, so `nuget update` and Visual Studio's Package Manager leave them alone. To change one on purpose, edit or remove the `allowedVersions` attribute first.

| Package | Version | Latest | Projects |
| --- | --- | --- | --- |
| [DotLiquid](#dotliquid) | 2.0.385 | 2.3.x | Adxstudio.Xrm, MasterPortal |
| [Microsoft.IdentityModel.Clients.ActiveDirectory (ADAL)](#adal-microsoftidentitymodelclientsactivedirectory) | 3.19.8 | 5.3.0 | MasterPortal |

### DotLiquid

Liquid templates must render the same as on Power Pages. 2.0.385 is the latest version identified that matches Power Pages' Liquid behavior; later releases change how templates are parsed and rendered.

Update DotLiquid only to a version confirmed to match Power Pages' Liquid behavior.

## Deprecated packages

### ADAL (Microsoft.IdentityModel.Clients.ActiveDirectory)

The portal itself uses MSAL (Microsoft.Identity.Client) for its Microsoft Entra ID tokens. ADAL remains only because the legacy XrmTooling connector, `Microsoft.Xrm.Tooling.Connector` from Microsoft.CrmSdk.XrmTooling.CoreAssembly, is compiled against ADAL 3.19.8. The connector is used only when the `OrganizationServiceType` app setting is `CrmServiceClient`, the option for on-premises CRM; see the [CRM connection configuration guide](connection-configuration.md).

The API the connector uses is compatible with ADAL 5.x, but updating brings no known benefit and adds NuGet dependencies: 5.3.0 brings in System.Net.Http 4.3.4 and System.Private.Uri 4.3.2. For these reasons, ADAL is kept at the version the connector is compiled against.

ADAL can be removed after the Microsoft.CrmSdk.XrmTooling.CoreAssembly package is removed, once `CrmServiceClient` is no longer needed for on-premises compatibility.

### Microsoft.Rest.ClientRuntime

Microsoft.Rest.ClientRuntime 2.3.24 is the deprecated client runtime of the legacy Azure SDK. Only the XrmTooling connector references it, so Azure.Core cannot replace it. It can be removed after the Microsoft.CrmSdk.XrmTooling.CoreAssembly package is removed, once `CrmServiceClient` is no longer needed for on-premises compatibility.

### Microsoft.AspNet.Web.Optimization

Microsoft.AspNet.Web.Optimization 1.1.3 is deprecated as legacy, and it's the latest release. It has no .NET Framework successor: its suggested replacement, LigerShark.WebOptimizer.Core, requires ASP.NET Core.

It bundles and minifies the portal's stylesheets and scripts, including a script bundle for each website language, which Adxstudio.Xrm registers and renders. It brings in WebGrease, whose minifier `BundleConfig.cs` also uses directly, and Antlr.

Removing it requires replacing the bundling and minification, for example by building the bundles at build time and serving them as static files at the same URLs, and changing the Adxstudio.Xrm methods that use its types. WebGrease and Antlr can then be removed too.

## Packages kept out

| Package | Why |
| --- | --- |
| SharpZipLib | The solution does not use it, and versions before 1.3.3 have known vulnerabilities. Installing, updating or reinstalling Lucene.Net would restore version 0.86.0, so `Build/BlockSharpZipLib.targets` fails the build if any version is present. To use version 1.4.2 or later intentionally, remove the check. |
| C5 | Only BoboBrowse.Net's path and virtual facet handlers use it, and the portal uses neither. NuGet may restore it when BoboBrowse.Net is installed or updated; this has no effect on the portal. If a path or virtual facet is added, add C5 at the version BoboBrowse.Net references. |
| System.Data.Common | Apache.Arrow.Scalars lists it as a dependency, but no deployed assembly references it, and the assembly in its 4.3.0 package is older than the one in .NET Framework 4.8.1. NuGet may add it when Azure.Storage.Blobs or Apache.Arrow is installed or updated; remove it if it is added. |
