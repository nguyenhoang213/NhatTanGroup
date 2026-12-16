# Download the reviewed source photographs into this project; never run at web startup.
$ErrorActionPreference='Stop'
$workspacePath=Split-Path $PSScriptRoot -Parent
$manifestPath=Join-Path $workspacePath 'tools/design-studio/about-photo-sources.json'
$outputPath=Join-Path $workspacePath 'src/NhatTanWebsite.Web/wwwroot/images/properties'
New-Item -ItemType Directory -Force -Path $outputPath | Out-Null
$manifest=Get-Content -LiteralPath $manifestPath -Raw -Encoding utf8 | ConvertFrom-Json
$failed=0
foreach($photo in $manifest){
    if($photo.file -notmatch '^[a-z0-9-]+\.jpg$'){throw 'Invalid photo filename.'}
    $destination=Join-Path $outputPath $photo.file
    if(Test-Path -LiteralPath $destination){
        $existingBytes=[IO.File]::ReadAllBytes($destination)
        if($existingBytes.Length -gt 2 -and $existingBytes[0] -eq 255 -and $existingBytes[1] -eq 216 -and $existingBytes[2] -eq 255){Write-Output "Already local: $($photo.file)";continue}
        throw "Existing file is not a JPEG; preserved for review: $destination"
    }
    $temporary=$destination+'.download'
    try {
        Invoke-WebRequest -Uri $photo.url -OutFile $temporary -TimeoutSec 20 -UseBasicParsing
        $photoBytes=[IO.File]::ReadAllBytes($temporary)
        if($photoBytes.Length -lt 3 -or $photoBytes.Length -gt 10MB -or $photoBytes[0] -ne 255 -or $photoBytes[1] -ne 216 -or $photoBytes[2] -ne 255){throw 'Response is not a JPEG under 10 MB.'}
        Move-Item -LiteralPath $temporary -Destination $destination
        Write-Output "Imported: $($photo.file)"
    } catch {
        $failed++
        if(Test-Path -LiteralPath $temporary){Remove-Item -LiteralPath $temporary}
        Write-Warning "Could not import $($photo.file): $($_.Exception.Message)"
    }
}
if($failed){throw "$failed photographs remain unavailable. Existing photographs were preserved."}
