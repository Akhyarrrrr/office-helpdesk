$ErrorActionPreference = 'Stop'
$taskProjectRoot = Split-Path -Parent $PSScriptRoot
. "$PSScriptRoot/local-environment.ps1"
Set-Location -LiteralPath (Join-Path $taskProjectRoot '.local/publish')
& "$PSScriptRoot/dotnet.ps1" OfficeHelpdesk.Api.dll --urls http://localhost:5081
exit $LASTEXITCODE
