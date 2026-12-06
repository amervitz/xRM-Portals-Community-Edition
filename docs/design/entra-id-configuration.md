# Microsoft Entra ID sign-in configuration

The portal can sign users in with Microsoft Entra ID (formerly Azure Active Directory). A user who signs in for the first time registers as a new contact. Like Power Pages, the portal can read that contact's email address from Microsoft Graph, because Entra ID sign-in tokens carry no email claim by default.

Setup takes five steps:

1. [Create the portal certificate](#1-create-the-portal-certificate)
2. [Register the Entra ID application](#2-register-the-entra-id-application)
3. [Install the certificate on the web server](#3-install-the-certificate-on-the-web-server)
4. [Configure the portal](#4-configure-the-portal)
5. [Verify](#5-verify)

The app settings keep their original `Azure.*` names, such as `Azure.Authentication.ClientId`.

## How it works

- **Sign-in.** The portal signs users in with OpenID Connect against a single-tenant Entra ID application. The sign-in button appears when the client ID, tenant ID, root URL and redirect URI app settings are all set.
- **Email at registration.** When a new user's sign-in has no email claim, and `Azure.Graph.RootUrl` is set, the portal redeems the sign-in's authorization code for a Microsoft Graph token. It then reads the user from `/me` and gives the new contact the user's `mail`, or the user principal name when `mail` is empty. Without `Azure.Graph.RootUrl`, or when the lookup fails, the contact gets the user principal name. A failed lookup is logged, and registration continues.
- **The portal certificate.** Redeeming the authorization code needs a certificate registered on the application; the application has no client secret. The same certificate, named by `Azure.Certificate.ThumbprintPrimary`, also signs the tokens that the portal's OAuth 2.0 implicit grant endpoints issue (`/_services/auth/authorize`, `/_services/auth/token` and `/_services/auth/publickey`). It also encrypts the search index when `EncryptIndex` is `true`.

## Requirements

- A Microsoft Entra tenant, and an administrator who can register applications and grant admin consent.
- PowerShell on the web server, run as an administrator, to create or install the certificate.
- The [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli), if you register the application with the commands in this guide. You can also use the Microsoft Entra admin center.
- On Azure App Service, the **Basic** tier or higher, which supports uploaded private certificates.

## 1. Create the portal certificate

Skip this step if your organization issues the certificate. Use a 2048-bit or longer RSA key, and see [Using a certificate from a file](#using-a-certificate-from-a-file).

The key must use a legacy CryptoAPI provider, such as **Microsoft Enhanced RSA and AES Cryptographic Provider**. The token endpoints need such a key; a CNG key, such as one from **Microsoft Software Key Storage Provider**, makes them fail. Entra ID sign-in and the Graph lookup work with either.

### For IIS

Run this in Windows PowerShell (`powershell.exe`) as an administrator on the web server. It creates the certificate in the **Local Computer → Personal** store (`LocalMachine\My`) with a private key that can't be exported, and exports the public certificate for the application. Set the expiry according to your organization's certificate policy.

```powershell
$certificate = New-SelfSignedCertificate `
    -Subject 'CN=xRM Portals' `
    -CertStoreLocation 'Cert:\LocalMachine\My' `
    -Provider 'Microsoft Enhanced RSA and AES Cryptographic Provider' `
    -KeyAlgorithm RSA -KeyLength 2048 -KeySpec KeyExchange `
    -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddYears(1)
Export-Certificate -Cert $certificate -FilePath '.\portal.cer'
$certificate.Thumbprint
```

Record the thumbprint. Keep the PowerShell session open: step 3 uses `$certificate`.

### For Azure App Service

App Service needs the certificate with its private key as a password-protected `.pfx` file. Create it on any Windows computer, export both files, then delete the local copy:

```powershell
$certificate = New-SelfSignedCertificate `
    -Subject 'CN=xRM Portals' `
    -CertStoreLocation 'Cert:\CurrentUser\My' `
    -Provider 'Microsoft Enhanced RSA and AES Cryptographic Provider' `
    -KeyAlgorithm RSA -KeyLength 2048 -KeySpec KeyExchange `
    -KeyExportPolicy Exportable -NotAfter (Get-Date).AddYears(1)
$password = Read-Host -AsSecureString 'PFX password'
Export-PfxCertificate -Cert $certificate -FilePath '.\portal.pfx' -Password $password
Export-Certificate -Cert $certificate -FilePath '.\portal.cer'
$certificate.Thumbprint
Remove-Item "Cert:\CurrentUser\My\$($certificate.Thumbprint)"
```

Store `portal.pfx` and its password securely, and delete them once the certificate is uploaded.

## 2. Register the Entra ID application

Register a single-tenant application in the tenant whose users sign in to the portal.

### In the Microsoft Entra admin center

1. Open **App registrations → New registration**. Select **Accounts in this organizational directory only**. Under **Redirect URI**, select **Web** and enter the portal's root URL, such as `https://portal.contoso.com`.
2. Copy the **Directory (tenant) ID** and **Application (client) ID** from **Overview**.
3. Under **Authentication**, add the root URL of every other host name the portal answers on. Under **Implicit grant and hybrid flows**, select **ID tokens**. The portal requests an ID token and an authorization code together.
4. Under **Certificates & secrets → Certificates**, upload `portal.cer`.
5. Under **API permissions**, check that **Microsoft Graph → User.Read** (delegated) is listed. New registrations include it; add it if it's missing. Then select **Grant admin consent**, so the email lookup can get a Microsoft Graph token for every user without asking them to consent.

### With the Azure CLI

Run this in PowerShell, signed in as an administrator of the tenant:

```powershell
az login --tenant '<tenant-id>'

$portalUrl = 'https://portal.contoso.com'
$graph     = '00000003-0000-0000-c000-000000000000'   # Microsoft Graph
$userRead  = 'e1fe6dd8-ba31-4d61-89e7-88639da4683d'   # User.Read (delegated)

$clientId = az ad app create --display-name 'xRM Portals' --sign-in-audience AzureADMyOrg `
    --web-redirect-uris $portalUrl --enable-id-token-issuance true --query appId -o tsv
az ad sp create --id $clientId --output none

# Upload the public certificate in PEM format.
certutil -encode .\portal.cer .\portal.pem | Out-Null
az ad app credential reset --id $clientId --cert '@portal.pem' --append --output none

az ad app permission add --id $clientId --api $graph --api-permissions "$userRead=Scope"
az ad app permission admin-consent --id $clientId

$clientId
```

To register more host names, pass them all to `az ad app update --id $clientId --web-redirect-uris`, because the command replaces the list.

A newly uploaded certificate can take a few minutes to take effect. Until then, the email lookup fails, and new contacts get the user principal name.

## 3. Install the certificate on the web server

The portal looks for the certificate in the `CurrentUser\My` store of the account it runs as, then in `LocalMachine\My`. It uses the first store that has a match.

### IIS

If you created the certificate in step 1, it's already in `LocalMachine\My`. Give the application pool's identity read access to its private key. Run this in the same Windows PowerShell session, setting `$identity` to the application pool's identity:

```powershell
$identity = 'IIS AppPool\MasterPortal'

$container = $certificate.PrivateKey.CspKeyContainerInfo.UniqueKeyContainerName
$keyPath = Join-Path "$env:ProgramData\Microsoft\Crypto\RSA\MachineKeys" $container
$acl = Get-Acl -LiteralPath $keyPath
$acl.AddAccessRule([System.Security.AccessControl.FileSystemAccessRule]::new($identity, 'Read', 'Allow'))
Set-Acl -LiteralPath $keyPath -AclObject $acl
```

You can also use **Manage Private Keys** on the certificate under **Personal → Certificates** in `certlm.msc`.

### Azure App Service

Upload the `.pfx` file, and tell App Service to load the certificate for the portal:

```powershell
$resourceGroup = '<resource-group>'
$webApp        = '<web-app-name>'
$thumbprint    = '<certificate-thumbprint>'

az webapp config ssl upload --resource-group $resourceGroup --name $webApp `
    --certificate-file .\portal.pfx --certificate-password '<pfx-password>' --query thumbprint -o tsv
az webapp config appsettings set --resource-group $resourceGroup --name $webApp `
    --settings "WEBSITE_LOAD_CERTIFICATES=$thumbprint" --output none
```

App Service loads the certificate into `CurrentUser\My`, where the portal finds it.

### Using a certificate from a file

To install a `.pfx` file on IIS with a legacy CryptoAPI key, import it from an elevated command prompt with:

```cmd
certutil -csp "Microsoft Enhanced RSA and AES Cryptographic Provider" -importpfx portal.pfx
```

Then grant the application pool's identity read access to its private key, as above.

## 4. Configure the portal

### App settings

Add these to the `<appSettings>` section of the portal's `Web.config`. On App Service, you can set them as the web app's application settings instead.

```xml
<add key="Azure.Authentication.ClientId" value="APPLICATION-CLIENT-ID" />
<add key="Azure.Authentication.TenantId" value="DIRECTORY-TENANT-ID" />
<add key="Azure.Authentication.RootUrl" value="https://login.microsoftonline.com/" />
<add key="Azure.Authentication.RedirectUri" value="https://portal.contoso.com" />
<add key="Azure.Graph.RootUrl" value="https://graph.microsoft.com" />
<add key="Azure.Certificate.ThumbprintPrimary" value="CERTIFICATE-THUMBPRINT" />
```

| App setting | What it configures | When omitted |
| --- | --- | --- |
| `Azure.Authentication.ClientId` | The application (client) ID. | Entra ID sign-in is off. |
| `Azure.Authentication.TenantId` | The directory (tenant) ID. | Entra ID sign-in is off. |
| `Azure.Authentication.RootUrl` | The Entra ID sign-in endpoint. The portal adds the tenant ID. | Entra ID sign-in is off. |
| `Azure.Authentication.RedirectUri` | The URL that users sign in on. It must be a registered redirect URI. Redeeming the authorization code for the email lookup uses it, so set it to the host name users sign in on. | Entra ID sign-in is off. |
| `Azure.Graph.RootUrl` | The Microsoft Graph root URL for the email lookup. | The email lookup is off. |
| `Azure.Certificate.ThumbprintPrimary` | The portal certificate's thumbprint. | The email lookup and the token endpoints fail. |
| `Azure.Certificate.ThumbprintSecondary` | A second certificate, tried after the primary one. Use it while you replace the certificate. | Only the primary certificate is used. |
| `Azure.Certificate.FindByTimeValid` | Whether to skip certificates that aren't yet valid or have expired. | `true` |

For a national cloud, use its endpoints:

| Cloud | `Azure.Authentication.RootUrl` | `Azure.Graph.RootUrl` |
| --- | --- | --- |
| Global | `https://login.microsoftonline.com/` | `https://graph.microsoft.com` |
| US Government GCC High | `https://login.microsoftonline.us/` | `https://graph.microsoft.us` |
| US Government DoD | `https://login.microsoftonline.us/` | `https://dod-graph.microsoft.us` |
| China operated by 21Vianet | `https://login.partner.microsoftonline.cn/` | `https://microsoftgraph.chinacloudapi.cn` |

### Site settings

These optional site settings are read when the portal starts:

| Site setting | What it configures | Default |
| --- | --- | --- |
| `Authentication/Registration/AzureADLoginEnabled` | Whether Entra ID sign-in is available. | `true` |
| `Authentication/OpenIdConnect/AzureAD/Caption` | The sign-in button's caption. | `Azure AD` |
| `Authentication/OpenIdConnect/AzureAD/RegistrationEnabled` | Whether a new user can register as a contact by signing in. | `true` |
| `Authentication/OpenIdConnect/AzureAD/AllowContactMappingWithEmail` | Whether a new user's sign-in is linked to an existing contact with the same email address. | `false` |
| `Authentication/OpenIdConnect/AzureAD/ExternalLogoutEnabled` | Whether signing out of the portal also signs the user out of Entra ID. | `false` |
| `Authentication/OpenIdConnect/AzureAD/RegistrationClaimsMapping` | Claims copied to the new contact's columns at registration, as a comma-separated list of `column=claim type` pairs, such as `nickname=http://schemas.xmlsoap.org/ws/2005/05/identity/claims/givenname`. Use the claim type as the portal receives it: common claims arrive with full URIs, as in the example. | None |
| `Authentication/OpenIdConnect/AzureAD/LoginClaimsMapping` | Claims copied to the contact's columns at each sign-in, in the same format. | None |
| `Authentication/Registration/LoginButtonAuthenticationType` | Set to `https://login.microsoftonline.com/<tenant-id>/` to make the sign-in link go straight to Entra ID. | None |

Recycle the application pool, or restart the web app, after changing app settings or these site settings.

## 5. Verify

1. Open the portal's sign-in page. It shows a button with the caption from `Authentication/OpenIdConnect/AzureAD/Caption`.
2. Sign in with a user who hasn't used the portal before. The portal registers a new contact.
3. Open the contact in Dataverse. Its email address is the user's `mail` in Entra ID. If the user has no `mail`, it's their user principal name.
4. Sign out and sign in again with the same user. The portal signs in to the same contact.
5. Open `/_services/auth/publickey`. It returns the certificate's public key in PEM format.

## Replacing the certificate

1. Create the new certificate, upload its public certificate to the application, and install it on the web server, as in steps 1 to 3.
2. Set `Azure.Certificate.ThumbprintSecondary` to the new thumbprint, so the portal can use either certificate.
3. When the new certificate is in place everywhere, set `Azure.Certificate.ThumbprintPrimary` to the new thumbprint, and remove `Azure.Certificate.ThumbprintSecondary`.
4. Remove the old certificate from the application and the web server.

Tokens from the token endpoints are signed with the primary certificate. Services that verify those tokens need the new public key from `/_services/auth/publickey` once you switch.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| No Entra ID button on the sign-in page | All four `Azure.Authentication.*` app settings are set, and `Authentication/Registration/AzureADLoginEnabled` isn't `false`. |
| Entra ID shows `AADSTS50011` (redirect URI mismatch) | The host name users sign in on is registered as a redirect URI. The portal sends the current request's host name. |
| New contacts get the user principal name, not the user's `mail` | `Azure.Graph.RootUrl` is set. The user has a `mail` value in Entra ID. Microsoft Graph `User.Read` is granted. The certificate is registered on the application, and was uploaded at least a few minutes ago. The portal's trace log shows the lookup's error. |
| The trace log shows `CertificateNotFoundException` | The thumbprint is correct and has no hidden characters. The certificate is in `CurrentUser\My` or `LocalMachine\My`, and hasn't expired. On IIS, the application pool's identity can read the private key. On App Service, `WEBSITE_LOAD_CERTIFICATES` names the thumbprint. |
| Entra ID rejects the token request with `AADSTS700027` | The certificate isn't registered on the application, or a different certificate was installed. |
| `/_services/auth/token` or `/_services/auth/publickey` fails | The certificate's private key uses a CNG provider. Recreate or reimport the certificate with a legacy CryptoAPI provider. |
