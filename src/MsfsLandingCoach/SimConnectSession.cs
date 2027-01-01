using System.Runtime.InteropServices;
using Microsoft.FlightSimulator.SimConnect;
using MsfsLandingCoach.Core;

namespace MsfsLandingCoach;

public sealed class SimConnectSession : IDisposable
{
    private const int WmUserSimconnect = 0x0402;
    private SimConnect? _sim;
    private readonly Dictionary<uint, TaskCompletionSource<AirportLayout>> _facilityWaiters = new();
    private AirportLayout? _building;
    private uint _facilityRequest = 100;
    private readonly Dictionary<uint, string> _sendNames = new();

    public bool Connected => _sim != null;
    public bool Paused { get; private set; }
    public bool Crashed { get; private set; }
    public bool SimRunning { get; private set; }
    public uint PauseFlags { get; private set; }
    public bool CanAcceptFlight => FlightReady.CanPlace(Connected, SimRunning, Latest?.CameraState ?? 0, PauseFlags, Latest?.Title);

    public void ClearCrash() => Crashed = false;
    public FlightSnapshot? Latest { get; private set; }
    public event Action<FlightSnapshot>? SnapshotReceived;
    public event Action<string>? StatusChanged;
    public event Action? Disconnected;
    public event Action<bool>? PauseChanged;
    public event Action? FlightStateChanged;
    private FuelCapacity? _fuel;
    private double _fuelFraction = 0.55;
    private readonly List<ulong> _parkingBrakeEvents = new();
    private string _inputAircraft = "";
    private bool _inputEventsReady;
    private bool _inputEventsPending;

    public void Connect(IntPtr windowHandle)
    {
        if (_sim != null) return;
        _sim = new SimConnect("MSFS Landing Coach", windowHandle, WmUserSimconnect, null, 0);
        _sim.OnRecvOpen += (_, _) => StatusChanged?.Invoke("Connected to MSFS 2024");
        _sim.OnRecvQuit += (_, _) =>
        {
            Close();
            Disconnected?.Invoke();
        };
        _sim.OnRecvException += (_, data) =>
        {
            _sendNames.TryGetValue(data.dwSendID, out var name);
            StatusChanged?.Invoke($"SimConnect error {data.dwException} on {name ?? "request"} (send {data.dwSendID})");
        };
        _sim.OnRecvSimobjectData += OnFlightData;
        _sim.OnRecvFacilityData += OnFacilityData;
        _sim.OnRecvFacilityDataEnd += OnFacilityDataEnd;
        _sim.OnRecvEvent += OnPauseEvent;
        _sim.OnRecvEnumerateInputEvents += OnInputEvents;

        DefineFlightData();
        DefineFacilityData();
        DefineInitPosition();
        DefineFuelData();
        _sim.MapClientEventToSimEvent(Events.PauseOn, "PAUSE_ON");
        _sendNames[_sim.GetLastSentPacketID()] = "PAUSE_ON";
        _sim.MapClientEventToSimEvent(Events.PauseOff, "PAUSE_OFF");
        _sendNames[_sim.GetLastSentPacketID()] = "PAUSE_OFF";
        _sim.MapClientEventToSimEvent(Events.PauseSet, "PAUSE_SET");
        _sendNames[_sim.GetLastSentPacketID()] = "PAUSE_SET";
        _sim.MapClientEventToSimEvent(Events.PauseToggle, "PAUSE_TOGGLE");
        _sendNames[_sim.GetLastSentPacketID()] = "PAUSE_TOGGLE";
        _sim.MapClientEventToSimEvent(Events.FlightPlanActivate, "FLIGHT_PLAN_ACTIVATE");
        _sendNames[_sim.GetLastSentPacketID()] = "FLIGHT_PLAN_ACTIVATE";
        _sim.MapClientEventToSimEvent(Events.FlapsUp, "FLAPS_UP");
        _sendNames[_sim.GetLastSentPacketID()] = "FLAPS_UP";
        _sim.MapClientEventToSimEvent(Events.FlapsSet, "FLAPS_SET");
        _sendNames[_sim.GetLastSentPacketID()] = "FLAPS_SET";
        _sim.MapClientEventToSimEvent(Events.ParkingBrakeSet, "PARKING_BRAKE_SET");
        _sendNames[_sim.GetLastSentPacketID()] = "PARKING_BRAKE_SET";
        MapEvent(Events.ZuluYearSet, "ZULU_YEAR_SET");
        MapEvent(Events.ZuluDaySet, "ZULU_DAY_SET");
        MapEvent(Events.ZuluHoursSet, "ZULU_HOURS_SET");
        MapEvent(Events.ZuluMinutesSet, "ZULU_MINUTES_SET");
        MapEvent(Events.ClockSecondsZero, "CLOCK_SECONDS_ZERO");
        RefreshInputEvents();
        _sim.SubscribeToSystemEvent(Events.PauseEx1, "Pause_EX1");
        _sim.SubscribeToSystemEvent(Events.Crashed, "Crashed");
        _sim.SubscribeToSystemEvent(Events.Sim, "Sim");
        _sim.RequestDataOnSimObject(Requests.Flight, Definitions.Flight, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD.SIM_FRAME, SIMCONNECT_DATA_REQUEST_FLAG.DEFAULT, 0, 4, 0);
        _sim.RequestDataOnSimObject(Requests.Fuel, Definitions.FuelRead, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_PERIOD.SECOND, SIMCONNECT_DATA_REQUEST_FLAG.DEFAULT, 0, 0, 0);
        StatusChanged?.Invoke("Connected to MSFS 2024");
    }

