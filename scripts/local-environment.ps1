$ErrorActionPreference = 'Stop'
$taskProjectRoot = Split-Path -Parent $PSScriptRoot
$taskEnvironmentPath = Join-Path $taskProjectRoot '.env'
if (-not (Test-Path -LiteralPath $taskEnvironmentPath)) {
    throw 'Local configuration is missing. Run ./scripts/setup.ps1 first.'
}

$taskValues = @{}
foreach ($taskLine in Get-Content -LiteralPath $taskEnvironmentPath) {
    if ($taskLine -match '^([A-Z_]+)=(.*)$') {
        $taskValues[$Matches[1]] = $Matches[2]
    }
}
if (-not $taskValues.POSTGRES_PASSWORD -or -not $taskValues.DEMO_PASSWORD) {
    throw 'POSTGRES_PASSWORD and DEMO_PASSWORD must be configured in .env.'
}

$env:ConnectionStrings__Helpdesk = "Host=127.0.0.1;Port=55432;Database=office_helpdesk;Username=office_helpdesk;Password=$($taskValues.POSTGRES_PASSWORD)"
$env:DemoAccounts__Password = $taskValues.DEMO_PASSWORD
$env:DemoAccounts__ExposeCredentials = if ($taskValues.ContainsKey('EXPOSE_DEMO_CREDENTIALS')) { $taskValues.EXPOSE_DEMO_CREDENTIALS } else { 'true' }
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
