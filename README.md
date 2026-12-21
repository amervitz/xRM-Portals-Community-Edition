# xRM Portals Community Edition

[![Build](https://github.com/amervitz/xRM-Portals-Community-Edition/actions/workflows/build.yml/badge.svg?branch=dev&event=push)](https://github.com/amervitz/xRM-Portals-Community-Edition/actions/workflows/build.yml)

Work on this project has resumed on an informal basis after a six-year hiatus, out of personal interest.

The code in this repo requires substantial updates to be considered up to date and secure, and should only be used for hobby and research purposes for the foreseeable future.

The `dev` branch is used for active development and is undergoing substantial modernization to improve usability, adopt current standards, and replace insecure libraries. Test coverage will vary, and the branch is not guaranteed to compile or run without errors.

See [Modernization progress](#modernization-progress) for completed milestones and remaining work.

AI coding tools will be used extensively, with human oversight.

The [main](https://github.com/amervitz/xRM-Portals-Community-Edition/tree/main) branch is considered the official release version and eventually will be updated with the changes made in the `dev` branch.

---

xRM Portals Community Edition is a fork of the open source release of [Portal Capabilities for Microsoft Dynamics 365](https://docs.microsoft.com/en-us/dynamics365/customer-engagement/portals/administer-manage-portal-dynamics-365) version 8.3. It continues from the [announced one-time release of Portals source code](https://roadmap.dynamics.com/?i=e2f80f10-118c-e711-8118-3863bb36dd08#) made available on the [Microsoft Download Center](https://www.microsoft.com/en-us/download/details.aspx?id=55789) under the MIT license.

xRM Portals Community Edition enables portal deployments for Dynamics 365 online and on-premises environments, and allows developers to customize the code to suit their specific business needs.

## Objectives

xRM Portals Community Edition allows for an intermediary migration path from Adxstudio Portals 7, to this open source version of portals, towards upgrading to [Microsoft Power Pages](https://learn.microsoft.com/en-us/power-pages/).

New portal implementations should use [Microsoft Power Pages](https://learn.microsoft.com/en-us/power-pages/). This project is intended only for maintaining or migrating existing deployments and is not recommended for new portal development.

Additional scenarios for using this project may emerge in the future as the renewed development initiative matures.

## Modernization progress

Modernization is underway on `dev`. The work so far establishes a newer build baseline, updates dependencies incrementally, and fixes compatibility and runtime issues while retaining the existing ASP.NET MVC application.

Completed milestones:

- **Build baseline:** All projects target .NET Framework 4.8.1, with GitHub Actions configured to restore and build the solution in Debug and Release.
- **CRM connectivity:** Added Dataverse `ServiceClient` and on-premises `CrmServiceClient` connection options, updated CRM SDK dependencies, and documented client and base-solution selection.
- **SharePoint connectivity:** Updated SharePoint Online document operations to use certificate-based Microsoft Entra app authentication, replaced bundled client DLLs with the SharePoint Online CSOM package, and documented Online and on-premises connection settings.
- **NuGet packages:** All NuGet packages are updated to their latest stable releases, with a few exceptions that are pinned for Power Pages compatibility or kept for dependencies that need them. None of the referenced package versions have a reported vulnerability. See [Pinned, deprecated and excluded NuGet packages](docs/design/nuget-packages.md) for the exceptions.
- **Rich-text submissions:** See [HTML sanitization](docs/design/html-sanitization.md) for supported formatting, differences from Power Pages and upgrade guidance.
- **Legacy cleanup:** Removed the entity list OData feed, Windows Live ID authentication, Azure Cloud Services (classic) hosting, page/file tracking and Microsoft-internal telemetry integrations. See [upgrade guidance](#upgrading-an-existing-deployment) for deployment impacts.
- **Runtime fixes:** Addressed sign-in page output caching and return URL issues, Azure Blob Storage attachment handling, and search indexing in environments that also contain Power Pages enhanced-model tables.

Modernization is ongoing, and the scope and direction may evolve as work progresses. Compatibility, stability and readiness for broader use are still being assessed.

See the [Unreleased changelog](CHANGELOG.md#unreleased) for individual changes.

### Remaining modernization work

- [ ] Update the client-side libraries (jQuery, Bootstrap and others) to the versions Power Pages serves, where those versions are available under a suitable open source license. Otherwise, decide on another approach.
- [ ] Resolve the CodeQL code scanning alerts.
- [ ] Add modern .NET analyzers to replace the removed legacy FxCop analysis.
- [ ] Replace the removed StyleCop rules with `.editorconfig` conventions and actively maintained analyzers where needed.
- [ ] Establish an analyzer warning baseline and enforce it in continuous integration.
- [ ] Validate Windows authentication and portal document operations against an on-premises SharePoint Server environment.
- [ ] Check the LinkedIn and Yahoo sign-in providers against Power Pages, then update or remove them. Both use older sign-in APIs that new LinkedIn and Yahoo apps may not support, and Power Pages no longer lists Yahoo as a provider.

### Future enhancements

- [ ] **Optimization:** limit cache invalidation to the portal's own website. In an environment with several websites, each portal currently processes changes to every website's records.

## Disclaimers

This project is licensed under the [MIT license](https://opensource.org/licenses/MIT), which provides access to the source code free of charge and without warranty of any kind.

This project only contains the source code for the portal web application and its dependent class libraries. The associated Dynamics 365 solutions and their components are distributed separately.

## Building

To build the project, install [Git](https://git-scm.com/downloads) and [Visual Studio 2026](https://learn.microsoft.com/en-us/visualstudio/install/install-visual-studio) with the **ASP.NET and web development** workload, the [.NET Framework 4.8.1 development tools](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net481), and [Node.js](https://nodejs.org/) 20 or later with npm.

The build restores client-side libraries automatically using the versions pinned in [package.json](package.json). Bootstrap CSS and fonts come from npm. Bootstrap JavaScript comes from Debian for its [security fixes](docs/design/bootstrap-security.md).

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