    public void ReceiveMessage()
    {
        try
        {
            _sim?.ReceiveMessage();
        }
        catch (COMException)
        {
            Close();
            Disconnected?.Invoke();
        }
    }

    public Task<AirportLayout> RequestAirportAsync(string ident)
    {
        if (_sim == null) throw new InvalidOperationException("Not connected to the simulator.");
        var request = ++_facilityRequest;
        var waiter = new TaskCompletionSource<AirportLayout>(TaskCreationOptions.RunContinuationsAsynchronously);
        _facilityWaiters[request] = waiter;
        _building = new AirportLayout { Ident = ident.Trim().ToUpperInvariant() };
        _sim.RequestFacilityData(Definitions.Airport, (Requests)request, _building.Ident, "");
        return waiter.Task.WaitAsync(TimeSpan.FromSeconds(8));
    }

    public void Pause()
    {
        if (_sim == null) return;
        ReceiveMessage();
        HoldActivePause();
        if (!SceneryLoad.ReadyToUnpause(PauseFlags))
            HoldActivePause();
    }

    private void HoldActivePause()
    {
        if (_sim == null) return;
        if (SceneryLoad.MenuPaused(PauseFlags))
            ClearBlockingPause();
        ReceiveMessage();
        if (!SceneryLoad.ActivePaused(PauseFlags))
            _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.PauseOn, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        ReceiveMessage();
    }

    public void Resume()
    {
        if (_sim == null) return;
        ReceiveMessage();
        if (Paused)
            _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.PauseToggle, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        ReceiveMessage();
        if (!Paused) return;
        ClearBlockingPause();
        ReceiveMessage();
        if (Paused)
            _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.PauseOff, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        ReceiveMessage();
    }

    private void ClearBlockingPause()
    {
        if (_sim == null) return;
        if ((PauseFlags & (SceneryLoad.SimPauseFlag | SceneryLoad.FullPauseFlag)) == 0) return;
        _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.PauseSet, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.PauseOff, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        ReceiveMessage();
    }

    public bool ScenerySettled(ApproachSetup setup)
    {
        var snapshot = Latest;
        if (snapshot == null) return false;
        if (!SceneryLoad.Arrived(snapshot.Latitude, snapshot.Longitude, setup.Latitude, setup.Longitude)) return false;
        return !SceneryLoad.StillLoading(SimRunning, snapshot.CameraState, PauseFlags);
    }

    public void PlaceAircraft(ApproachSetup setup, bool startImmediately)
    {
        if (_sim == null) throw new InvalidOperationException("Not connected to the simulator.");
        Pause();
        var position = new SIMCONNECT_DATA_INITPOSITION
        {
            Latitude = setup.Latitude,
            Longitude = setup.Longitude,
            Altitude = setup.SeaLevelAltitudeFt,
            Pitch = 0,
            Bank = 0,
            Heading = setup.HeadingTrueDeg,
            OnGround = 0,
            Airspeed = (uint)Math.Max(1, Math.Round(setup.AirspeedKt))
        };
        _sim.SetDataOnSimObject(Definitions.Init, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_DATA_SET_FLAG.DEFAULT, position);
        RetractFlaps();
        ReleaseParkingBrake();
        ApplyFuel();
        if (startImmediately) Resume();
        else Pause();
    }

