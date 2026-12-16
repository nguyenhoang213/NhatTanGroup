param([ValidateSet('Debug','Release')][string]$Configuration='Release')
$ErrorActionPreference='Stop'
$workspacePath=Split-Path $PSScriptRoot -Parent
$websiteProject=Join-Path $workspacePath 'src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj'
dotnet run --project $websiteProject --no-launch-profile -c $Configuration -- --environment Development --contentRoot (Split-Path $websiteProject -Parent) --urls 'https://localhost:7240;http://localhost:5240'
exit $LASTEXITCODE
