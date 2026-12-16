param([ValidateSet('Offline','VisualBuilder','VisualBuilderAll','VisualBuilderSql','SqlServer','CmsLocal','MapLive','SignatureDesign')][string]$Suite='Offline')
$workspacePath=Split-Path $PSScriptRoot -Parent
Push-Location $workspacePath
try {
    $testArguments=@('run','--project','tests/NhatTanWebsite.Tests.csproj','-c','Release')
    if($Suite -eq 'VisualBuilder'){$testArguments+=@('--','--visual-builder')}
    if($Suite -eq 'VisualBuilderAll'){$testArguments+=@('--','--visual-builder-all')}
    if($Suite -eq 'MapLive'){$testArguments+=@('--','--map-live')}
    if($Suite -eq 'SignatureDesign'){$testArguments+=@('--','--signature-design')}
    if($Suite -eq 'VisualBuilderSql'){$testArguments+=@('--','--visual-builder-sql')}
    if($Suite -eq 'SqlServer'){$testArguments+=@('--','--sql-server')}
    if($Suite -eq 'CmsLocal'){$testArguments+=@('--','--cms-local')}
    & dotnet @testArguments
    $testResult=$LASTEXITCODE
}
finally { Pop-Location }
exit $testResult
