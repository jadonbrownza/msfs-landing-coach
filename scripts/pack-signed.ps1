$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not $env:AZURE_ARTIFACT_SIGNING_ENDPOINT -or -not $env:AZURE_ARTIFACT_SIGNING_ACCOUNT -or -not $env:AZURE_ARTIFACT_SIGNING_PROFILE) {
    Write-Error "Set AZURE_ARTIFACT_SIGNING_ENDPOINT, AZURE_ARTIFACT_SIGNING_ACCOUNT, and AZURE_ARTIFACT_SIGNING_PROFILE before signing the public 1.0.0 pack."
    exit 1
}

& "$PSScriptRoot/publish-win.ps1"

$vpk = Get-Command vpk -ErrorAction SilentlyContinue
if (-not $vpk) {
    dotnet tool install -g vpk --version 1.2.161
}

# Velopack signs Setup.exe, Update.exe, and app binaries during pack.
vpk pack -u BrownKapitaal.MsfsLandingCoach -v 1.0.0 -p publish -e MsfsLandingCoach.exe --packTitle "MSFS Landing Coach" --packAuthors "BROWNKAPITAAL.COM developers" -i src/MsfsLandingCoach/app.ico --framework webview2 --signParams "/fd SHA256 /td SHA256"

Write-Host "Signed pack created. Do not upload a GitHub Release until Jadon asks to publish."
