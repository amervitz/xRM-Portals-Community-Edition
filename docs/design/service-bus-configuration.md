# Service Bus configuration

The portal caches Dataverse records in memory and keeps a search index on disk. Service Bus lets it refresh both soon after a record changes in Dataverse, instead of when the cache expires or the portal restarts. It's an alternative to the web notification URL. Changes to cached records typically show on the portal within seconds; Dataverse's asynchronous service sometimes takes up to about a minute.

It works like this:

1. Dataverse's built-in Azure-aware Service Bus plug-in posts each change to a Service Bus topic named `adxportaltopic`. You register a service endpoint and plug-in steps that tell it which changes to post.
2. At startup the portal creates its own subscriptions on the topic: one for each running instance's cache, and one for the site's search index. Each subscription accepts only messages from the portal's own Dataverse environment.
3. Every 2 seconds the portal receives new messages and invalidates the changed records in its cache and search index.

Setup takes four steps:

1. [Create the Service Bus namespace and topic](#1-create-the-service-bus-namespace-and-topic)
2. [Register the Dataverse service endpoint and steps](#2-register-the-dataverse-service-endpoint-and-steps)
3. [Configure the portal](#3-configure-the-portal)
4. [Verify](#4-verify)

## Requirements

- An Azure subscription where you can create a Service Bus namespace. The namespace must be the **Standard** or **Premium** tier, because the Basic tier doesn't support topics. Standard is enough for a portal. Both tiers are charged while the namespace exists.
- [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) and PowerShell 7 for the commands in this guide. You can also create the resources in the Azure portal.
- A Dataverse user or application user with the **System Administrator** role, to register the service endpoint and steps.
- Outbound access from the portal's web server to the namespace on TCP port 5671 (AMQP over TLS).
- The namespace must accept connections from Dataverse, so leave public network access enabled.

Use one namespace for each Dataverse environment, and don't use its topic for anything else. The portal deletes and recreates its subscriptions at startup.

## 1. Create the Service Bus namespace and topic

Run these commands in PowerShell from the repository root. Choose your subscription, resource group, Azure region and a globally unique namespace name. Pick a region close to the Dataverse environment and the portal. Keep the PowerShell session open: later steps use these variables.

```powershell
az login
az account set --subscription '<subscription-id>'

$resourceGroup = '<resource-group>'
$location      = '<azure-region>'                  # for example canadacentral
$namespace     = '<unique-service-bus-namespace>'  # for example contoso-portal-sb
$topic         = 'adxportaltopic'                  # fixed: the portal uses this name

# Skip this if the resource group already exists.
az group create --name $resourceGroup --location $location --output none
if ($LASTEXITCODE -ne 0) { throw 'Resource group creation failed.' }

az servicebus namespace create --resource-group $resourceGroup --name $namespace --location $location --sku Standard --min-tls 1.2 --output none
if ($LASTEXITCODE -ne 0) { throw 'Namespace creation failed.' }

az servicebus topic create --resource-group $resourceGroup --namespace-name $namespace --name $topic --output none
if ($LASTEXITCODE -ne 0) { throw 'Topic creation failed.' }
```

Then create two access policies, one for Dataverse and one for the portal, so each has only the rights it needs:

```powershell
# Dataverse only sends, and only to this topic.
az servicebus topic authorization-rule create --resource-group $resourceGroup --namespace-name $namespace --topic-name $topic --name dataverse-send --rights Send --output none
if ($LASTEXITCODE -ne 0) { throw 'Dataverse policy creation failed.' }

# The portal creates, updates and deletes its own subscriptions, and receives from them.
az servicebus namespace authorization-rule create --resource-group $resourceGroup --namespace-name $namespace --name portal --rights Manage Send Listen --output none
if ($LASTEXITCODE -ne 0) { throw 'Portal policy creation failed.' }
```

The portal needs **Manage** to manage its subscriptions. Azure requires Send and Listen whenever Manage is granted.

Don't create subscriptions yourself: the portal creates them at startup.

## 2. Register the Dataverse service endpoint and steps

[`Scripts/ServiceBus/Register-ServiceBusNotifications.ps1`](../../Scripts/ServiceBus/Register-ServiceBusNotifications.ps1) registers everything Dataverse needs to post changes to the topic. It changes only Dataverse, not the portal or Azure.

### Run the script

The script signs in to Dataverse in one of two ways:

- With the client-secret connection string named `Xrm` in `Samples/MasterPortal/Web.config`. This is the default. Use `-WebConfigPath` for another `Web.config`.
- With `-EnvironmentUrl` and `-AccessToken`, for example a token from the Azure CLI.

Pass it the Dataverse policy's connection string. The script doesn't print the key.

```powershell
$send = az servicebus topic authorization-rule keys list --resource-group $resourceGroup --namespace-name $namespace --topic-name $topic --name dataverse-send --query primaryConnectionString -o tsv
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($send)) { throw 'Could not retrieve the Dataverse policy connection string.' }

./Scripts/ServiceBus/Register-ServiceBusNotifications.ps1 -ServiceBusConnectionString $send
Remove-Variable send
```

To sign in with a token instead of the `Xrm` connection string:

```powershell
$environmentUrl = 'https://<org>.crm.dynamics.com'
$token = az account get-access-token --resource $environmentUrl --query accessToken -o tsv
./Scripts/ServiceBus/Register-ServiceBusNotifications.ps1 -ServiceBusConnectionString $send -EnvironmentUrl $environmentUrl -AccessToken $token
```

Add `-WhatIf` to see the changes without making them.

### What the script registers

The script registers one **service endpoint** named `xRM Portals cache invalidation`. The endpoint points at the topic and uses SAS key authentication and the JSON message format.

It also registers **plug-in steps** on that endpoint:

| Steps | Registered for | Why |
| --- | --- | --- |
| `Create`, `Update` and `Delete` | Each portal table. The default is every `adx_*` table except intersect tables. Add others with `-AdditionalTables`. | The portal caches these tables' records, so each change must invalidate them. |
| `Associate`, `Disassociate`, `Publish` and `PublishAll` | The whole environment: one step each. | Dataverse allows these messages only as organization-wide steps. Many-to-many changes, such as adding a web role to an entity permission, arrive as `Associate` and `Disassociate`. A publish refreshes the portal's metadata. |

Every step is asynchronous and post-operation, so a failed post never blocks a save in Dataverse. Each post runs as a system job, which deletes itself when it succeeds. Step names follow the pattern `xRM Portals cache invalidation: Update of adx_webpage`, so you can find them in the Plug-in Registration Tool by searching for the endpoint name.

The endpoint and steps are registered outside any solution, so exporting a solution doesn't carry them. Run the script in each environment.

### Choosing tables

A table needs steps if the portal shows or checks its records. Without steps, the portal doesn't hear about changes to that table, and a cached record can stay out of date until the portal restarts.

The `adx_*` tables hold the portal's configuration and content, so the script registers them by default. Add any other table the portal displays, for example in entity lists, entity forms or Liquid templates:

```powershell
./Scripts/ServiceBus/Register-ServiceBusNotifications.ps1 -ServiceBusConnectionString $send -AdditionalTables contact, account
```

Registering a table that the portal doesn't use costs only a system job for each change; the portal ignores those messages. Use `-Tables` to replace the default list instead of adding to it.

### When to run the script again

The script is safe to rerun. Each run updates the endpoint, including its key, and adds missing steps. It never changes or deletes existing steps. Run it again:

- After installing or upgrading a portal solution that adds `adx_*` tables.
- When the portal starts showing another table: pass it with `-AdditionalTables`.
- After you regenerate the Dataverse policy's key, or recreate the namespace.

To stop posting one table, delete its three steps in the Plug-in Registration Tool. To remove all the steps and the endpoint, run the script with `-Remove`:

```powershell
./Scripts/ServiceBus/Register-ServiceBusNotifications.ps1 -Remove
```

## 3. Configure the portal

The portal reads the connection string named `ServiceBus`. When it's set, Service Bus invalidation is on; without it, Service Bus invalidation is off.

Retrieve the portal policy's connection string. This copies it to the clipboard without printing it:

```powershell
$portal = az servicebus namespace authorization-rule keys list --resource-group $resourceGroup --namespace-name $namespace --name portal --query primaryConnectionString -o tsv
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($portal)) { throw 'Could not retrieve the portal policy connection string.' }
Set-Clipboard -Value $portal
Remove-Variable portal
```

### IIS

Add this entry to the existing `<connectionStrings>` section of the portal's `Web.config`. Paste the clipboard contents in place of the placeholder, then clear the clipboard with `Set-Clipboard -Value ''`.

```xml
<add name="ServiceBus" connectionString="Endpoint=sb://NAMESPACE.servicebus.windows.net/;SharedAccessKeyName=portal;SharedAccessKey=KEY" />
```

Don't commit a `Web.config` that contains the key to source control.

### Azure App Service

Set the connection string in the web app's configuration instead of `Web.config`. App Service supplies it to the portal at runtime under the same name:

```powershell
$webApp = '<web-app-name>'
$portal = az servicebus namespace authorization-rule keys list --resource-group $resourceGroup --namespace-name $namespace --name portal --query primaryConnectionString -o tsv
az webapp config connection-string set --resource-group $resourceGroup --name $webApp --connection-string-type Custom --settings "ServiceBus=$portal" --output none
Remove-Variable portal
```

Use the web app's resource group if it differs from the namespace's. Changing the setting restarts the web app.

### Restart the portal

Restart the portal (or recycle its application pool) and load a page. At startup the portal creates its subscriptions on the topic:

- **Cache:** one for each running instance, named from the instance. It's recreated at each start, because the cache starts empty. A subscription that no portal reads from for an hour is deleted automatically.
- **Search:** one for the site, named from the site name, and shared by all its instances. It's kept across restarts, so changes made while the portal is stopped still reach the search index. It's deleted automatically after 7 days without a reader.

Scaling out to several instances needs no extra setup: each instance creates its own cache subscription.

## 4. Verify

List the portal's subscriptions and their message counts:

```powershell
az servicebus topic subscription list --resource-group $resourceGroup --namespace-name $namespace --topic-name $topic --query '[].{name:name,active:countDetails.activeMessageCount,deadLetter:countDetails.deadLetterMessageCount}' -o table
```

There should be a cache subscription and a search subscription, and their active message counts should return to 0 within a few seconds of a change.

Then test end to end:

1. Load a portal page, so that it's cached.
2. Change something it shows in Dataverse, such as a content snippet or a web page's title.
3. Reload the page. It should show the change within a few seconds; occasionally it takes up to about a minute.
4. Undo the change.

## Keys

To rotate keys, regenerate one key at a time and update whatever uses it:

```powershell
# Portal policy: regenerate, then update ServiceBus with the new primary connection string.
az servicebus namespace authorization-rule keys renew --resource-group $resourceGroup --namespace-name $namespace --name portal --key PrimaryKey --output none

# Dataverse policy: regenerate, then rerun the registration script with the new connection string.
az servicebus topic authorization-rule keys renew --resource-group $resourceGroup --namespace-name $namespace --topic-name $topic --name dataverse-send --key PrimaryKey --output none
```

To avoid a gap while you update, point the portal or Dataverse at the policy's secondary connection string first, then regenerate the primary key.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| No subscriptions appear on the topic | Check that `ServiceBus` is set and that the portal was restarted and a page was loaded. Check the portal's trace log for Service Bus errors, and that the web server can reach the namespace on TCP port 5671. Check that the portal policy has Manage rights. |
| Subscriptions exist, but changes don't appear on the portal | In Dataverse, open **Settings → System Jobs** and look for failed jobs named after the steps. A failed job's message shows why Dataverse couldn't post, such as an invalid key. Check that the changed table has steps; see [Choosing tables](#choosing-tables). |
| System jobs fail with an authorization error | The Dataverse policy's key was regenerated, or the namespace was recreated. Rerun the registration script with the new connection string. |
| Subscriptions' active message counts keep growing | The portal isn't receiving. Check the portal's trace log, and that the portal is running. |

When no portal is running, Dataverse's posts still succeed: the topic discards messages that no subscription accepts.

## Removing Service Bus invalidation

1. Remove the `ServiceBus` connection string and restart the portal.
2. Run the registration script with `-Remove`. Do this before deleting the namespace; otherwise every change in Dataverse creates a failed system job.
3. Delete the namespace, which also deletes its topic and subscriptions:

   ```powershell
   az servicebus namespace delete --resource-group $resourceGroup --name $namespace
   ```
