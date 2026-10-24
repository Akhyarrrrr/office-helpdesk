$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
. "$PSScriptRoot/local-environment.ps1"
& "$PSScriptRoot/dotnet.ps1" run --project backend --no-launch-profile --urls http://localhost:5080
exit $LASTEXITCODE
