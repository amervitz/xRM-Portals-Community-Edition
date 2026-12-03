<#
.SYNOPSIS
Registers the Dataverse Azure-aware (OOB) Service Bus plug-in for portal cache and search invalidation.

.DESCRIPTION
Creates or updates a Dataverse service endpoint for an Azure Service Bus topic, then registers
asynchronous post-operation steps that post the RemoteExecutionContext of each change to the topic:

- Create, Update and Delete for each portal table.
- Associate and Disassociate for all tables, for many-to-many relationships.
- Publish and PublishAll, which the portal treats as metadata changes.

The endpoint uses SAS key authentication and the JSON message format, which the portal reads.
The script is idempotent: rerunning it updates the endpoint and adds only missing steps. It never
changes or deletes existing steps. Use -Remove to delete the steps and the endpoint.

Steps are registered outside any solution, so run the script in each environment. Rerun it when the
portal starts using another table or a solution adds adx_ tables. For which tables need steps, and why,
see docs/design/service-bus-configuration.md.

Dataverse calls use either a bearer token (-AccessToken) or the client-secret connection string
named "Xrm" in the portal's Web.config. The identity needs the System Administrator role.

.PARAMETER ServiceBusConnectionString
A Service Bus connection string for a Send policy, which must include EntityPath (the topic), for
example a topic-scoped policy's connection string. Dataverse stores the key; it is not printed.

.PARAMETER Tables
Tables to register Create, Update and Delete steps for. Defaults to the environment's adx_ tables,
excluding intersect tables, which raise Associate and Disassociate instead.

.PARAMETER AdditionalTables
Tables to register in addition to -Tables or the default, such as tables shown by entity lists or
Liquid (for example contact, account).

.EXAMPLE
$send = az servicebus topic authorization-rule keys list -g xrmpce --namespace-name <ns> --topic-name adxportaltopic -n dataverse-send --query primaryConnectionString -o tsv
./Register-ServiceBusNotifications.ps1 -ServiceBusConnectionString $send
#>
[CmdletBinding(SupportsShouldProcess, DefaultParameterSetName = 'Register')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Register')]
    [string] $ServiceBusConnectionString,

    [Parameter(ParameterSetName = 'Register')]
    [string[]] $Tables,

    [Parameter(ParameterSetName = 'Register')]
    [string[]] $AdditionalTables = @(),

    [Parameter(Mandatory, ParameterSetName = 'Remove')]
    [switch] $Remove,

    [string] $EndpointName = 'xRM Portals cache invalidation',

    [string] $EnvironmentUrl,

    [string] $AccessToken,

    [string] $WebConfigPath = (Join-Path $PSScriptRoot '..\..\Samples\MasterPortal\Web.config')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function ConvertFrom-ConnectionString([string] $value) {
    $result = @{}
    foreach ($part in $value -split ';') {
        $index = $part.IndexOf('=')
        if ($index -gt 0) { $result[$part.Substring(0, $index).Trim()] = $part.Substring($index + 1).Trim() }
    }
    $result
}

function Get-DataverseConnection {
    if ($AccessToken) {
        if (-not $EnvironmentUrl) { throw '-EnvironmentUrl is required with -AccessToken.' }
        return @{ Url = $EnvironmentUrl.TrimEnd('/'); Token = $AccessToken }
    }

    [xml] $config = Get-Content -LiteralPath $WebConfigPath -Raw
    $node = $config.SelectSingleNode("//*[local-name()='connectionStrings']/*[local-name()='add'][@name='Xrm']")
    if ($null -eq $node) { throw "No 'Xrm' connection string in $WebConfigPath. Pass -EnvironmentUrl and -AccessToken instead." }
    $settings = ConvertFrom-ConnectionString $node.GetAttribute('connectionString')
    if ($settings['AuthType'] -ne 'ClientSecret') { throw "The 'Xrm' connection string must use AuthType=ClientSecret. Pass -EnvironmentUrl and -AccessToken instead." }

    $url = $settings['Url'].TrimEnd('/')
    if ($EnvironmentUrl -and $EnvironmentUrl.TrimEnd('/') -ne $url) { throw "-EnvironmentUrl does not match the 'Xrm' connection string ($url)." }
    $token = Invoke-RestMethod -Method Post -Uri "https://login.microsoftonline.com/$($settings['TenantId'])/oauth2/v2.0/token" -Body @{
        client_id     = $settings['AppId']
        client_secret = $settings['ClientSecret']
        grant_type    = 'client_credentials'
        scope         = "$url/.default"
    }
    @{ Url = $url; Token = $token.access_token }
}

$connection = Get-DataverseConnection

function Invoke-Dataverse([string] $Method, [string] $Path, $Body) {
    $request = @{
        Method  = $Method
        Uri     = "$($connection.Url)/api/data/v9.2/$Path"
        Headers = @{ Authorization = "Bearer $($connection.Token)"; 'OData-Version' = '4.0'; 'OData-MaxVersion' = '4.0'; Accept = 'application/json'; Prefer = 'return=representation' }
    }
    if ($null -ne $Body) {
        $request.Body = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 5 -Compress))
        $request.ContentType = 'application/json; charset=utf-8'
    }
    try { Invoke-RestMethod @request }
    catch {
        $detail = $_.ErrorDetails.Message
        throw "$Method $Path failed: $($_.Exception.Message) $detail"
    }
}

