<p align="center">
  <img src="docs/images/app-icon.png" width="112" alt="MSFS Landing Coach icon">
</p>

<h1 align="center">MSFS Landing Coach</h1>

<p align="center">
  An open-source approach and landing coach for Microsoft Flight Simulator 2024.
</p>

<p align="center">
  <a href="https://brownkapitaal.com"><img src="src/MsfsLandingCoach/www/brownkapitaal-logo.png" width="22" alt="Brown Kapitaal"> Written by BROWNKAPITAAL.COM developers.</a>
</p>

<p align="center">
  <img src="docs/screenshots/boot.png" alt="Landing Coach loading screen, with the aircraft on final over a lit runway">
</p>

Search for an airport or pick a random field, place the aircraft on the approach, fly the landing, and get a score plus the measured stats. Height is set above the runway, so a high airport such as FAOR does not need a sea-level altitude typed by hand. An OpenAI key adds instructor notes with more context about the landing.

The desktop app talks to MSFS 2024 over SimConnect. It records the approach, grades the landing when the aircraft stops, and saves the debrief on this PC.

![Approach setup for AGGH runway 06, with the 3 degree path and airport chart](docs/screenshots/approach.png)

## Who it is for

MSFS Landing Coach is for people who fly Microsoft Flight Simulator 2024 and want structured practice on the approach and landing.

It is useful if you want to:

- Start on final, base, or downwind without setting up the whole flight by hand
- See whether the approach was stable, on path, and lined up
- Read the landing score and measured stats after touchdown
- Repeat landings at airports that match a continent, country, size, or time of day
- Review earlier landings later

It is a practice coach for simulation. It is not a certified training device, and it is not affiliated with Microsoft or Asobo Studio.

## Download

Windows 10 or 11, MSFS 2024, and a free flight loaded before placing the aircraft.

