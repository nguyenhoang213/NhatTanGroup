param(
    [ValidateSet('Probe','Capture','Status','Cancel')][string]$Action = 'Probe',
    [ValidateRange(1,10)][int]$FingerNo = 1,
    [ValidateRange(3,30)][int]$TimeoutSeconds = 20,
    [switch]$Wait
)
$ErrorActionPreference = 'Stop'

function Invoke-LocalCommand([string]$command, [string]$operationId) {
    $pipe = New-Object System.IO.Pipes.NamedPipeClientStream('.', 'QuanLyNhanSu.ISUP.MCCTEST.BiometricTest', [System.IO.Pipes.PipeDirection]::InOut, [System.IO.Pipes.PipeOptions]::Asynchronous)
    try {
        $pipe.Connect(3000)
        $payload = @{CommandName=$command;DeviceId='MCCTEST';FingerNo=$FingerNo;TimeoutSeconds=$TimeoutSeconds;OperationId=$operationId} | ConvertTo-Json -Compress
        $bytes = [Text.Encoding]::UTF8.GetBytes($payload+"`n")
        $pipe.Write($bytes,0,$bytes.Length)
        $pipe.Flush()
        $reader = New-Object IO.StreamReader($pipe)
        $readTask = $reader.ReadLineAsync()
        if (-not $readTask.Wait(5000)) { throw 'Local diagnostic pipe timed out.' }
        return ($readTask.Result | ConvertFrom-Json)
    } finally { $pipe.Dispose() }
}

$current = $null
$ownsOperation = $false
try {
    if ($Action -eq 'Cancel') {
        $current = Invoke-LocalCommand 'status' $null
        $current = Invoke-LocalCommand 'cancel' $current.OperationId
    } else {
        $current = Invoke-LocalCommand $Action.ToLowerInvariant() $null
        $ownsOperation = $Action -in @('Probe','Capture') -and $current.Busy -and $current.State -ne 'Busy'
        if ($Wait -and $ownsOperation) {
            $operationId = $current.OperationId
            $previousState = ''
            while ($current.Busy) {
                if ($current.State -ne $previousState) { Write-Host ('MCCTEST: '+$current.State); $previousState=$current.State }
                Start-Sleep -Milliseconds 500
                $current = Invoke-LocalCommand 'status' $null
                if ($current.OperationId -ne $operationId) { throw 'Operation changed while waiting.' }
            }
        }
    }
    # The Worker returns metadata only: state, quality and decoded template size, never template/image data.
    $current | ConvertTo-Json -Depth 8
} finally {
    if ($Wait -and $ownsOperation -and $null -ne $current -and $current.Busy) {
        # Ctrl+C cancels the local operation; the native call may still run until its bounded timeout.
        try { Invoke-LocalCommand 'cancel' $current.OperationId | Out-Null } catch { }
    }
}
