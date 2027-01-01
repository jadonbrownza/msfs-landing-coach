$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

dotnet test
dotnet publish src/MsfsLandingCoach/MsfsLandingCoach.csproj -c Release -r win-x64 --self-contained true -p:Version=1.0.0 -o publish
& "$PSScriptRoot/check-publish.ps1" -PublishDir (Join-Path $root "publish")
