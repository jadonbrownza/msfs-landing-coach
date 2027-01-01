param(
    [Parameter(Mandatory = $true)]
    [string]$PublishDir
)

$required = @(
    "MsfsLandingCoach.exe",
    "SimConnect.dll",
    "Microsoft.FlightSimulator.SimConnect.dll",
    "data/airports.csv",
    "www/index.html",
    "panel/msfs-landing-coach-panel/manifest.json",
    "app.ico"
)

$missing = @()
foreach ($relative in $required) {
    $path = Join-Path $PublishDir $relative
    if (-not (Test-Path $path)) { $missing += $relative }
}

if ($missing.Count -gt 0) {
    Write-Error ("Publish is missing: " + ($missing -join ", "))
    exit 1
}

Write-Host "Publish folder contains the required app, SimConnect, panel, www, and airport files."
