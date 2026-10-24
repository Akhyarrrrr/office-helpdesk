$ErrorActionPreference = 'Stop'
$taskProjectRoot = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $taskProjectRoot

Push-Location -LiteralPath 'frontend'
try {
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'Angular build failed.' }
} finally {
    Pop-Location
}
& "$PSScriptRoot/dotnet.ps1" publish backend --configuration Release --output .local/publish
if ($LASTEXITCODE -ne 0) { throw 'Backend publish failed.' }
New-Item -ItemType Directory -Path '.local/publish/wwwroot' -Force | Out-Null
Copy-Item -Path 'frontend/dist/office-helpdesk-web/browser/*' -Destination '.local/publish/wwwroot' -Recurse -Force
Write-Output 'Published backend and Angular are in .local/publish. No deployment was performed.'