    public async Task<(bool Ready, bool KeepFlying)> WaitForSceneryAsync(ApproachSetup setup, Func<bool>? released = null)
    {
        var started = DateTime.UtcNow;
        var stableSince = started;
        double? lastGround = null;
        var sawLoad = false;
        var sawPause = PauseFlags != 0;
        while (DateTime.UtcNow - started < SceneryLoad.WaitTimeout)
        {
            if (released?.Invoke() == true) return (true, true);
            ReceiveMessage();
            if (PauseFlags != 0) sawPause = true;
            var snapshot = Latest;
            var arrived = snapshot != null && SceneryLoad.Arrived(snapshot.Latitude, snapshot.Longitude, setup.Latitude, setup.Longitude);
            var camera = snapshot?.CameraState ?? 0;
            var loading = SceneryLoad.StillLoading(SimRunning, camera, PauseFlags);
            if (loading) sawLoad = true;
            if (snapshot != null && !SceneryLoad.GroundStable(lastGround, snapshot.GroundAltitudeFt))
                stableSince = DateTime.UtcNow;
            if (snapshot != null) lastGround = snapshot.GroundAltitudeFt;
            var stable = DateTime.UtcNow - stableSince >= SceneryLoad.GroundStableFor;
            var waited = DateTime.UtcNow - started;
            if (sawPause && PauseFlags == 0 && arrived && SceneryLoad.CameraInFlight(camera))
                return (true, true);
            if (SceneryLoad.Ready(arrived, SimRunning, camera, PauseFlags, stable, waited, sawLoad))
                return (true, false);
            await Task.Delay(100);
        }
        return (ScenerySettled(setup), released?.Invoke() == true);
    }

    public void FinishPlacement(bool startImmediately, bool keepFlying = false)
    {
        RetractFlaps();
        ReleaseParkingBrake();
        ApplyFuel();
        if (startImmediately || keepFlying) Resume();
        else Pause();
    }

    public void SetUtc(DateTime utc)
    {
        if (_sim == null) return;
        utc = utc.Kind == DateTimeKind.Utc ? utc : utc.ToUniversalTime();
        SendEvent(Events.ZuluYearSet, (uint)utc.Year);
        SendEvent(Events.ZuluDaySet, (uint)utc.DayOfYear);
        SendEvent(Events.ZuluHoursSet, (uint)utc.Hour);
        SendEvent(Events.ZuluMinutesSet, (uint)utc.Minute);
        SendEvent(Events.ClockSecondsZero, 0);
    }

    public void SetFuelFraction(double fraction)
    {
        _fuelFraction = FuelLoad.Clamp(fraction);
    }

    private void MapEvent(Events id, string name)
    {
        if (_sim == null) return;
        _sim.MapClientEventToSimEvent(id, name);
        _sendNames[_sim.GetLastSentPacketID()] = name;
    }

    private void SendEvent(Events id, uint data)
    {
        if (_sim == null) return;
        _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, id, data, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        _sendNames[_sim.GetLastSentPacketID()] = id.ToString();
    }

    private void RetractFlaps()
    {
        if (_sim == null) return;
        _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.FlapsUp, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.FlapsSet, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
    }

    private void ReleaseParkingBrake()
    {
        if (_sim == null) return;
        RefreshInputEvents();
        _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.ParkingBrakeSet, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
        _sendNames[_sim.GetLastSentPacketID()] = "PARKING_BRAKE_SET";
        foreach (var hash in _parkingBrakeEvents)
        {
            _sim.SetInputEvent(hash, 0.0);
            _sendNames[_sim.GetLastSentPacketID()] = "PARKING_BRAKE_INPUT";
        }
    }

