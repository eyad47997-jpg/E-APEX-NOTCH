param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'portable-0.8')
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'E.DynamicIsland\E.DynamicIsland.csproj'
if (-not (Test-Path -LiteralPath $project)) { throw "Project not found: $project" }
$workspaceSdk = Join-Path $PSScriptRoot '..\..\work\sdk\dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $workspaceSdk) { (Resolve-Path $workspaceSdk).Path } else { (Get-Command dotnet -ErrorAction SilentlyContinue).Source }
if (-not $dotnet) { throw 'Install the official .NET 8 SDK first.' }
$sdkVersions = & $dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not ($sdkVersions -match '^8\.')) { throw 'The .NET 8 SDK is required. A runtime alone is not enough.' }

$nugetConfig = Join-Path $PSScriptRoot 'NuGet.Config'
& $dotnet restore $project --runtime win-x64 --configfile $nugetConfig
if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }

& $dotnet publish $project --configuration Release --runtime win-x64 --self-contained true --no-restore -p:PublishSingleFile=true -p:DebugType=none --output $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

Write-Host "EXE: $(Join-Path $OutputDirectory 'E.ApexNotch.exe')"
Write-Host 'Build does not digitally sign the EXE. Smart App Control may block it until it is signed by a trusted publisher or distributed through Microsoft Store.'
