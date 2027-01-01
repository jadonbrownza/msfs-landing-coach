# Contributing

MSFS Landing Coach is an open-source approach and landing coach for Microsoft Flight Simulator 2024. This software is written by [BROWNKAPITAAL.COM](https://brownkapitaal.com) developers.

## Build

1. Install the .NET 8 SDK.
2. Install the MSFS 2024 SDK, or copy these two files into `lib/`:
   - `Microsoft.FlightSimulator.SimConnect.dll`
   - `SimConnect.dll`
3. Run `dotnet test` and `dotnet build src/MsfsLandingCoach/MsfsLandingCoach.csproj -c Release`.

Do not commit SimConnect binaries, API keys, Worker secrets, or personal landing databases. The leaderboard Worker lives in `server/`.

## Scope

Keep the first product focused on approach and landing practice: setup, runway choice, scoring, debrief, and the next-airport loop. Whole-flight checkride tasks are out of scope unless a later change expands that.

## Scoring changes

Scoring lives in `src/MsfsLandingCoach.Core`. A scoring change needs a unit test that shows the measured value, the target, and the points. Crosswind itself must not lower a score. The correction for that wind is what gets judged.
