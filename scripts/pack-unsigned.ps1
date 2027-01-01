$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

& "$PSScriptRoot/publish-win.ps1"

$vpk = Get-Command vpk -ErrorAction SilentlyContinue
if (-not $vpk) {
    dotnet tool install -g vpk --version 1.2.161
}

vpk pack -u BrownKapitaal.MsfsLandingCoach -v 1.0.0 -p publish -e MsfsLandingCoach.exe --packTitle "MSFS Landing Coach" --packAuthors "BROWNKAPITAAL.COM developers" -i src/MsfsLandingCoach/app.ico --framework webview2

Write-Host "Unsigned pack is for local testing only. Do not publish it as the public 1.0.0 release."
