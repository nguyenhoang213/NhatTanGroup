$workspacePath=Split-Path $PSScriptRoot -Parent
$websiteProject=Join-Path $workspacePath 'src/NhatTanWebsite.Web/NhatTanWebsite.Web.csproj'
dotnet run --project $websiteProject --no-launch-profile -c Release -- --environment Development --contentRoot (Split-Path $websiteProject -Parent) --database-status
exit $LASTEXITCODE