    private void RefreshInputEvents()
    {
        if (_sim == null) return;
        var title = Latest?.Title ?? "";
        if (_inputEventsPending) return;
        if (_inputEventsReady && string.Equals(title, _inputAircraft, StringComparison.Ordinal)) return;
        _inputAircraft = title;
        _parkingBrakeEvents.Clear();
        _inputEventsReady = false;
        _inputEventsPending = true;
        _sim.EnumerateInputEvents(Requests.InputEvents);
        _sendNames[_sim.GetLastSentPacketID()] = "EnumerateInputEvents";
    }

    private void OnInputEvents(SimConnect sender, SIMCONNECT_RECV_ENUMERATE_INPUT_EVENTS data)
    {
        if (data.dwRequestID != (uint)Requests.InputEvents) return;
        if (data.rgData != null)
        {
            foreach (var item in data.rgData)
            {
                if (item is not SIMCONNECT_INPUT_EVENT_DESCRIPTOR descriptor) continue;
                if (descriptor.eType != SIMCONNECT_INPUT_EVENT_TYPE.DOUBLE) continue;
                if (!IsParkingBrakeSet(descriptor.Name)) continue;
                if (!_parkingBrakeEvents.Contains(descriptor.Hash)) _parkingBrakeEvents.Add(descriptor.Hash);
            }
        }
        if (data.dwOutOf == 0 || data.dwEntryNumber + data.dwArraySize >= data.dwOutOf)
        {
            _inputEventsPending = false;
            _inputEventsReady = true;
        }
    }

    private static bool IsParkingBrakeSet(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var text = name.Trim();
        if (text.Equals("PARKING_BRAKE_SET", StringComparison.OrdinalIgnoreCase)) return true;
        return text.Contains("PARKINGBRAKE", StringComparison.OrdinalIgnoreCase)
            && text.EndsWith("_Set", StringComparison.OrdinalIgnoreCase);
    }

