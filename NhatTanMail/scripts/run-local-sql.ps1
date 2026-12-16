param([switch]$ShowLocalLogin)

$ErrorActionPreference = 'Stop'
$project = Join-Path (Split-Path -Parent $PSScriptRoot) 'src/NhatTanMail.Web/NhatTanMail.csproj'
$statePath = Join-Path $env:LOCALAPPDATA 'NhatTanMail/LocalSql'
$credentialPath = Join-Path $statePath 'admin.clixml'
$keyPath = Join-Path $statePath 'keys-dpapi'
$email = 'admin-local@nhattanmail.test'

if ($ShowLocalLogin) {
    if (-not (Test-Path -LiteralPath $credentialPath)) {
        throw 'Start the local SQL preview once to create the local login.'
    }
    $credential = Import-Clixml -LiteralPath $credentialPath
    $credential.GetNetworkCredential() | Select-Object UserName,Password
    exit 0
}

New-Item -ItemType Directory -Path $statePath,$keyPath -Force | Out-Null
if (-not (Test-Path -LiteralPath $credentialPath)) {
    $bytes = New-Object byte[] 24
    $random = [Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $random.GetBytes($bytes)
        $password = ConvertTo-SecureString ('Local!7' + [Convert]::ToBase64String($bytes)) -AsPlainText -Force
        [PSCredential]::new($email, $password) | Export-Clixml -LiteralPath $credentialPath
    }
    finally {
        $random.Dispose()
        [Array]::Clear($bytes, 0, $bytes.Length)
    }
}

$credential = Import-Clixml -LiteralPath $credentialPath
$configuration = @{
    ASPNETCORE_ENVIRONMENT = 'Production'
    Mail__Mode = 'Production'
    Mail__ImapHost = ''
    Mail__SmtpHost = ''
    Mail__ApiBase = ''
    Mail__ApiKey = ''
    ConnectionStrings__NhatTanMail = 'Server=localhost;Database=NhatTanMail_DB;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5'
    Security__KeyDirectory = $keyPath
    Security__ProtectKeysForWindowsUser = 'true'
    Logging__LogLevel__Microsoft__EntityFrameworkCore = 'Warning'
    Database__ApplyMigrations = 'false'
    Bootstrap__Email = $email
    Bootstrap__Password = $credential.GetNetworkCredential().Password
}

$previous = @{}
foreach ($name in $configuration.Keys) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    [Environment]::SetEnvironmentVariable($name, $configuration[$name], 'Process')
}
try {
    dotnet run --project $project --configuration Release --no-build --no-launch-profile --urls 'https://localhost:5243'
    exit $LASTEXITCODE
}
finally {
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process')
    }
}
