$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $repo
try {
    $jobs=@(
        @('src/NhatTanHRM.Web/NhatTanHRM.csproj','linux-x64','web'),
        @('src/NhatTanHRM.ISUP.Worker/NhatTanHRM.ISUP.Worker.csproj','linux-x64','worker'),
        @('deployment/ubuntu/PortableKeys/PortableKeys.csproj','win-x64','portable-keys-windows'),
        @('deployment/ubuntu/PortableKeys/PortableKeys.csproj','linux-x64','portable-keys-linux')
    )
    foreach($job in $jobs) {
        $project,$rid,$folder=$job
        & dotnet publish $project -c Release -r $rid --self-contained false --artifacts-path artifacts/linux-production/build -o "artifacts/linux-production/$folder" -p:UseSharedCompilation=false -v:minimal
        if($LASTEXITCODE -ne 0){throw "Publish failed: $folder"}
    }
    & python deployment/ubuntu/build-bundle.py
    if($LASTEXITCODE -ne 0){throw 'Packaging failed.'}
} finally {Pop-Location}