    public void LoadDirectRoute(string planPath)
    {
        if (_sim == null) throw new InvalidOperationException("Not connected to the simulator.");
        _sim.FlightPlanLoad(planPath);
        _sendNames[_sim.GetLastSentPacketID()] = "FlightPlanLoad";
        _sim.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, Events.FlightPlanActivate, 0, Groups.Main, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);
    }

    public void Close()
    {
        _sim?.Dispose();
        _sim = null;
        Latest = null;
        Paused = false;
        Crashed = false;
        SimRunning = false;
        PauseFlags = 0;
        _fuel = null;
        _parkingBrakeEvents.Clear();
        _inputAircraft = "";
        _inputEventsReady = false;
        _inputEventsPending = false;
    }

    public void Dispose() => Close();

    private void DefineFlightData()
    {
        if (_sim == null) return;
        void Add(string name, string? unit, SIMCONNECT_DATATYPE type = SIMCONNECT_DATATYPE.FLOAT64)
        {
            _sim.AddToDataDefinition(Definitions.Flight, name, unit, type, 0, SimConnect.SIMCONNECT_UNUSED);
            _sendNames[_sim.GetLastSentPacketID()] = name;
        }

        Add("TITLE", null, SIMCONNECT_DATATYPE.STRING256);
        Add("PLANE LATITUDE", "degrees");
        Add("PLANE LONGITUDE", "degrees");
        Add("PLANE ALTITUDE", "feet");
        Add("PLANE ALT ABOVE GROUND", "feet");
        Add("AIRSPEED INDICATED", "knots");
        Add("GROUND VELOCITY", "knots");
        Add("VERTICAL SPEED", "feet per minute");
        Add("PLANE PITCH DEGREES", "degrees");
        Add("PLANE BANK DEGREES", "degrees");
        Add("PLANE HEADING DEGREES TRUE", "degrees");
        Add("INCIDENCE BETA", "degrees");
        Add("G FORCE", "GForce");
        Add("TRAILING EDGE FLAPS LEFT PERCENT", "percent");
        Add("GEAR TOTAL PCT EXTENDED", "percent");
        Add("SIM ON GROUND", "bool", SIMCONNECT_DATATYPE.INT32);
        Add("AMBIENT WIND DIRECTION", "degrees");
        Add("AMBIENT WIND VELOCITY", "knots");
        Add("AMBIENT PRECIP STATE", "mask", SIMCONNECT_DATATYPE.INT32);
        Add("AMBIENT VISIBILITY", "meters");
        Add("AMBIENT TEMPERATURE", "celsius");
        Add("SEA LEVEL PRESSURE", "millibars");
        Add("ATC DESIGNATED RUNWAY LANDING", null, SIMCONNECT_DATATYPE.STRING32);
        Add("ATC SUGGESTED MIN RWY LANDING", "feet");
        Add("DESIGN SPEED VS0", "knots");
        Add("DESIGN SPEED VS1", "knots");
        Add("DESIGN SPEED MIN ROTATION", "knots");
        Add("DESIGN TAKEOFF SPEED", "knots");
        Add("CRASH FLAG", "enum", SIMCONNECT_DATATYPE.INT32);
        Add("CRASH SEQUENCE", "enum", SIMCONNECT_DATATYPE.INT32);
        Add("IS SLEW ACTIVE", "bool", SIMCONNECT_DATATYPE.INT32);
        Add("CAMERA STATE", "enum", SIMCONNECT_DATATYPE.INT32);
        Add("GROUND ALTITUDE", "feet");
        _sim.RegisterDataDefineStruct<FlightData>(Definitions.Flight);
    }

    private void DefineFacilityData()
    {
        if (_sim == null) return;
        foreach (var field in new[]
        {
            "OPEN AIRPORT", "NAME64", "LATITUDE", "LONGITUDE", "ALTITUDE", "MAGVAR",
            "OPEN RUNWAY", "LATITUDE", "LONGITUDE", "ALTITUDE", "HEADING", "LENGTH", "WIDTH", "SLOPE",
            "PRIMARY_NUMBER", "PRIMARY_DESIGNATOR", "SECONDARY_NUMBER", "SECONDARY_DESIGNATOR",
            "PRIMARY_CLOSED", "SECONDARY_CLOSED", "PRIMARY_LANDING", "SECONDARY_LANDING",
            "PRIMARY_ILS_ICAO", "SECONDARY_ILS_ICAO",
            "CLOSE RUNWAY", "CLOSE AIRPORT"
        })
        {
            _sim.AddToFacilityDefinition(Definitions.Airport, field);
            _sendNames[_sim.GetLastSentPacketID()] = field;
        }
        _sim.RegisterFacilityDataDefineStruct<FacilityAirport>(SIMCONNECT_FACILITY_DATA_TYPE.AIRPORT);
        _sim.RegisterFacilityDataDefineStruct<FacilityRunway>(SIMCONNECT_FACILITY_DATA_TYPE.RUNWAY);
    }

    private void DefineInitPosition()
    {
        if (_sim == null) return;
        _sim.AddToDataDefinition(Definitions.Init, "Initial Position", null, SIMCONNECT_DATATYPE.INITPOSITION, 0, SimConnect.SIMCONNECT_UNUSED);
        _sim.RegisterDataDefineStruct<SIMCONNECT_DATA_INITPOSITION>(Definitions.Init);
    }

    private void OnPauseEvent(SimConnect sender, SIMCONNECT_RECV_EVENT data)
    {
        if (data.uEventID == (uint)Events.Crashed)
        {
            Crashed = true;
            return;
        }
        if (data.uEventID == (uint)Events.Sim)
        {
            var running = data.dwData != 0;
            if (SimRunning == running) return;
            SimRunning = running;
            FlightStateChanged?.Invoke();
            return;
        }
        if (data.uEventID != (uint)Events.PauseEx1) return;
        PauseFlags = data.dwData;
        var paused = data.dwData != 0;
        if (Paused == paused) return;
        Paused = paused;
        PauseChanged?.Invoke(paused);
    }

    private void DefineFuelData()
    {
        if (_sim == null) return;
        void Add(Definitions definition, string name)
        {
            _sim.AddToDataDefinition(definition, name, "gallons", SIMCONNECT_DATATYPE.FLOAT64, 0, SimConnect.SIMCONNECT_UNUSED);
            _sendNames[_sim.GetLastSentPacketID()] = name;
        }

        foreach (var tank in FuelTanks.Legacy)
        {
            Add(Definitions.FuelRead, tank + " CAPACITY");
            Add(Definitions.FuelWrite, tank + " QUANTITY");
        }
        for (var i = 1; i <= FuelTanks.ModularCount; i++)
        {
            Add(Definitions.FuelRead, "FUELSYSTEM TANK CAPACITY:" + i);
            Add(Definitions.FuelWrite, "FUELSYSTEM TANK QUANTITY:" + i);
        }
        _sim.RegisterDataDefineStruct<FuelCapacity>(Definitions.FuelRead);
        _sim.RegisterDataDefineStruct<FuelCapacity>(Definitions.FuelWrite);
    }

    private void ApplyFuel()
    {
        if (_sim == null || _fuel == null) return;
        _sim.SetDataOnSimObject(Definitions.FuelWrite, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_DATA_SET_FLAG.DEFAULT, ScaleFuel(_fuel.Value, _fuelFraction));
    }

    private static FuelCapacity ScaleFuel(FuelCapacity capacity, double fraction)
    {
        double Tank(double gallons) => FuelLoad.TankQuantity(gallons, fraction);
        return new FuelCapacity
        {
            LeftMain = Tank(capacity.LeftMain),
            RightMain = Tank(capacity.RightMain),
            LeftAux = Tank(capacity.LeftAux),
            RightAux = Tank(capacity.RightAux),
            Center = Tank(capacity.Center),
            Center2 = Tank(capacity.Center2),
            Center3 = Tank(capacity.Center3),
            LeftTip = Tank(capacity.LeftTip),
            RightTip = Tank(capacity.RightTip),
            External1 = Tank(capacity.External1),
            External2 = Tank(capacity.External2),
            Modular1 = Tank(capacity.Modular1),
            Modular2 = Tank(capacity.Modular2),
            Modular3 = Tank(capacity.Modular3),
            Modular4 = Tank(capacity.Modular4),
            Modular5 = Tank(capacity.Modular5),
            Modular6 = Tank(capacity.Modular6),
            Modular7 = Tank(capacity.Modular7),
            Modular8 = Tank(capacity.Modular8),
            Modular9 = Tank(capacity.Modular9),
            Modular10 = Tank(capacity.Modular10),
            Modular11 = Tank(capacity.Modular11),
            Modular12 = Tank(capacity.Modular12)
        };
    }

    private void OnFlightData(SimConnect sender, SIMCONNECT_RECV_SIMOBJECT_DATA data)
    {
        if (data.dwRequestID == (uint)Requests.Fuel)
        {
            _fuel = (FuelCapacity)data.dwData[0];
            return;
        }
        if (data.dwRequestID != (uint)Requests.Flight) return;
        var raw = (FlightData)data.dwData[0];
        var snapshot = new FlightSnapshot
        {
            Title = raw.Title?.Trim() ?? "",
            Latitude = raw.Latitude,
            Longitude = raw.Longitude,
            AltitudeMslFt = raw.Altitude,
            AltitudeAglFt = raw.AboveGround,
            IndicatedAirspeedKt = raw.Airspeed,
            GroundSpeedKt = raw.GroundSpeed,
            VerticalSpeedFpm = raw.VerticalSpeed,
            PitchDeg = -raw.Pitch,
            BankDeg = raw.Bank,
            HeadingTrueDeg = raw.Heading,
            SideslipDeg = raw.Beta,
            GForce = raw.GForce,
            FlapsPercent = raw.Flaps,
            GearDown = raw.Gear > 50,
            OnGround = raw.OnGround != 0,
            WindDirectionTrueDeg = raw.WindDirection,
            WindKt = raw.WindKt,
            Precipitation = raw.PrecipState == 0 ? "none" : "precipitation",
            VisibilityM = raw.Visibility,
            TemperatureC = raw.Temperature,
            QnhMb = raw.Qnh,
            AtcLandingRunway = raw.AtcRunway?.Trim() ?? "",
            SuggestedRunwayFt = raw.SuggestedRunway,
            StallLandingKt = raw.StallLanding,
            StallCleanKt = raw.StallClean,
            RotationSpeedKt = raw.RotationSpeed,
            TakeoffSpeedKt = raw.TakeoffSpeed,
            CrashFlag = raw.CrashFlag,
            Crashed = Crashed || raw.CrashFlag != 0 || raw.CrashSequence is 1 or 4 or 11,
            Slew = raw.Slew != 0,
            CameraState = raw.CameraState,
            GroundAltitudeFt = raw.GroundAltitude
        };
        Latest = snapshot;
        if (!string.Equals(snapshot.Title, _inputAircraft, StringComparison.Ordinal)) RefreshInputEvents();
        SnapshotReceived?.Invoke(snapshot);
    }

    private void OnFacilityData(SimConnect sender, SIMCONNECT_RECV_FACILITY_DATA data)
    {
        if (_building == null) return;
        if ((SIMCONNECT_FACILITY_DATA_TYPE)data.Type == SIMCONNECT_FACILITY_DATA_TYPE.AIRPORT)
        {
            var airport = (FacilityAirport)data.Data[0];
            _building.Name = airport.Name?.Trim() ?? _building.Ident;
            _building.Latitude = airport.Latitude;
            _building.Longitude = airport.Longitude;
            _building.ElevationFt = airport.Altitude * Geo.FeetPerMeter;
            _building.MagneticVariationDeg = airport.MagVar;
        }
        else if ((SIMCONNECT_FACILITY_DATA_TYPE)data.Type == SIMCONNECT_FACILITY_DATA_TYPE.RUNWAY)
        {
            var runway = (FacilityRunway)data.Data[0];
            AddEnd(_building, runway, primary: true);
            AddEnd(_building, runway, primary: false);
        }
    }

    private void OnFacilityDataEnd(SimConnect sender, SIMCONNECT_RECV_FACILITY_DATA_END data)
    {
        if (_building == null) return;
        if (_facilityWaiters.Remove(data.RequestId, out var waiter))
        {
            waiter.TrySetResult(_building);
        }
        _building = null;
    }

    private static void AddEnd(AirportLayout airport, FacilityRunway runway, bool primary)
    {
        var number = primary ? runway.PrimaryNumber : runway.SecondaryNumber;
        var designator = primary ? runway.PrimaryDesignator : runway.SecondaryDesignator;
        if (number <= 0) return;
        var heading = primary ? runway.Heading : Geo.NormalizeHeading(runway.Heading + 180);
        var threshold = Geo.Destination(runway.Latitude, runway.Longitude, Geo.NormalizeHeading(heading + 180), (runway.Length * Geo.FeetPerMeter / 2.0) / Geo.FeetPerNauticalMile);
        var ils = primary ? runway.PrimaryIls : runway.SecondaryIls;
        airport.Runways.Add(new RunwayEnd
        {
            Ident = FormatIdent(number, designator),
            HeadingTrueDeg = heading,
            Latitude = threshold.Lat,
            Longitude = threshold.Lon,
            LengthFt = runway.Length * Geo.FeetPerMeter,
            WidthFt = runway.Width * Geo.FeetPerMeter,
            ElevationFt = runway.Altitude * Geo.FeetPerMeter,
            SlopeDeg = primary ? runway.Slope : -runway.Slope,
            Closed = (primary ? runway.PrimaryClosed : runway.SecondaryClosed) != 0,
            LandingAllowed = (primary ? runway.PrimaryLanding : runway.SecondaryLanding) != 0,
            HasIls = !string.IsNullOrWhiteSpace(ils)
        });
    }

    private static string FormatIdent(int number, int designator)
    {
        var suffix = designator switch { 1 => "L", 2 => "R", 3 => "C", _ => "" };
        return number.ToString("00") + suffix;
    }

    private enum Definitions { Flight = 1, Airport = 2, Init = 3, FuelRead = 4, FuelWrite = 5 }
    private enum Requests { Flight = 1, Fuel = 2, InputEvents = 3 }
    private enum Events { PauseSet = 1, PauseOff = 2, FlightPlanActivate = 3, PauseOn = 4, PauseEx1 = 5, FlapsUp = 6, FlapsSet = 7, Crashed = 8, Sim = 9, PauseToggle = 10, ParkingBrakeSet = 11, ZuluYearSet = 12, ZuluDaySet = 13, ZuluHoursSet = 14, ZuluMinutesSet = 15, ClockSecondsZero = 16 }
    private enum Groups { Main = 1 }

    private static class FuelTanks
    {
        public const int ModularCount = 12;
        public static readonly string[] Legacy =
        {
            "FUEL TANK LEFT MAIN", "FUEL TANK RIGHT MAIN", "FUEL TANK LEFT AUX", "FUEL TANK RIGHT AUX",
            "FUEL TANK CENTER", "FUEL TANK CENTER2", "FUEL TANK CENTER3", "FUEL TANK LEFT TIP",
            "FUEL TANK RIGHT TIP", "FUEL TANK EXTERNAL1", "FUEL TANK EXTERNAL2"
        };
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct FuelCapacity
    {
        public double LeftMain, RightMain, LeftAux, RightAux, Center, Center2, Center3, LeftTip, RightTip, External1, External2;
        public double Modular1, Modular2, Modular3, Modular4, Modular5, Modular6, Modular7, Modular8, Modular9, Modular10, Modular11, Modular12;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]
    private struct FlightData
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Title;
        public double Latitude, Longitude, Altitude, AboveGround, Airspeed, GroundSpeed, VerticalSpeed;
        public double Pitch, Bank, Heading, Beta, GForce, Flaps, Gear;
        public int OnGround;
        public double WindDirection, WindKt;
        public int PrecipState;
        public double Visibility, Temperature, Qnh;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string AtcRunway;
        public double SuggestedRunway;
        public double StallLanding, StallClean, RotationSpeed, TakeoffSpeed;
        public int CrashFlag, CrashSequence, Slew, CameraState;
        public double GroundAltitude;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]
    private struct FacilityAirport
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Name;
        public double Latitude, Longitude, Altitude;
        public float MagVar;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 1)]
    private struct FacilityRunway
    {
        public double Latitude, Longitude, Altitude;
        public float Heading, Length, Width, Slope;
        public int PrimaryNumber, PrimaryDesignator, SecondaryNumber, SecondaryDesignator;
        public byte PrimaryClosed, SecondaryClosed, PrimaryLanding, SecondaryLanding;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 8)] public string PrimaryIls;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 8)] public string SecondaryIls;
    }
}

