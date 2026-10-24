param([switch]$DatabaseOnly)

$ErrorActionPreference = 'Stop'
$taskProjectRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $taskProjectRoot
New-Item -ItemType Directory -Path '.local', '.data/postgres' -Force | Out-Null

if (-not (Test-Path -LiteralPath '.env')) {
    $taskRandom = [Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $taskBytes = New-Object byte[] 32
        $taskRandom.GetBytes($taskBytes)
        $taskDatabasePassword = [Convert]::ToBase64String($taskBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
        $taskRandom.GetBytes($taskBytes)
        $taskDemoPassword = 'Demo9!' + [Convert]::ToBase64String($taskBytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    } finally {
        $taskRandom.Dispose()
    }
    @("POSTGRES_PASSWORD=$taskDatabasePassword", "DEMO_PASSWORD=$taskDemoPassword", 'EXPOSE_DEMO_CREDENTIALS=true') | Set-Content -LiteralPath '.env' -Encoding utf8
    @(
        'Office Helpdesk local demo access',
        'All accounts share synthetic demo data. Never use a real password or personal data.',
        '',
        'Employee A: employee.a@example.test',
        'Employee B: employee.b@example.test',
        'Technician A: technician.a@example.test',
        'Technician B: technician.b@example.test',
        '',
        "Shared local demo password: $taskDemoPassword"
    ) | Set-Content -LiteralPath '.local/demo-access.txt' -Encoding utf8
}

. "$PSScriptRoot/local-environment.ps1"
docker compose up -d --wait --quiet-pull postgres
if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL did not become healthy.' }
if ($DatabaseOnly) { return }

& "$PSScriptRoot/dotnet.ps1" tool restore
if ($LASTEXITCODE -ne 0) { throw 'Local .NET tools could not be restored.' }
& "$PSScriptRoot/dotnet.ps1" ef database update --project backend
if ($LASTEXITCODE -ne 0) { throw 'Database migration failed.' }
& "$PSScriptRoot/dotnet.ps1" run --project backend --no-launch-profile -- --seed-demo
if ($LASTEXITCODE -ne 0) { throw 'Demo seed failed.' }
Write-Output 'Local setup is ready. Demo access is in .local/demo-access.txt.'