function Get-All([string] $Path) {
    $items = @()
    $response = Invoke-Dataverse GET $Path
    $items += $response.value
    while ($response.PSObject.Properties['@odata.nextLink']) {
        $next = $response.'@odata.nextLink'
        $response = Invoke-Dataverse GET ($next.Substring($next.IndexOf('/api/data/v9.2/') + 15))
        $items += $response.value
    }
    $items
}

function ConvertTo-ODataString([string] $value) { $value.Replace("'", "''") }

$endpoint = Get-All "serviceendpoints?`$select=serviceendpointid,name&`$filter=name eq '$(ConvertTo-ODataString $EndpointName)'" | Select-Object -First 1
$stepPrefix = "$EndpointName`: "

if ($Remove) {
    if ($null -eq $endpoint) { Write-Host "Service endpoint '$EndpointName' does not exist."; return }
    $steps = Get-All "sdkmessageprocessingsteps?`$select=sdkmessageprocessingstepid,name&`$filter=_eventhandler_value eq $($endpoint.serviceendpointid)"
    $removed = 0
    foreach ($step in $steps) {
        if ($PSCmdlet.ShouldProcess($step.name, 'Delete step')) {
            Invoke-Dataverse DELETE "sdkmessageprocessingsteps($($step.sdkmessageprocessingstepid))" | Out-Null
            $removed++
        }
    }
    if ($removed -eq @($steps).Count -and $PSCmdlet.ShouldProcess($EndpointName, 'Delete service endpoint')) {
        Invoke-Dataverse DELETE "serviceendpoints($($endpoint.serviceendpointid))" | Out-Null
        Write-Host "Removed $removed steps and service endpoint '$EndpointName'."
    }
    else {
        Write-Host "Removed $removed of $(@($steps).Count) steps; kept service endpoint '$EndpointName'."
    }
    return
}

# Service endpoint
$serviceBus = ConvertFrom-ConnectionString $ServiceBusConnectionString
foreach ($key in 'Endpoint', 'SharedAccessKeyName', 'SharedAccessKey', 'EntityPath') {
    if (-not $serviceBus[$key]) { throw "The Service Bus connection string has no $key. Use a Send policy connection string that includes EntityPath (the topic)." }
}
$namespaceUri = [Uri] $serviceBus['Endpoint']
$namespaceName = $namespaceUri.Host.Split('.')[0]

$endpointBody = @{
    name               = $EndpointName
    description        = 'Posts portal table changes to Azure Service Bus for xRM Portals cache and search invalidation.'
    contract           = 5   # Topic
    connectionmode     = 1   # Normal
    authtype           = 2   # SAS Key
    messageformat      = 2   # Json
    namespaceformat    = 2   # Namespace Address
    namespaceaddress   = "sb://$($namespaceUri.Host)"
    solutionnamespace  = $namespaceName
    path               = $serviceBus['EntityPath']
    saskeyname         = $serviceBus['SharedAccessKeyName']
    saskey             = $serviceBus['SharedAccessKey']
    userclaim          = 1   # None
}

