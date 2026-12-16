param([switch]$Apply)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$protectedArtifacts=@('tools','software-release','isup-worker-local','retained-runtime-files')
$processes=@(Get-CimInstance Win32_Process)
$candidates=[System.Collections.Generic.List[string]]::new()
$stack=[System.Collections.Generic.Stack[string]]::new()
foreach($area in @('artifacts','tests','tools')){$stack.Push((Join-Path $repo $area))}
while($stack.Count){
    $directory=$stack.Pop()
    foreach($child in Get-ChildItem -LiteralPath $directory -Directory -Force){
        if($child.Attributes -band [IO.FileAttributes]::ReparsePoint){continue}
        if($child.Name -in @('.git','.vs','node_modules','PrivateUploads','uploads','App_Data','IsupKeys')){continue}
        if($directory -eq (Join-Path $repo 'artifacts') -and $child.Name -in $protectedArtifacts){continue}
        if($child.Name -in @('bin','obj')){
            if($child.FullName.StartsWith((Join-Path $repo 'artifacts')+'\',[StringComparison]::OrdinalIgnoreCase) -or
               @(Get-ChildItem -LiteralPath $directory -Filter '*.csproj' -File).Count){$candidates.Add($child.FullName)}
        }else{$stack.Push($child.FullName)}
    }
}
$results=[System.Collections.Generic.List[object]]::new()
$before=(Get-PSDrive C).Free
foreach($candidate in $candidates){
    $path=(Resolve-Path -LiteralPath $candidate).Path
    if(-not $path.StartsWith($repo+'\',[StringComparison]::OrdinalIgnoreCase) -or (Split-Path $path -Leaf) -notin @('bin','obj')){throw 'Cleanup target escaped the workspace or is not build output.'}
    $relative=$path.Substring($repo.Length+1)
    $buildRoot=Split-Path $path -Parent
    if($relative -notmatch '^(artifacts|tests|tools)\\' -or $relative -match '^artifacts\\(tools|software-release|isup-worker-local|retained-runtime-files)\\'){throw 'Protected cleanup target.'}
    $active=@($processes | Where-Object {($_.ExecutablePath -and ($_.ExecutablePath.StartsWith($path+'\',[StringComparison]::OrdinalIgnoreCase) -or $_.ExecutablePath.StartsWith($buildRoot+'\bin\',[StringComparison]::OrdinalIgnoreCase))) -or ($_.CommandLine -and ($_.CommandLine.IndexOf($path+'\',[StringComparison]::OrdinalIgnoreCase) -ge 0 -or $_.CommandLine.IndexOf($buildRoot+'\bin\',[StringComparison]::OrdinalIgnoreCase) -ge 0))})
    if($active.Count){$results.Add([pscustomobject]@{Path=$relative;Status='Running';Bytes=0});continue}
    if(@(git -C $repo ls-files -- $relative).Count){$results.Add([pscustomobject]@{Path=$relative;Status='Tracked';Bytes=0});continue}
    $directories=@(Get-Item -LiteralPath $path)+@(Get-ChildItem -LiteralPath $path -Directory -Recurse -Force)
    if(@($directories | Where-Object {($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $_.Name -in @('PrivateUploads','uploads','App_Data','IsupKeys')}).Count){$results.Add([pscustomobject]@{Path=$relative;Status='ProtectedContent';Bytes=0});continue}
    $bytes=(Get-ChildItem -LiteralPath $path -File -Recurse -Force | Measure-Object -Property Length -Sum).Sum
    if($Apply){
        # Re-resolve and check the absolute target immediately before recursive deletion.
        $resolved=(Resolve-Path -LiteralPath $path).Path
        if($resolved -ne $path -or -not $resolved.StartsWith($repo+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Cleanup target changed.'}
        Remove-Item -LiteralPath ('\\?\'+$resolved) -Recurse -Force
    }
    $results.Add([pscustomobject]@{Path=$relative;Status=if($Apply){'Removed'}else{'Planned'};Bytes=[long]$bytes})
}
$results | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath (Join-Path $repo 'artifacts/build-output-cleanup-20261208.json') -Encoding UTF8
$selected=@($results | Where-Object {$_.Status -in @('Planned','Removed')})
[pscustomobject]@{Mode=if($Apply){'Apply'}else{'Preview'};Directories=$selected.Count;BuildGiB=[math]::Round(($selected | Measure-Object -Property Bytes -Sum).Sum/1GB,2);FreeGiBBefore=[math]::Round($before/1GB,2);FreeGiBAfter=[math]::Round((Get-PSDrive C).Free/1GB,2);Preserved=@($results | Where-Object {$_.Status -notin @('Planned','Removed')})} | ConvertTo-Json -Depth 4