When the first public release is published, download signed `Setup.exe` from the [latest GitHub Release](https://github.com/jadonbrownza/msfs-landing-coach/releases/latest). The portable zip is attached beside it for people who will not run the installer.

Setup installs the coach and starts it. The .NET Desktop Runtime is not required for the installed copy. The app checks for updates when it opens. A newer release downloads in the background and is applied the next time the coach starts. It does not close during a flight. Portable copies do not follow the installed updater path.

Practice works with no account. Anyone can view an airport board in the app or on the public web board. Submitting a landing needs Google or Microsoft sign-in and a unique callsign.

`Setup.exe` includes `SimConnect.dll` and `Microsoft.FlightSimulator.SimConnect.dll`. Those files are Microsoft files under the MSFS SDK terms. They are not stored in this repository. See [NOTICE](NOTICE).

Privacy: practice stays on this PC. A leaderboard submit stores the callsign, score, wind, aircraft title, and the full landing recording on the server. The provider email is not stored. You can delete the account in Settings. The privacy notice wording is reviewed before the first public sign-in.

The first GitHub Release is published only when the signed pack, the live leaderboard Worker, and that review are ready.

## Requirements

Installed users:

- Windows 10 or 11
- Microsoft Flight Simulator 2024
- A free flight loaded in the sim before placing the aircraft
- Microsoft Edge WebView2 Runtime (normally already present on current Windows; Setup installs it when it is missing)

Contributors who build from source also need:

- .NET 8 Desktop Runtime to run a built copy of the app
- .NET 8 SDK to build from source
- The Microsoft SimConnect libraries from the MSFS 2024 SDK

The Microsoft SimConnect libraries are not stored in this repository. See [Build](#build).

## How a session works

1. Start MSFS 2024 and load a free flight.
2. Start MSFS Landing Coach. The footer shows when the sim is connected.
3. On **Approach**, search for an airport or use **Random airport**.
4. Confirm the field, check the chosen runway, and set the start position.
5. Click **Start approach**. The aircraft is placed, then paused unless you chose to start flying immediately.
6. Look around, set flaps and trim, then click **Start flying** or press **P**.
7. Fly the approach and land. Grading starts when the aircraft has stopped.
8. Read the debrief on **Landing**, then continue or open **History**.

A landing flown in a free flight is also graded if the approach was not started from the app. The coach watches the flight, matches the runway you landed on, and writes the same kind of debrief.

## Screenshots

These screenshots are from the desktop app. The loading screen is the same boot animation the app shows at startup.

**Aircraft page**, with the loaded Cessna 172 and the speeds used for landing:

![Aircraft page showing the Cessna 172 currently loaded in the simulator](docs/screenshots/aircraft.png)

**Landing debrief**, with the score, touchdown numbers, centreline track, and 3° glidepath:

![Landing debrief with score, touchdown numbers, and approach charts](docs/screenshots/landing.png)

**Stats debrief** after the scored items, with instructor notes when an OpenAI key is saved:

![Landing techniques, written debrief, and instructor notes](docs/screenshots/landing-debrief.png)

**History** of saved landings:

![History list of saved landings](docs/screenshots/history.png)

**Settings** for next-airport filters, flying options, the optional OpenAI debrief, and the in-sim panel:

![Settings page with airport filters, flying options, and panel install](docs/screenshots/settings.png)

The Aircraft page uses the aeroplane art from the app, including high-wing trainers, low-wing tourers, and airliners:

<p align="center">
  <img src="docs/images/cessna.png" width="240" alt="High-wing trainer art used on the Aircraft page">
  <img src="docs/images/low-wing.png" width="240" alt="Low-wing aircraft art used on the Aircraft page">
  <img src="docs/images/airliner.png" width="240" alt="Airliner art used on the Aircraft page">
</p>

## Features

### Approach setup

- Start with no airport selected. Search by city, airport name, ICAO code, IATA code, or country, or click **Random airport**.
- Keep the approach controls hidden until an airport is loaded.
- Confirm the chosen airport on a small world map before loading it.
- Load the airport layout from the simulator and draw the runways on a chart.
- Choose the landing runway from the sim's ATC designation when one exists. Otherwise the coach ranks runways by headwind, then by ILS in poor visibility or low cloud, then by length.
- Show why that runway was chosen.
- Start on straight-in final, short final, long final, left or right downwind, left or right base, left or right traffic, high and close, or offset left or right.
- Set distance in nautical miles and height in feet above the runway.
- Show the sea-level altitude, start speed, heading, and landing fuel that the placement will use.
- Set fuel to a typical arrival load for that aircraft, not full tanks, so weight and handling match a landing.
- Keep height on a 3° path when distance changes, with a path diagram that says whether the start is on, high, or low.
- Apply proper defaults: 6 NM on a 3° path, straight in.
- Apply randomized defaults for distance, height, and, when ATC surprises are on, the start leg.
- Draw the remaining path and the full pattern on the airport chart.
- Optionally load a direct route so the MFD can draw a line to the airport.
- Reset the current approach, or leave it with **Random airport**. If the approach has already started, the app asks before leaving. Resetting or starting an approach releases the parking brake.

### Placement and flying

- Place the aircraft only after a free flight is running in MSFS 2024.
- Start approach brings MSFS to the front and shows the scenery loading card over the game.
- Wait for scenery to load after placement, then pause. The pause is the same as pressing **P**, so the propeller keeps turning. Placement also releases the parking brake.
- Resume with **Start flying** or **P**. Continuation mode uses the same scenery wait and unpause overlay.
- Record the approach from the placed start, or from a free-flight landing that was not started in the app.

### Random airports

- Pick a random worldwide airport that this aircraft can land on.
- Filter the random pool by continent, country, airport size, and day or night.
- Day and night follow the sun at each airport at the current time. Always day and Always night keep every airport available and set the simulator clock to the brightest or darkest time at that airport. Clouds, wind, and visibility stay as they are in the sim.
- Airport size can be international, regional, local, or any combination of those.
- Keep **Random airport** available during a flight, so you can leave a field you do not want.
- **Random airport** loads the next matching field and shows the airport, runway, and weather first, so you can change the start before **Start approach**.

### Scoring

Each landing is scored out of 100 from the recorded samples. Grades are Excellent (90 and above), Good (75 and above), Needs work (50 and above), and Unsafe.

The score looks at:

- The assigned start: position, heading, height, and speed, after the spawn sample has settled
- The assigned path, including downwind, base, offset, or straight-in. Pattern legs are not scored as a straight final
- Stable approach at 1,000 ft and at 500 ft on established final: speed, path, and centreline. Downwind, base, and the turn onto final are not used for those gates. Speed is not scored on the run-in before final. At 1,000 ft the speed may be up to 15 kt above the approach speed. At 500 ft it may be up to 10 kt above. Touchdown speed is scored against the approach speed
- Landing flaps: the setting for the aircraft, wind, and runway length, and whether that setting was selected on final by 500 ft. On a Cessna 172 the normal setting is 30°. In a strong crosswind, gusty wind, or wind of 15 kt or more, 20° is the usual setting, and full flaps stay allowed. 10° on downwind and 20° on base are not early. Full flaps on downwind or base, or farther out than about 5 nm, are early. Landing flaps still missing below 500 ft are late. Spawn flaps at 0% are not a penalty if the landing setting is selected on final. After a start or a redo, the coach ignores the reset while flaps retract from the previous landing
- Height against a 3° glidepath on final. The measured value is the average height error from that path
- Alignment with the centreline on established final, after the aircraft has rolled out of the turn. Downwind offset is not included
- Touchdown speed against the aircraft's approach speed
- Touchdown pitch
- Touchdown bank, including a wing-low correction in a crosswind
- Crosswind correction. The wind itself is not a penalty; the correction is what is judged
- Touchdown rate
- Peak G around touchdown
- Touchdown zone, including a touchdown off the runway
- Bounce and float

A crash caps the score and marks the landing Unsafe. An unstable approach can recommend a go-around. Gusts are recorded; a hard arrival is still scored as a hard arrival.

Aircraft targets come from the loaded title where the coach knows the type, such as a Cessna 172 or a jet airliner. Other aircraft use the sim's stall speed when it is available.

### Landing debrief

After the aircraft stops, the **Landing** page shows:

- Score, grade, and a short summary
- Touchdown numbers: vertical speed, G-load, pitch, bank, heading, crab, sideslip, speeds, centreline offset, touchdown distance, zone, bounces, and wind
- A top-down track in feet from the centreline
- A side profile against the 3° glidepath
- A runway drawing with the touchdown point
- A table of every scored item, with the measured value, the target, and the points lost
- A stats debrief with the score, touchdown numbers, wind, and the items that lost the most points

Without an OpenAI key, the report stays on those measured stats and says that a key would add more context. A score of 90 or above also plays a short score reveal.

### Optional OpenAI debrief

The app works without an API key. If you save an OpenAI key in **Settings**, the coach adds technique notes and instructor notes after the stats. The model is given the measured record and told not to invent figures. You can test the key, list models, and choose the model name. The default model is `gpt-4.1-mini`.

### History

- Save each scored landing on this PC.
- List recent landings with score, airport, runway, aircraft, grade, and time.
- Open a saved landing to see the same debrief again.
- Newly graded landings keep the raw samples so a signed-in pilot can submit them. Older source-build rows without samples stay local-only.

### Boards and optional sign-in

- Open **Boards**, search for an airport, and filter by aircraft family. The row still shows the exact simulator title.
- Signed-out pilots can practise and view boards. Anyone can open the public web board without installing the coach.
- Sign in with Google or Microsoft. There is no typed email-and-password form. After first sign-in, choose a unique callsign of 3 to 24 characters.
- After a scored landing, including a free-flight landing or a crash, a signed-in pilot can **Submit to leaderboard**. Submit is never automatic. There is no minimum score.
- A pilot can submit at most 20 landings per day. The claimed score and wind appear on the board immediately.
- Settings includes Sign out, Delete account, and the short privacy notice.

### Aircraft

The **Aircraft** page shows the aeroplane currently loaded in the simulator:

- Name, and whether it is on the ground or airborne
- Live speed, flaps, gear, and pitch
- Approach speed, landing stall speed, clean stall speed, and typical landing pitch
- Rotation speed, takeoff speed, and the shortest runway the coach will pick

### In-sim panel

An optional MSFS 2024 toolbar panel can be installed from **Settings**. It shows status, airport, runway, height, altitude, speed, and score, and it can apply defaults, start the approach, start flying, or pick the next airport.

The desktop app must stay open for the panel to connect. Restart the sim after installing the panel. MSFS 2024 loads a toolbar panel from a compiled package file. If the toolbar button does not appear, build `panel/msfs-landing-coach-panel` with the MSFS 2024 SDK so the package contains its `.spb` file. The desktop app does not need that package.

### Settings and local data

- Next-airport filters, 3° path matching, and the optional MFD route
- Continuation mode: after the debrief, a score below your minimum passing score returns you to the start of the same approach, and a passing score takes you to the next airport. After scenery loads, the unpause overlay appears the same way as **Start approach**.
- Passing celebration: a passing score plays a runway arrival and confetti. The sound can be turned off in Settings. Click the landing score to replay it, then use the button under the celebration to open the report.
- Optional OpenAI key and model
- In-sim panel install
- Landings stay in `%LOCALAPPDATA%\MsfsLandingCoach\landings.db`
- The OpenAI key and the leaderboard session are stored with Windows protection in the local settings file and are never written to the landing database
- Installed updates replace the program files. Landing history stays in `%LOCALAPPDATA%\MsfsLandingCoach`

## Build

The Microsoft SimConnect libraries are not stored in this repository. `lib/*.dll` is ignored by git. Copy the files from your own MSFS 2024 SDK install; do not commit them.

1. Install the .NET 8 SDK.
2. Install the MSFS 2024 SDK, which sets `MSFS2024_SDK`, or copy these two files into `lib/`:
   - `Microsoft.FlightSimulator.SimConnect.dll`
   - `SimConnect.dll`
3. Build and test:

```powershell
dotnet test
dotnet build src/MsfsLandingCoach/MsfsLandingCoach.csproj -c Release
```

The app is `src/MsfsLandingCoach/bin/Release/net8.0-windows/MsfsLandingCoach.exe`. `SimConnect.dll` is copied next to it when it is present in `lib/`.

A self-contained Windows publish, used for the installer, is:

```powershell
dotnet publish src/MsfsLandingCoach/MsfsLandingCoach.csproj -c Release -r win-x64 --self-contained true -p:Version=1.0.0 -o publish
```

`scripts/pack-unsigned.ps1` builds an unsigned Velopack pack for local testing. The public 1.0.0 pack is signed with Azure Artifact Signing on Jadon's Windows PC. Do not commit SimConnect DLLs, secrets, or local landing records.

To start a debug build:

```powershell
dotnet run --project src/MsfsLandingCoach/MsfsLandingCoach.csproj
```

## Use

1. Start MSFS 2024 and load a free flight.
2. Start `MsfsLandingCoach.exe`.
3. Open **Approach**. Search by city, airport name, or code, or click **Random airport**. Review the airport, runway, and weather, then change the start if you want.
4. Confirm the airport on the map, then click **Use this airport**.
5. Check the runway, start leg, distance, and height above the runway. The 3° path guide shows whether that height matches the distance.
6. Click **Start approach**. When the sim is paused at the start, set the aircraft up, then click **Start flying** or press **P**.
7. Fly the approach and land. Stay stopped until grading finishes.
8. Read the debrief. Use **Random airport** for another field, or open **History** later.

You can also fly a normal free-flight approach with the coach open. A landing is graded when the aircraft stops, even if you never clicked **Start approach**.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Keep the first product focused on approach and landing practice: setup, runway choice, scoring, debrief, and the next-airport loop.

Do not commit SimConnect binaries, API keys, or personal landing databases.

## License

MIT. See [LICENSE](LICENSE).

This software is written by [BROWNKAPITAAL.COM](https://brownkapitaal.com) developers.

This project is not affiliated with Microsoft or Asobo Studio. It is for flight simulation only.