if ($null -eq $endpoint) {
    if ($PSCmdlet.ShouldProcess($EndpointName, 'Create service endpoint')) {
        $endpoint = Invoke-Dataverse POST 'serviceendpoints' $endpointBody
        Write-Host "Created service endpoint '$EndpointName' ($($endpoint.serviceendpointid))."
    }
}
else {
    if ($PSCmdlet.ShouldProcess($EndpointName, 'Update service endpoint')) {
        Invoke-Dataverse PATCH "serviceendpoints($($endpoint.serviceendpointid))" $endpointBody | Out-Null
        Write-Host "Updated service endpoint '$EndpointName' ($($endpoint.serviceendpointid))."
    }
}
if ($null -eq $endpoint) { return }

# Tables
if (-not $Tables) {
    $Tables = (Invoke-Dataverse GET "EntityDefinitions?`$select=LogicalName,IsIntersect").value |
        Where-Object { $_.LogicalName -like 'adx_*' -and -not $_.IsIntersect } |
        ForEach-Object { $_.LogicalName }
}
$Tables = @($Tables) + @($AdditionalTables) | Where-Object { $_ } | ForEach-Object { $_.ToLowerInvariant() } | Sort-Object -Unique

# Steps
$messages = @{}
foreach ($name in 'Create', 'Update', 'Delete', 'Associate', 'Disassociate', 'Publish', 'PublishAll') {
    $messages[$name] = (Get-All "sdkmessages?`$select=sdkmessageid&`$filter=name eq '$name'" | Select-Object -First 1).sdkmessageid
}

$existing = @{}
Get-All "sdkmessageprocessingsteps?`$select=_sdkmessageid_value,_sdkmessagefilterid_value&`$filter=_eventhandler_value eq $($endpoint.serviceendpointid)" |
    ForEach-Object { $existing["$($_._sdkmessageid_value)|$($_._sdkmessagefilterid_value)"] = $true }

$created = 0
$skipped = 0

function Register-Step {
    [CmdletBinding(SupportsShouldProcess)]
    param([string] $MessageName, [string] $Table)

    $messageId = $messages[$MessageName]
    $filter = Get-All "sdkmessagefilters?`$select=sdkmessagefilterid,iscustomprocessingstepallowed&`$filter=_sdkmessageid_value eq $messageId and primaryobjecttypecode eq '$(ConvertTo-ODataString $Table)'" | Select-Object -First 1
    if ($null -eq $filter -or -not $filter.iscustomprocessingstepallowed) {
        Write-Warning "Skipping $MessageName of ${Table}: Dataverse does not allow steps for it."
        $script:skipped++
        return
    }
    if ($existing.ContainsKey("$messageId|$($filter.sdkmessagefilterid)")) { return }

    $label = if ($Table -eq 'none') { $MessageName } else { "$MessageName of $Table" }
    $body = @{
        name                                 = "$stepPrefix$label"
        description                          = "Posts the $label execution context to Azure Service Bus."
        mode                                 = 1   # Asynchronous
        stage                                = 40  # Post-operation
        rank                                 = 1
        supporteddeployment                  = 0   # Server only
        invocationsource                     = 0   # Parent
        asyncautodelete                      = $true
        'eventhandler_serviceendpoint@odata.bind' = "/serviceendpoints($($endpoint.serviceendpointid))"
        'sdkmessageid@odata.bind'            = "/sdkmessages($messageId)"
        'sdkmessagefilterid@odata.bind'      = "/sdkmessagefilters($($filter.sdkmessagefilterid))"
    }
    if ($PSCmdlet.ShouldProcess($body.name, 'Register step')) {
        Invoke-Dataverse POST 'sdkmessageprocessingsteps' $body | Out-Null
        $script:created++
    }
}

foreach ($table in $Tables) {
    foreach ($message in 'Create', 'Update', 'Delete') { Register-Step $message $table }
}
foreach ($message in 'Associate', 'Disassociate', 'Publish', 'PublishAll') { Register-Step $message 'none' }

Write-Host "Registered $created new steps for $(@($Tables).Count) tables; $skipped skipped."