public sealed class FlightSnapshot
{
    public string Title { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double AltitudeMslFt { get; set; }
    public double AltitudeAglFt { get; set; }
    public double IndicatedAirspeedKt { get; set; }
    public double GroundSpeedKt { get; set; }
    public double VerticalSpeedFpm { get; set; }
    public double PitchDeg { get; set; }
    public double BankDeg { get; set; }
    public double HeadingTrueDeg { get; set; }
    public double SideslipDeg { get; set; }
    public double GForce { get; set; }
    public double FlapsPercent { get; set; }
    public bool GearDown { get; set; }
    public bool OnGround { get; set; }
    public double WindDirectionTrueDeg { get; set; }
    public double WindKt { get; set; }
    public double GustKt { get; set; }
    public string Precipitation { get; set; } = "none";
    public double VisibilityM { get; set; }
    public double TemperatureC { get; set; }
    public double QnhMb { get; set; }
    public string AtcLandingRunway { get; set; } = "";
    public double SuggestedRunwayFt { get; set; }
    public double StallLandingKt { get; set; }
    public double StallCleanKt { get; set; }
    public double RotationSpeedKt { get; set; }
    public double TakeoffSpeedKt { get; set; }
    public int CrashFlag { get; set; }
    public bool Crashed { get; set; }
    public bool Slew { get; set; }
    public int CameraState { get; set; }
    public double GroundAltitudeFt { get; set; }

    public FlightSample ToSample(double timeSeconds) => new()
    {
        TimeSeconds = timeSeconds,
        Latitude = Latitude,
        Longitude = Longitude,
        AltitudeMslFt = AltitudeMslFt,
        AltitudeAglFt = AltitudeAglFt,
        IndicatedAirspeedKt = IndicatedAirspeedKt,
        GroundSpeedKt = GroundSpeedKt,
        VerticalSpeedFpm = VerticalSpeedFpm,
        PitchDeg = PitchDeg,
        BankDeg = BankDeg,
        HeadingTrueDeg = HeadingTrueDeg,
        SideslipDeg = SideslipDeg,
        GForce = GForce,
        FlapsPercent = FlapsPercent,
        GearDown = GearDown,
        OnGround = OnGround,
        WindDirectionTrueDeg = WindDirectionTrueDeg,
        WindKt = WindKt
    };

    public WeatherSnapshot ToWeather() => new()
    {
        WindDirectionTrueDeg = WindDirectionTrueDeg,
        WindKt = WindKt,
        GustKt = WindKt,
        VisibilityM = VisibilityM,
        TemperatureC = TemperatureC,
        QnhMb = QnhMb,
        Precipitation = Precipitation
    };
}
