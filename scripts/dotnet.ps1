$ErrorActionPreference = 'Stop'
$taskDotnet = 'D:\Tools\dotnet\dotnet.exe'
if (Test-Path -LiteralPath $taskDotnet) {
    $env:DOTNET_ROOT = Split-Path -Parent $taskDotnet
    $env:PATH = "$env:DOTNET_ROOT;$env:PATH"
} else {
    $taskDotnet = (Get-Command dotnet -ErrorAction Stop).Source
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
& $taskDotnet @args
exit $LASTEXITCODE
