# xRM Portals Community Edition

[![Build](https://github.com/amervitz/xRM-Portals-Community-Edition/actions/workflows/build.yml/badge.svg?branch=dev&event=push)](https://github.com/amervitz/xRM-Portals-Community-Edition/actions/workflows/build.yml)

xRM Portals Community Edition is an open source, self-hosted portal for Dynamics 365 and Dataverse, for organizations that still run Adxstudio Portals, the 8.3 release of Portals, or the standard data model from Power Pages. Its source code is based on Microsoft's [one-time source code release](https://www.microsoft.com/en-us/download/details.aspx?id=55789) of [Portal Capabilities for Microsoft Dynamics 365](https://docs.microsoft.com/en-us/dynamics365/customer-engagement/portals/administer-manage-portal-dynamics-365) version 8.3, under the MIT license.

## Project status

**The main upgrade work on the `dev` branch is complete, and the focus is now on stabilizing it.** The project is getting close to the point where people with existing Adxstudio Portals projects can start using it again. It isn't ready for production yet: security review is still in progress, and on-premises connections haven't been tested against live servers.

- **If you have an existing portal,** now is a good time to try `dev` in a test environment and [report what you find](https://github.com/amervitz/xRM-Portals-Community-Edition/issues). Check [what has been tested](#what-has-been-tested) first.
- **If you're building a new portal,** also consider [Power Pages](https://learn.microsoft.com/en-us/power-pages/). This project is an option if you want to host the website yourself and use the standard data model.

All current work is on `dev`. The [main](https://github.com/amervitz/xRM-Portals-Community-Edition/tree/main) branch doesn't have these changes yet, and there is no packaged release.

This project resumed in 2026 after a six-year break. AI coding tools are used extensively, with human oversight.

## Who this is for

Many Adxstudio Portals projects run on Windows Server, SQL Server, SharePoint or Dynamics versions that Microsoft no longer supports. This project aims to provide a maintained portal that works with supported versions of these products, while maintaining compatibility for a potential move to Power Pages. You can move from Adxstudio Portals 7 to this open source version and stay on it, or use it as an intermediate step towards [Microsoft Power Pages](https://learn.microsoft.com/en-us/power-pages/).

| Product | Support status | What this project changes |
| --- | --- | --- |
| Windows Server for the portal | [2012 R2](https://learn.microsoft.com/en-us/lifecycle/products/windows-server-2012-r2) support has ended, including Extended Security Updates. [2016](https://learn.microsoft.com/en-us/lifecycle/products/windows-server-2016) support ends on January 12, 2027. | The portal targets .NET Framework 4.8.1, for Windows Server 2022 and 2025. See [System Requirements](#system-requirements). |
| Dynamics on-premises | [Dynamics CRM 2016 and Dynamics 365 8.x](https://learn.microsoft.com/en-us/lifecycle/products/dynamics-crm-2016-dynamics-365) support ended on January 13, 2026. [Version 9.x](https://learn.microsoft.com/en-us/lifecycle/products/dynamics-365-for-customer-engagement-apps-version-9x-onpremises-update) is supported until January 9, 2029. | Adds a connection option for on-premises servers, not yet tested against one. |
| SQL Server | [2016](https://learn.microsoft.com/en-us/lifecycle/products/sql-server-2016) support ended on July 14, 2026, except for paid Extended Security Updates. | Nothing. Dynamics determines [which versions you can use](https://learn.microsoft.com/en-us/dynamics365/customerengagement/on-premises/deploy/software-requirements-for-microsoft-dynamics-365-server?view=op-9-1#sql-server-editions). |
| SharePoint Server | [2016](https://learn.microsoft.com/en-us/lifecycle/products/sharepoint-server-2016) and [2019](https://learn.microsoft.com/en-us/lifecycle/products/sharepoint-server-2019) support ended on July 14, 2026. | Works with SharePoint Online. SharePoint Server connections haven't been tested against a live server. |

## What has been tested

GitHub Actions builds every push to `dev` in Debug and Release, but doesn't run tests. The results below come from manual, browser and scripted checks between September and December 2026.

| Area | Tested | Not tested |
| --- | --- | --- |
| Hosting | IIS on Windows 11, and Azure App Service | IIS on Windows Server, web farms, performance under load |
| Data | Dataverse online, with the `MicrosoftPortalBase` solution | Dynamics 365 on-premises, including Active Directory and internet-facing (IFD) sign-in |
| Upgrades | None | Upgrading an existing Adxstudio Portals 7 or Portals 8.3 deployment |
| Sign-in | Local accounts, email two-factor, Microsoft Entra ID, Entra External ID, Microsoft, Google, and SAML 2.0 and WS-Federation with Entra ID | AD FS, Facebook, Twitter, LinkedIn and Yahoo |
| Documents and files | SharePoint Online document grids, Azure Blob Storage | SharePoint Server |
| Cache updates | Azure Service Bus notifications from Dataverse | |
| Pages | Home, search, profile, forms, lists, notes, calendar, ratings and rich-text editors, in Microsoft Edge | Most commerce, products, conference, permits, scheduling and 311 service request pages, which need tables that the test environment doesn't have |

Some behavior differs from Power Pages on purpose. See [Differences from Power Pages](docs/design/power-pages-differences.md).

## Completed work

- **Platform:** All projects target .NET Framework 4.8.1.
- **NuGet packages:** Updated to their latest stable releases, except for [a few that are pinned or deprecated](docs/design/nuget-packages.md). None of the referenced versions had a known vulnerability in the [OSV database](https://osv.dev/) on December 29, 2026.
- **Client-side libraries:** jQuery, Bootstrap and the other libraries are updated, and most are now restored from npm. Bootstrap stays at 3.4.1 for compatibility with existing templates, with [security patches from Debian](docs/design/bootstrap-security.md). Scanners such as `npm audit` still flag it by version number.
- **Connections:** Added the Dataverse `ServiceClient` and the on-premises `CrmServiceClient`. SharePoint Online now uses certificate-based Microsoft Entra authentication.
- **Rich text:** Replaced CKEditor with Trumbowyg, and an Office component with an open source [HTML sanitizer](docs/design/html-sanitization.md).
- **Legacy features:** Removed the front-side content editor, the entity list OData feed, Windows Live ID sign-in, Azure Cloud Services hosting and others. See [Upgrading an existing deployment](#upgrading-an-existing-deployment).
- **Fixes:** Corrected sign-in, search indexing and Azure Blob Storage attachment problems.

The [Unreleased changelog](CHANGELOG.md#unreleased) lists every change.

## Remaining work

### Before a stable release

- [ ] **Finish the CodeQL security review.** As of December 29, 2026, 67 of the 159 alerts have been fixed or dismissed with a reason. Each of the other 92 needs to be checked, because an alert isn't always a real problem.
- [ ] **Investigate the [cross-site scripting report on the registration page](https://github.com/amervitz/xRM-Portals-Community-Edition/issues/122)** from 2020. It hasn't been confirmed or ruled out in the current code.
- [ ] **Test on-premises:** Dynamics 365, and SharePoint Server with Windows authentication.
- [ ] **Review the [open issues](https://github.com/amervitz/xRM-Portals-Community-Edition/issues).** They all date from 2017 to 2020 and need checking against the current code.
- [ ] **Check LinkedIn and Yahoo sign-in,** then update or remove them. Both use older sign-in APIs that new apps may not support, and Power Pages no longer lists Yahoo as a provider.
- [ ] **Merge `dev` into `main`.**

### Code quality

- [ ] Add an automated test project to the solution and run it in GitHub Actions.
- [ ] Add .NET analyzers and `.editorconfig` conventions to replace the removed FxCop and StyleCop rules, and enforce a warning baseline in GitHub Actions.

### Later improvements

- [ ] Limit cache invalidation to the portal's own website. In an environment with several websites, each portal currently processes changes to every website's records.

## Disclaimers

This project is licensed under the [MIT license](https://opensource.org/licenses/MIT), which provides access to the source code free of charge and without warranty of any kind.

This project only contains the source code for the portal web application and its dependent class libraries. The associated Dynamics 365 solutions and their components are distributed separately.

## Building

To build the project, install [Git](https://git-scm.com/downloads) and [Visual Studio 2026](https://learn.microsoft.com/en-us/visualstudio/install/install-visual-studio) with the **ASP.NET and web development** workload, the [.NET Framework 4.8.1 development tools](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net481), and [Node.js](https://nodejs.org/) 20 or later with npm.

The build restores client-side libraries automatically using the versions pinned in [package.json](package.json). The build applies Debian's [security patches](docs/design/bootstrap-security.md) to the Bootstrap 3 JavaScript.

For the current development version, clone the `dev` branch:

```sh
git clone --branch dev https://github.com/amervitz/xRM-Portals-Community-Edition.git
cd xRM-Portals-Community-Edition
```

The solution must be built with Visual Studio's MSBuild. `dotnet build` and `dotnet msbuild` can't build these .NET Framework projects: the .NET SDK has no WPF XAML compiler for them, its `AL` task doesn't support the parameters they use, and it doesn't include `Microsoft.WebApplication.targets` from the Visual Studio web development workload.

[GitHub Actions](.github/workflows/build.yml) restores packages and builds Debug and Release for pull requests and pushes to `dev`. Runtime validation requires a configured portal and CRM environment.

### Client bundles

[Build/bundle.mjs](Build/bundle.mjs) defines the script and stylesheet order. [ClientBundles.targets](Build/ClientBundles.targets) coordinates restore, bundling and publishing. MSBuild runs the bundle script on every build. Node checks each bundle and rebuilds only those with changed inputs or missing outputs. It writes their filenames to `bin/ClientBundles.json`, which [App_Start/BundlePaths.cs](Samples/MasterPortal/App_Start/BundlePaths.cs) reads. IIS doesn't serve `bin`, and a changed manifest restarts the application.

Build MasterPortal after changing scripts, styles or translations so the manifest lists the new bundles. `BundlePaths` selects the timeago translation by CRM language ID and falls back to English. Build dependency records stay under `obj/ClientBundles/`. Publish through MSBuild to include only current assets.

The filenames use the first ten hexadecimal digits of MD5 for cache versioning only. The preform and language scripts also include the installed Moment version. The `font-awesome` and `preform` stylesheets load after Bootstrap CSS and before theme overrides.

### Optional CDN for bundles

Set the website’s `/url/cdn` site setting to a trusted HTTPS base URL. For example, `https://cdn.example.com/assets` serves a bundle at `https://cdn.example.com/assets/dist/app.bundle-<hash>.js`. The base replaces the IIS application root. Configure the CDN to map that prefix to the portal root, including `img/` for images referenced by CSS. Verify the origin can serve these files before enabling the setting.

[BundlePaths.cs](Samples/MasterPortal/App_Start/BundlePaths.cs) reads the current website setting when rendering shared scripts and stylesheets. An empty or invalid value, a non-HTTPS URL, credentials, a query string or a fragment falls back to the local application. Clear the setting to switch back to local URLs. A valid but unreachable CDN does not trigger automatic failover. Setup validation stays local, and `Head/Icons` still overrides the default icon stylesheet.

### Visual Studio 2026

Open `Solutions\Portals\Portals.sln` in Visual Studio, restore NuGet packages, and build the `Portals` solution or the `MasterPortal` project.

### Command line

Open Developer PowerShell for Visual Studio with `nuget.exe` on your PATH. From the repository root, restore the packages and build the solution.

```powershell
nuget restore Solutions/Portals/Portals.sln -NonInteractive -ConfigFile Solutions/Portals/.nuget/NuGet.Config
msbuild Solutions/Portals/Portals.sln /m /nologo /v:minimal /p:Configuration=Debug '/p:Platform=Any CPU'
```

Use `/p:Configuration=Release` for a Release build. Add `/t:Rebuild` to force a full rebuild.

### VS Code

Run the default build task (**Terminal > Run Build Task**, or Ctrl+Shift+B), defined in [.vscode/tasks.json](.vscode/tasks.json). It finds Visual Studio's MSBuild, restores packages and builds the solution. Visual Studio 2026 must still be installed. Don't use C# Dev Kit's Build commands, because they run `dotnet build`.

## Deployment

xRM Portals Community Edition is a set of .NET class libraries and an ASP.NET web application called `MasterPortal`. After building the project, `MasterPortal` is run using conventional ASP.NET website hosting methods such as using [IIS](https://www.iis.net/) in on-premise environments, and [Azure Web Apps](https://docs.microsoft.com/en-ca/azure/app-service-web/app-service-web-overview) in cloud environments.

The `MasterPortal` web application  deployment is dependent upon schema (solutions) and data being installed in a Dynamics 365 instance. These components are downloaded from the [Microsoft Download Center](https://www.microsoft.com/en-us/download/details.aspx?id=55789) in the file `MicrosoftDynamics365PortalsSolutions.exe`. The components in this download have not been released under the MIT license and are not managed by the xRM Portals Community Edition project.

A full description of the deployment process is described in the file `Self-hosted_Installation_Guide_for_Portals.pdf` available for download on the [Microsoft Download Center](https://www.microsoft.com/en-us/download/details.aspx?id=55789).

## Upgrading an existing deployment

The original installation guide describes the 8.3 release. When deploying the current `dev` branch, use the build, connection and runtime requirements in this README and review the [Unreleased changelog](CHANGELOG.md#unreleased) for changes that affect existing deployments.

Custom templates that load `/js/default-1033.bundle.js` or another localized combined script directly should use the scripts supplied by the master page. Custom .NET integrations using `LocalizedScripts` or the old `ConfigureCulture` overload need updating. Remove the `System.Web.Optimization` namespace import if retaining an older Web.config.

The following legacy features have been removed to bring the project closer to the current Power Pages feature set, reduce reliance on obsolete components, and improve security and migration compatibility:

- The entity list OData feed (`/_odata`) has been removed to align with Power Pages' data access features. Integrations that call it need an alternative data access path.
- Web page and web file tracking has been removed to match Power Pages behavior. The **Enable Tracking** fields no longer cause the portal to create tracking records. Remove the `asyncTrackingEnabled` attribute from the `adxstudio.xrm` configuration section if it is present in your existing `Web.config`.
- Windows Live ID Web Authentication has been removed as an obsolete authentication integration. Existing deployments using it need to configure another provider compatible with their Power Pages migration plans.
- Azure Cloud Services (classic) hosting support has been removed as a retired hosting model. Use IIS or Azure App Service to host the web application.
- Removed legacy `Federation.axd` authentication. To enable external sign-in, configure an identity provider in the portal's site settings, such as AD FS with WS-Federation or Microsoft Entra ID with OpenID Connect.

## CRM connection configuration

Set the `OrganizationServiceType` app setting in `Web.config` to `ServiceClient` to connect through the Dataverse client, or `CrmServiceClient` for Dynamics 365 on-premises. An omitted or blank setting retains the legacy `OrganizationServiceProxy` client. Supply an `Xrm` connection string for the selected client and choose the base portal solution with the `PortalBaseSolution` app setting.

[Read the CRM connection configuration guide](docs/design/connection-configuration.md) for the `OrganizationServiceType` and `PortalBaseSolution` app settings and the `Xrm` connection string.

## SharePoint connection configuration

Add a connection string named `SharePoint` to the `<connectionStrings>` section of the portal's `Web.config`. It identifies the SharePoint site that the portal uses for document integration. See the [SharePoint connection configuration guide](docs/design/sharepoint-connection-configuration.md) for authentication settings and examples for SharePoint Online and on-premises SharePoint Server.

## Service Bus configuration

To refresh the portal's cache and search index soon after records change in Dataverse, add a connection string named `ServiceBus` for an Azure Service Bus namespace, and register Dataverse's Service Bus plug-in steps with `Scripts/ServiceBus/Register-ServiceBusNotifications.ps1`. See the [Service Bus configuration guide](docs/design/service-bus-configuration.md) for creating the namespace and topic, registering the steps and configuring the portal.

## Microsoft Entra ID sign-in configuration

To let users sign in with Microsoft Entra ID, register a single-tenant application with a certificate, install the certificate on the web server, and set the `Azure.Authentication.*`, `Azure.Graph.RootUrl` and `Azure.Certificate.ThumbprintPrimary` app settings. See the [Microsoft Entra ID sign-in configuration guide](docs/design/entra-id-configuration.md) for registering the application, installing the certificate on IIS or Azure App Service, and the app settings and site settings.

## System Requirements

The following requirements apply to the current `dev` branch and supersede older runtime and operating-system requirements in `Self-hosted_Installation_Guide_for_Portals.pdf`:

- Use x64 Windows Server 2022 or 2025 for server hosting, or Windows 11 for local development, with a release and edition still supported by Microsoft. .NET Framework 4.8.1 must be installed; it is included with Windows Server 2025 and Windows 11 version 22H2 and later. Windows 10 versions 20H2 through 22H2 are also compatible with .NET Framework 4.8.1, but should only be used while the installed edition remains covered by Microsoft support or Extended Security Updates ([download](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net481), [system requirements](https://learn.microsoft.com/en-us/dotnet/framework/get-started/system-requirements)).

- For IIS hosting, enable the operating system's IIS 10.0 web server and ASP.NET 4.x features. These Windows versions provide a newer IIS version than the installation guide's IIS 7.5 prerequisite.

- TLS 1.2 must remain enabled for outbound connections to Dataverse and authentication services. It is supported and enabled by default on the Windows versions above, so the older Windows 7 / Windows Server 2008 R2 enablement instructions are no longer needed ([Windows TLS support](https://learn.microsoft.com/en-us/windows/win32/secauthn/protocols-in-tls-ssl--schannel-ssp-)).

- The website must be set to run in 64-bit mode:

  IIS Application Pool:
   
  ![image](https://user-images.githubusercontent.com/10599498/30821566-03ec5466-a1e3-11e7-80bd-bb0b1c724452.png)

  Azure Web App:
   
  ![image](https://user-images.githubusercontent.com/10599498/30821633-468576ae-a1e3-11e7-8b45-e55df1742629.png)

- File system permissions need to be set for general functionality and search indexing to work. Refer to the [File System Permissions](https://github.com/amervitz/xRM-Portals-Community-Edition/wiki/File-System-Permissions) wiki page for full instructions.

- A machine key should be added to the web.config file to ensure cryptographic operations always use the same settings rather than using auto-generated encryption keys (e.g. when hosted a web farm or after application restarts). This can be accomplished using IIS Manager as described in the MSDN blog post [Easiest way to generate MachineKey](https://blogs.msdn.microsoft.com/amb/2012/07/31/easiest-way-to-generate-machinekey/). Adxstudio Portals 7.x used the validation method `SHA1` and the encryption method `AES`.

## Support

Contact me on [LinkedIn](https://www.linkedin.com/in/alanmervitz/).

## License

This project uses the [MIT license](https://opensource.org/licenses/MIT).

## Contributions

This project accepts community contributions through GitHub, following the [inbound=outbound](https://opensource.guide/legal/#does-my-project-need-an-additional-contributor-agreement) model as described in the [GitHub Terms of Service](https://help.github.com/articles/github-terms-of-service/#6-contributions-under-repository-license):
> Whenever you make a contribution to a repository containing notice of a license, you license your contribution under the same terms, and you agree that you have the right to license your contribution under those terms.

Please submit one pull request per issue so that we can easily identify and review the changes.
