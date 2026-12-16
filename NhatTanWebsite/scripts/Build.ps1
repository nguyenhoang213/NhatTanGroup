param([ValidateSet('Debug','Release')][string]$Configuration='Release')
$workspacePath=Split-Path $PSScriptRoot -Parent
dotnet build (Join-Path $workspacePath 'NhatTanWebsite.slnx') -c $Configuration
exit $LASTEXITCODE
