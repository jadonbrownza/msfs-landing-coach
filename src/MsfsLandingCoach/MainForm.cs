using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.WinForms;
using MsfsLandingCoach.Core;

namespace MsfsLandingCoach;

internal sealed class MainForm : Form
{
    private readonly SimConnectSession _sim = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 50 };
    private readonly List<FlightSample> _samples = new();
    private readonly LandingWatch _watch = new();
    private readonly List<CatalogAirport> _catalog;
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly SceneryOverlayForm _sceneryOverlay = new();
    private readonly GradeOverlayForm _gradeOverlay = new();
    private bool _gameOverlay;
    private bool _grading;
    private bool _gradeOverlayOn;
    private int? _gradeScore;
    private string _gradeLabel = "";
    private readonly JsonSerializerOptions _json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
    private AppSettings _settings;
    private PanelServer? _panel;
    private DateTime _sessionStart = DateTime.UtcNow;
    private bool _saving;
    private bool _rolloutAnnounced;
    private bool _holdWatch;
    private bool _uiReady;
    private bool _placed;
    private bool _approachScored;
    private bool _liveReport;
    private bool _askSkip;
    private bool _celebrate;
    private int? _lastScore;
    private AirportLayout? _airport;
    private RunwayEnd? _runway;
    private string _runwayReason = "";
    private MetarReport? _metar;
    private AtisBrief? _atis;
    private ApproachSetup? _setup;
    private ApproachSetup? _placedSetup;
    private double _fuelFraction;
    private string _fuelTitle = "";
    private LandingReport? _report;
    private string _status = "Start MSFS 2024, then connect.";
    private string _keyTest = "";
    private string _airportIdent = "";
    private List<CatalogAirport> _searchResults = new();
    private DateTime _lastAircraftPush = DateTime.MinValue;
    private string _lastAircraftTitle = "";
    private FlightSnapshot? _lastSnapshot;
    private bool _restoreMaximized;
    private bool _placementReady;
    private bool _loading;
    private bool _awaitingScenery;
    private bool _awaitingStartReset;
    private DateTime _startResetSince = DateTime.UtcNow;
    private double _lastResetFlaps = 100;
    private bool _placing;
    private bool _releaseScenery;
    private string _loadingText = "";
    private int _continueToken;
    private readonly LeaderboardClient _leaderboard = new();
    private AuthTokens? _session;
    private long? _activeLandingId;
    private string _boardAirport = "";
    private string _boardFamily = "any";
    private object? _board;
    private string _boardError = "";
    private object? _boardEntry;
    private string _accountStatus = "";
    private string _submitStatus = "";
    private bool _accountBusy;

    public MainForm()
    {
        Text = "MSFS Landing Coach";
        Width = 1280;
        Height = 840;
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        var iconPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
        if (File.Exists(iconPath)) Icon = new Icon(iconPath);
        Padding = new Padding(1);
        BackColor = Color.FromArgb(16, 20, 26);
        _web.DefaultBackgroundColor = Color.FromArgb(255, 16, 20, 26);
        _settings = AppStorage.LoadSettings();
        _session = _settings.GetSession();
        RestoreWindowPlacement();
        _catalog = LoadCatalog();
        Controls.Add(_web);
        _timer.Tick += (_, _) => OnTick();
        _timer.Start();
        _sim.StatusChanged += text => BeginInvoke(() => { _status = text; Push(); });
        _sim.Disconnected += () => BeginInvoke(OnSimDisconnected);
        _sim.PauseChanged += paused => BeginInvoke(() => OnPauseChanged(paused));
        _sim.FlightStateChanged += () => BeginInvoke(() => { RefreshFlightStatus(); Push(); });
        _sim.SnapshotReceived += OnSnapshot;
        _sceneryOverlay.StartFlying += () => BeginInvoke(ResumeFromOverlay);
        _sceneryOverlay.OpenSite += () => OpenExternal("https://brownkapitaal.com");
        StartPanel();
        Shown += async (_, _) => await StartUi();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        MaximizedBounds = Screen.FromHandle(Handle).WorkingArea;
        var round = 2;
        DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (_restoreMaximized) WindowState = FormWindowState.Maximized;
        _placementReady = true;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!_placementReady) return;
        if (WindowState == FormWindowState.Maximized) _restoreMaximized = true;
        else if (WindowState == FormWindowState.Normal) _restoreMaximized = false;
    }

    protected override void DefWndProc(ref Message m)
    {
        if (m.Msg == 0x0402) _sim.ReceiveMessage();
        base.DefWndProc(ref m);
    }

    protected override void WndProc(ref Message m)
    {
        const int wmNcHitTest = 0x84;
        const int htClient = 1;
        if (m.Msg == wmNcHitTest && WindowState != FormWindowState.Maximized)
        {
            base.WndProc(ref m);
            if ((int)m.Result == htClient)
            {
                var point = PointToClient(Cursor.Position);
                const int grip = 6;
                var left = point.X <= grip;
                var right = point.X >= ClientSize.Width - grip;
                var top = point.Y <= grip;
                var bottom = point.Y >= ClientSize.Height - grip;
                if (top && left) m.Result = 13;
                else if (top && right) m.Result = 14;
                else if (bottom && left) m.Result = 16;
                else if (bottom && right) m.Result = 17;
                else if (left) m.Result = 10;
                else if (right) m.Result = 11;
                else if (top) m.Result = 12;
                else if (bottom) m.Result = 15;
            }
            return;
        }
        base.WndProc(ref m);
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveWindowPlacement();
        _sceneryOverlay.HideOverlay();
        _sceneryOverlay.Dispose();
        _gradeOverlay.HideOverlay();
        _gradeOverlay.Dispose();
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _panel?.Dispose();
        _sim.Dispose();
        base.OnFormClosed(e);
    }

    private void RestoreWindowPlacement()
    {
        var width = Math.Max(MinimumSize.Width, _settings.WindowWidth ?? 1280);
        var height = Math.Max(MinimumSize.Height, _settings.WindowHeight ?? 840);
        _restoreMaximized = _settings.WindowMaximized;
        if (_settings.WindowLeft is int left && _settings.WindowTop is int top)
        {
            var bounds = new Rectangle(left, top, width, height);
            if (IsOnScreen(bounds))
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = bounds;
                return;
            }
        }
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(width, height);
    }

    private void SaveWindowPlacement()
    {
        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        if (bounds.Width < MinimumSize.Width || bounds.Height < MinimumSize.Height) return;
        _settings.WindowLeft = bounds.Left;
        _settings.WindowTop = bounds.Top;
        _settings.WindowWidth = bounds.Width;
        _settings.WindowHeight = bounds.Height;
        _settings.WindowMaximized = WindowState == FormWindowState.Maximized || (WindowState == FormWindowState.Minimized && _restoreMaximized);
        AppStorage.SaveSettings(_settings);
    }

    private static bool IsOnScreen(Rectangle bounds)
    {
        foreach (var screen in Screen.AllScreens)
        {
            var visible = Rectangle.Intersect(screen.WorkingArea, bounds);
            if (visible.Width >= 80 && visible.Height >= 40) return true;
        }
        return false;
    }

    private async Task StartUi()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "www");
        var environment = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, null, new Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required"
        });
        await _web.EnsureCoreWebView2Async(environment);
        _web.CoreWebView2.SetVirtualHostNameToFolderMapping("coach.local", folder, Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
        _web.CoreWebView2.WebMessageReceived += async (_, args) => await OnMessage(args.WebMessageAsJson);
        _web.CoreWebView2.NavigationStarting += (_, args) =>
        {
            if (args.Uri.StartsWith("https://coach.local/", StringComparison.OrdinalIgnoreCase)) return;
            args.Cancel = true;
            OpenExternal(args.Uri);
        };
        _web.CoreWebView2.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            OpenExternal(args.Uri);
        };
        _web.CoreWebView2.Navigate("https://coach.local/index.html");
        TryConnect();
        UpdateService.StartBackgroundCheck();
        _ = RestoreSessionAsync();
    }

    private async Task OnMessage(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var cmd = root.GetProperty("cmd").GetString();
        try
        {
            switch (cmd)
            {
                case "ready":
                    _uiReady = true;
                    Push();
                    break;
                case "search":
                    _searchResults = AirportCatalog.Search(_catalog, root.GetProperty("query").GetString() ?? "");
                    Push();
                    break;
                case "load":
                    if (!ReadyForFlight()) break;
                    _airportIdent = (root.GetProperty("airport").GetString() ?? "").Trim().ToUpperInvariant();
                    if (string.IsNullOrWhiteSpace(_airportIdent)) break;
                    _searchResults = new List<CatalogAirport>();
                    await WithLoadingAsync("Loading " + _airportIdent, LoadAirportAsync);
                    break;
                case "defaults":
                    if (_airport == null) break;
                    ReadPattern(root);
                    await ApplyDefaultsAsync(false);
                    break;
                case "random":
                    if (_airport == null) break;
                    ReadPattern(root);
                    await ApplyDefaultsAsync(true);
                    break;
                case "preview":
                    if (_airport == null) break;
                    ReadPattern(root);
                    await PreviewAsync(root);
                    break;
                case "place":
                    if (_airport == null || !ReadyForFlight()) break;
                    _continueToken++;
                    ReadPattern(root);
                    await PreviewAsync(root);
                    await WithLoadingAsync(SceneryText(), PlaceAsync);
                    break;
                case "redo":
                    if (!CanRedo() || !ReadyForFlight()) break;
                    _continueToken++;
                    await WithLoadingAsync(SceneryText(), async () =>
                    {
                        if (!await RestoreRedoStartAsync())
                        {
                            _status = "Could not restore the original start for this landing.";
                            Push();
                            return;
                        }
                        await PlaceAsync();
                    });
                    break;
                case "resume":
                    if (!CanResume()) break;
                    ResumeFlight();
                    break;
                case "next":
                    if (!ReadyForFlight()) break;
                    _continueToken++;
                    if (NeedsSkipConfirm() && !(root.TryGetProperty("confirmed", out var confirmed) && confirmed.GetBoolean()))
                    {
                        _status = "This approach has started. Confirm before leaving this airport.";
                        Push();
                        break;
                    }
                    await WithLoadingAsync("Loading a random airport", () => NextAirportAsync());
                    break;
                case "settings":
                    SaveSettings(root);
                    break;
                case "openKeys":
                    OpenExternal("https://platform.openai.com/api-keys");
                    break;
                case "openSite":
                    OpenExternal("https://brownkapitaal.com");
                    break;
                case "models":
                    await LoadModelsAsync(root.GetProperty("key").GetString() ?? "");
                    break;
                case "testKey":
                    await TestKeyAsync(root.GetProperty("key").GetString() ?? "");
                    break;
                case "panel":
                    _status = "Panel installed to " + PanelInstaller.Install() + ". Restart the sim to see it.";
                    Push();
                    break;
                case "history":
                    OpenHistory(root.GetProperty("id").GetInt64());
                    break;
                case "signIn":
                    await SignInAsync(root.GetProperty("provider").GetString() ?? "");
                    break;
                case "signOut":
                    await SignOutAsync();
                    break;
                case "saveCallsign":
                    await SaveCallsignAsync(root.GetProperty("callsign").GetString() ?? "");
                    break;
                case "deleteAccount":
                    await DeleteAccountAsync();
                    break;
                case "loadBoard":
                    await LoadBoardAsync(root);
                    break;
                case "openBoardEntry":
                    await OpenBoardEntryAsync(root);
                    break;
                case "submitLanding":
                    await SubmitLandingAsync(root);
                    break;
                case "openPublicBoard":
                    OpenExternal(ReleaseConfig.PublicBoardUrl + (string.IsNullOrWhiteSpace(_boardAirport) ? "" : "/" + _boardAirport));
                    break;
                case "sidebar":
                    _settings.SidebarWidth = Math.Clamp(root.GetProperty("width").GetInt32(), 168, 360);
                    _settings.SidebarCollapsed = root.GetProperty("collapsed").GetBoolean();
                    AppStorage.SaveSettings(_settings);
                    break;
                case "windowDrag":
                    ReleaseCapture();
                    SendMessage(Handle, 0xA1, 2, 0);
                    break;
                case "windowMin":
                    WindowState = FormWindowState.Minimized;
                    break;
                case "windowMax":
                    WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                    Push();
                    break;
                case "windowClose":
                    Close();
                    break;
            }
        }
        catch (Exception ex)
        {
            _loading = false;
            _loadingText = "";
            _status = ex.Message;
            Push();
        }
    }

    private void ReadPattern(JsonElement root)
    {
        if (root.TryGetProperty("pattern", out var pattern)) _settings.Pattern = pattern.GetString() ?? "Straight-in";
        if (root.TryGetProperty("surprises", out var surprises)) _settings.AtcSurprises = surprises.GetBoolean();
    }

    private void OnTick()
    {
        if (!_sim.Connected) TryConnect();
        else _sim.ReceiveMessage();
        RefreshGameOverlay();
        RefreshGradeOverlay();
    }

    private static bool IsSceneryLoad(string text) =>
        text.Contains("scenery", StringComparison.OrdinalIgnoreCase);

    private void RefreshGameOverlay()
    {
        var camera = _sim.Latest?.CameraState ?? 0;
        var scenery = (_loading && IsSceneryLoad(_loadingText)) || _placing || _awaitingScenery;
        var waiting = FlightReady.WaitingToUnpause(_placed, _approachScored, _sim.Paused, scenery, _sim.PauseFlags, camera);
        var overlayReady = FlightReady.ShowGameOverlay(scenery, waiting, _sim.PauseFlags, camera) && SimWindow.TryGetBounds(out _);
        var show = overlayReady && SimWindow.IsForeground(OverlayHandles());
        _gameOverlay = overlayReady;
        if (show) _sceneryOverlay.ShowOverSim(scenery ? (_loadingText.Length > 0 ? _loadingText : SceneryText()) : PauseKeybindReader.StartFlyingPrompt(), !scenery && CanResume(), scenery, PauseKeybindReader.Keys());
        else _sceneryOverlay.HideOverlay();
        if (overlayReady) HideGradeOverlay();
    }

    private IntPtr[] OverlayHandles()
    {
        var handles = new List<IntPtr>();
        if (_sceneryOverlay.IsHandleCreated) handles.Add(_sceneryOverlay.Handle);
        if (_gradeOverlay.IsHandleCreated) handles.Add(_gradeOverlay.Handle);
        return handles.ToArray();
    }

    private void RefreshGradeOverlay()
    {
        if (!_gradeOverlayOn || _gameOverlay || SceneryLoad.CameraInMenu(_sim.Latest?.CameraState ?? 0) || !SimWindow.IsForeground(OverlayHandles()))
        {
            _gradeOverlay.HideOverlay();
            return;
        }
        _gradeOverlay.ShowGrade(_grading ? "Grading the landing" : null, _gradeScore, _gradeLabel);
    }

    private void HideGradeOverlay()
    {
        _gradeOverlayOn = false;
        _gradeScore = null;
        _gradeLabel = "";
        _gradeOverlay.HideOverlay();
    }

    private void FocusCoach()
    {
        if (WindowState == FormWindowState.Minimized)
            WindowState = _restoreMaximized ? FormWindowState.Maximized : FormWindowState.Normal;
        Show();
        Activate();
        SimWindow.FocusHandle(Handle);
    }

    private void BeginLandingGrade(string status)
    {
        _grading = true;
        _status = status;
        if (_settings.ContinuationMode)
        {
            _gradeOverlayOn = true;
            _gradeScore = null;
            _gradeLabel = "";
            SimWindow.Focus();
            RefreshGradeOverlay();
        }
        else
        {
            HideGradeOverlay();
            FocusCoach();
        }
        Push();
    }

    private void EndLandingGrade(bool scored)
    {
        _grading = false;
        if (!scored)
        {
            HideGradeOverlay();
            FocusCoach();
        }
    }

    private void ResumeFromOverlay()
    {
        if (!CanResume()) return;
        ResumeFlight();
    }

    private void ResumeFlight()
    {
        _releaseScenery = true;
        _awaitingScenery = false;
        _sceneryOverlay.HideOverlay();
        SimWindow.Focus();
        if (_sim.Paused) PauseKeySender.Send(PauseKeybindReader.PrimaryKeys());
        WaitForPauseState(paused: false);
        if (_sim.Paused) _sim.Resume();
        WaitForPauseState(paused: false);
        _status = _sim.Paused
            ? "Paused at the start. Press " + PauseKeybindReader.UnpauseHint() + " to unpause."
            : "Flying.";
        RefreshGameOverlay();
        SimWindow.Focus();
        Push();
    }

    private void WaitForPauseState(bool paused)
    {
        var until = DateTime.UtcNow.AddMilliseconds(400);
        while (DateTime.UtcNow < until)
        {
            _sim.ReceiveMessage();
            if (_sim.Paused == paused) return;
            Thread.Sleep(20);
        }
    }

    private void TryConnect()
    {
        if (_sim.Connected) return;
        try { _sim.Connect(Handle); }
        catch { _status = "Waiting for MSFS 2024."; }
    }

    private bool ReadyForFlight()
    {
        if (_sim.CanAcceptFlight) return true;
        RefreshFlightStatus();
        Push();
        return false;
    }

    private bool CanResume() =>
        FlightReady.CanResume(_sim.Connected, _loading || _placing, _placed, _sim.Paused, _sim.Latest?.Title, _awaitingScenery);

    private void RefreshFlightStatus()
    {
        if (_loading) return;
        TryFinishAwaitedScenery();
        if (!_sim.Connected)
        {
            if (_status.StartsWith("Connected", StringComparison.Ordinal) || _status.StartsWith("Start a free flight", StringComparison.Ordinal) || _status.StartsWith("The sim is", StringComparison.Ordinal))
                _status = "Waiting for MSFS 2024.";
            return;
        }
        if (_awaitingScenery)
        {
            _status = "Scenery is still loading. Press " + PauseKeybindReader.UnpauseHint() + " when you can see the aircraft.";
            return;
        }
        if (_placed && !_approachScored && !_sim.CanAcceptFlight)
        {
            _status = "Paused at the start. Press " + PauseKeybindReader.UnpauseHint() + " to unpause.";
            return;
        }
        if (_sim.CanAcceptFlight)
        {
            if (_status.StartsWith("Connected to MSFS", StringComparison.Ordinal) || _status.StartsWith("Start a free flight", StringComparison.Ordinal) || _status.StartsWith("Waiting for MSFS", StringComparison.Ordinal) || _status.StartsWith("The sim is", StringComparison.Ordinal) || _status.StartsWith("Scenery is still loading", StringComparison.Ordinal))
                _status = "In a flight. Random airport and Start approach are ready.";
            return;
        }
        if (!string.IsNullOrWhiteSpace(_sim.Latest?.Title))
        {
            _status = "The sim is not ready to place yet. Wait until the flight is running.";
            return;
        }
        _status = "Start a free flight in MSFS before Random airport or Start approach.";
    }

    private void TryFinishAwaitedScenery()
    {
        if (!_awaitingScenery || _setup == null || _loading) return;
        if (!_sim.ScenerySettled(_setup)) return;
        _awaitingScenery = false;
        _sim.FinishPlacement(startImmediately: false);
        RefreshGameOverlay();
        _status = "Paused at the start. Press " + PauseKeybindReader.UnpauseHint() + " to unpause.";
    }

    private void OnPauseChanged(bool paused)
    {
        if (!_placed || _approachScored) return;
        if (_awaitingScenery)
        {
            RefreshFlightStatus();
            Push();
            return;
        }
        _status = paused
            ? "Paused at the start. Press " + PauseKeybindReader.UnpauseHint() + " to unpause."
            : "Flying.";
        RefreshGameOverlay();
        Push();
    }

    private void OnSnapshot(FlightSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        if (_loading) return;
        if (_holdWatch && !snapshot.Slew)
        {
            _holdWatch = false;
            _watch.Reset();
            if (_placed && !_approachScored) _watch.Arm();
        }
        var end = _watch.Observe(new LandingFrame(
            DateTime.UtcNow,
            snapshot.OnGround,
            snapshot.GroundSpeedKt,
            snapshot.IndicatedAirspeedKt,
            _sim.Paused,
            snapshot.Crashed,
            snapshot.CrashFlag,
            snapshot.Slew));

        if (_watch.Recording && !_saving && KeepApproachSample(snapshot) && StartResetComplete(snapshot))
        {
            if (_samples.Count == 0)
            {
                _sessionStart = DateTime.UtcNow;
                if (!_placed)
                {
                    BeginInvoke(() =>
                    {
                        _status = "Watching this free flight. A landing will be graded when the aircraft stops.";
                        Push();
                    });
                }
            }
            var t = (DateTime.UtcNow - _sessionStart).TotalSeconds;
            _samples.Add(snapshot.ToSample(t));
        }

        if (snapshot.Title != _lastAircraftTitle || (DateTime.UtcNow - _lastAircraftPush).TotalMilliseconds >= 400)
        {
            _lastAircraftTitle = snapshot.Title;
            _lastAircraftPush = DateTime.UtcNow;
            BeginInvoke(() => { RefreshFlightStatus(); Push(); });
        }

        if (_watch.TouchedDown && !_rolloutAnnounced && end == LandingEnd.None)
        {
            _rolloutAnnounced = true;
            BeginInvoke(() =>
            {
                _status = "Recording the landing. Grading starts when the aircraft stops.";
                Push();
            });
        }

        if (end == LandingEnd.Aborted)
        {
            BeginInvoke(() =>
            {
                _samples.Clear();
                _sessionStart = DateTime.UtcNow;
                _rolloutAnnounced = false;
                _sim.ClearCrash();
                _holdWatch = snapshot.Slew;
                if (!snapshot.Slew) _watch.Reset();
                _status = "Approach recording stopped before a landing.";
                Push();
            });
            return;
        }

        if ((end == LandingEnd.Stopped || end == LandingEnd.Crashed) && !_saving)
        {
            _saving = true;
            var recorded = _samples.ToList();
            var crash = end == LandingEnd.Crashed ? LandingWatch.CrashSummary(_watch.CrashFlag != 0 ? _watch.CrashFlag : snapshot.CrashFlag) : null;
            BeginInvoke(() => BeginLandingGrade(crash ?? "Aircraft stopped. Grading the landing."));
            _ = FinishLandingAsync(snapshot, recorded, crash);
        }
    }

    private void OnSimDisconnected()
    {
        var snapshot = _lastSnapshot;
        if (snapshot != null && _watch.TouchedDown && !_saving && _samples.Count > 0
            && _airport != null && _runway != null)
        {
            _saving = true;
            var recorded = _samples.ToList();
            BeginInvoke(() => BeginLandingGrade("Aircraft stopped. Grading the landing."));
            _ = FinishLandingAsync(snapshot, recorded, null);
        }
        else if (_watch.Recording)
        {
            _watch.Reset();
            _samples.Clear();
            _rolloutAnnounced = false;
        }
        _status = "Simulator closed.";
        Push();
    }

    private async Task FinishLandingAsync(FlightSnapshot snapshot, List<FlightSample> samples, string? crashSummary)
    {
        try
        {
            var touchdown = samples.LastOrDefault(sample => sample.OnGround) ?? samples[^1];
            AirportLayout? airport = null;
            RunwayEnd? runway = null;
            if (_sim.Connected)
            {
                var nearest = NearestAirport(touchdown.Latitude, touchdown.Longitude);
                if (nearest != null)
                {
                    airport = await _sim.RequestAirportAsync(nearest.Ident);
                    runway = RunwaySelector.MatchLanding(airport, touchdown.Latitude, touchdown.Longitude, touchdown.HeadingTrueDeg);
                }
            }
            if (airport == null || runway == null)
            {
                var nearPlanned = _runway != null
                    && Math.Abs(RunwaySelector.CrossTrackFt(touchdown.Latitude, touchdown.Longitude, _runway)) <= 250
                    && RunwaySelector.AlongTrackFt(touchdown.Latitude, touchdown.Longitude, _runway) >= -800
                    && RunwaySelector.AlongTrackFt(touchdown.Latitude, touchdown.Longitude, _runway) <= _runway.LengthFt + 800;
                if (!nearPlanned || _airport == null || _runway == null)
                {
                    BeginInvoke(() =>
                    {
                        EndLandingGrade(false);
                        _status = "Could not match this landing to a runway.";
                        Push();
                    });
                    return;
                }
                airport = _airport;
                runway = _runway;
            }

            var profile = CurrentProfile();
            var weather = snapshot.ToWeather();
            var assigned = _placedSetup ?? _setup;
            var setup = assigned != null
                && string.Equals(assigned.AirportIdent, airport.Ident, StringComparison.OrdinalIgnoreCase)
                && (string.IsNullOrWhiteSpace(assigned.RunwayIdent) || string.Equals(assigned.RunwayIdent, runway.Ident, StringComparison.OrdinalIgnoreCase) || _placed)
                ? assigned
                : null;
            samples = ApproachReset.Trim(samples, setup);
            var score = LandingScorer.Score(samples, runway, weather, profile, crashSummary, setup);
            var report = LandingReportBuilder.Build(samples, airport, runway, weather, profile, score, "", null, setup);
            var record = BuildRecord(samples, airport, runway, weather, profile, setup, crashSummary, score, report, snapshot.Title);
            var key = _settings.GetOpenAiKey();
            string debrief;
            string? ai = null;
            if (!string.IsNullOrWhiteSpace(key))
            {
                report.Techniques = TechniqueCoach.ForLanding(score, report, profile);
                debrief = DebriefWriter.Write(score, airport, runway, weather, profile, report.Techniques);
                try { ai = await OpenAiDebrief.WriteAsync(key, _settings.OpenAiModel, DebriefWriter.FactsJson(score, airport, runway, weather, profile, debrief)); }
                catch (Exception ex) { ai = "AI debrief failed: " + ex.Message; }
            }
            else
            {
                report.Techniques = [];
                debrief = DebriefWriter.WriteStats(score, report);
            }
            report.Debrief = debrief;
            report.AiDebrief = ai ?? "";
            record.Report = report;
            _activeLandingId = AppStorage.SaveLanding(profile.Title, airport.Ident, runway.Ident, score, debrief, ai, weather, report, record);
            _submitStatus = "";
            _airport = airport;
            _runway = runway;
            _airportIdent = airport.Ident;
            if (_setup == null)
            {
                var reason = $"Runway {runway.Ident}.";
                _setup = ApproachPlanner.Build(airport, runway, profile, ApproachPlanner.DefaultDistanceNm, Geo.GlidepathHeightFt(ApproachPlanner.DefaultDistanceNm), 0, reason, _settings.Pattern);
            }
            _lastScore = score.Score;
            _approachScored = true;
            _liveReport = true;
            _report = report;
            _celebrate = score.Score >= _settings.ScoreMinimum;
            _status = $"Landing saved: {score.Score} {score.Grade}";
            BeginInvoke(() =>
            {
                EndLandingGrade(true);
                if (_settings.ContinuationMode)
                {
                    _gradeOverlayOn = true;
                    _gradeScore = score.Score;
                    _gradeLabel = score.Grade;
                    RefreshGradeOverlay();
                }
                else FocusCoach();
                Push();
                _ = ContinueAfterDebriefAsync(score.Score);
            });
        }
        catch (Exception ex)
        {
            BeginInvoke(() =>
            {
                EndLandingGrade(false);
                _status = "Could not score the landing: " + ex.Message;
                Push();
            });
        }
        finally
        {
            _saving = false;
            _rolloutAnnounced = false;
            _samples.Clear();
            _sessionStart = DateTime.UtcNow;
            _watch.Reset();
            _sim.ClearCrash();
        }
    }

    private bool KeepApproachSample(FlightSnapshot snapshot)
    {
        if (_samples.Count == 0) return true;
        var last = _samples[^1];
        return Geo.DistanceNm(snapshot.Latitude, snapshot.Longitude, last.Latitude, last.Longitude) <= 5;
    }

    private bool StartResetComplete(FlightSnapshot snapshot)
    {
        if (!_awaitingStartReset || _placedSetup == null) return true;
        var distanceFt = Geo.DistanceNm(snapshot.Latitude, snapshot.Longitude, _placedSetup.Latitude, _placedSetup.Longitude) * Geo.FeetPerNauticalMile;
        var falling = snapshot.FlapsPercent < _lastResetFlaps - 0.4;
        _lastResetFlaps = snapshot.FlapsPercent;
        var ready = ApproachReset.Ready(
            snapshot.FlapsPercent,
            distanceFt,
            (DateTime.UtcNow - _startResetSince).TotalSeconds,
            falling);
        if (ready) _awaitingStartReset = false;
        return ready;
    }

    private async Task LoadAirportAsync()
    {
        if (!await RequestAirportLayoutAsync()) return;
        var snapshot = _sim.Latest;
        var weather = AirportWeather(snapshot);
        var profile = CurrentProfile();
        var atcRunway = AircraftNearAirport(snapshot) ? snapshot?.AtcLandingRunway : null;
        var choice = RunwaySelector.Choose(_airport!, weather, profile, atcRunway);
        _runway = choice.Runway;
        _runwayReason = choice.Reason;
        RefreshAtis();
        await ApplyDefaultsAsync(_settings.UseRandomDefaults);
        SendDirectRoute(_sim.Latest?.Latitude, _sim.Latest?.Longitude, _sim.Latest?.AltitudeMslFt);
    }

    private async Task<bool> RequestAirportLayoutAsync()
    {
        if (string.IsNullOrWhiteSpace(_airportIdent)) return false;
        _airport = await _sim.RequestAirportAsync(_airportIdent.Trim().ToUpperInvariant());
        if (_airport == null) return false;
        _metar = await MetarClient.FetchAsync(_airport.Ident, _airport.Latitude, _airport.Longitude);
        ChooseFuelLoad();
        ApplyForcedDaylight();
        return true;
    }

    private WeatherSnapshot AirportWeather(FlightSnapshot? snapshot)
    {
        if (AircraftNearAirport(snapshot) && snapshot != null) return snapshot.ToWeather();
        if (_metar != null) return _metar.ToWeather();
        return snapshot?.ToWeather() ?? new WeatherSnapshot();
    }

    private bool AircraftNearAirport(FlightSnapshot? snapshot)
    {
        if (_airport == null || snapshot == null) return false;
        return Geo.DistanceNm(snapshot.Latitude, snapshot.Longitude, _airport.Latitude, _airport.Longitude) <= 8;
    }

    private void RefreshAtis()
    {
        if (_airport == null)
        {
            _atis = null;
            return;
        }
        var weather = AircraftNearAirport(_sim.Latest) ? _sim.Latest?.ToWeather() : _metar?.ToWeather();
        _atis = AtisBrief.Build(_airport.Ident, _metar, _runway, _runwayReason, weather, CurrentProfile());
    }

    private async Task ApplyDefaultsAsync(bool random)
    {
        if (_airport == null || _runway == null) await LoadAirportAsync();
        if (_airport == null || _runway == null) return;
        var profile = CurrentProfile();
        RefreshAtis();
        var reason = string.IsNullOrWhiteSpace(_runwayReason) ? $"Runway {_runway.Ident}." : _runwayReason;
        if (random)
        {
            _setup = ApproachPlanner.RandomizedDefaults(_airport, _runway, profile, reason, Random.Shared, _settings.AtcSurprises);
            _settings.Pattern = _setup.Pattern;
        }
        else
        {
            _setup = ApproachPlanner.Build(_airport, _runway, profile, ApproachPlanner.DefaultDistanceNm, Geo.GlidepathHeightFt(ApproachPlanner.DefaultDistanceNm), 0, reason, _settings.Pattern);
        }
        Push();
    }

    private async Task PreviewAsync(JsonElement root)
    {
        if (_airport == null || _runway == null) await LoadAirportAsync();
        if (_airport == null || _runway == null) return;
        var snapshot = _sim.Latest;
        var profile = CurrentProfile();
        var distance = root.TryGetProperty("distance", out var d) ? d.GetDouble() : 6;
        var height = root.TryGetProperty("height", out var h) ? h.GetDouble() : 1500;
        if (!ApproachRestore.SameFormStart(_setup, _runway.Ident, _settings.Pattern, distance, height))
        {
            _setup = ApproachPlanner.Build(_airport, _runway, profile, distance, height, 0, $"Runway {_runway.Ident}.", _settings.Pattern);
        }
        Push();
    }

    private async Task PlaceAsync()
    {
        if (_setup == null) await ApplyDefaultsAsync(false);
        if (_setup == null) return;
        HideGradeOverlay();
        _holdWatch = true;
        _placed = false;
        _placing = true;
        _releaseScenery = false;
        _watch.Reset();
        _samples.Clear();
        _loadingText = SceneryText();
        _status = _loadingText;
        Push();
        try
        {
            if (_fuelFraction <= 0 || !string.Equals(_fuelTitle, _sim.Latest?.Title ?? "", StringComparison.Ordinal))
                ChooseFuelLoad();
            _sim.SetFuelFraction(_fuelFraction);
            ApplyForcedDaylight();
            _placedSetup = ApproachRestore.Copy(_setup);
            _sim.PlaceAircraft(_setup, startImmediately: false);
            SendDirectRoute(_setup.Latitude, _setup.Longitude, _setup.SeaLevelAltitudeFt);
            var scenery = await _sim.WaitForSceneryAsync(_setup, () => _releaseScenery);
            if (!StartIsExact(_setup))
            {
                _sim.PlaceAircraft(_setup, startImmediately: false);
                scenery = await _sim.WaitForSceneryAsync(_setup, () => _releaseScenery);
            }
            _placed = true;
            _approachScored = false;
            _saving = false;
            _rolloutAnnounced = false;
            _samples.Clear();
            _sessionStart = DateTime.UtcNow;
            _watch.Reset();
            _watch.Arm();
            _awaitingStartReset = true;
            _startResetSince = DateTime.UtcNow;
            _lastResetFlaps = _sim.Latest?.FlapsPercent ?? 100;
            _holdWatch = false;
            _sim.ClearCrash();
            var keepFlying = scenery.KeepFlying || _releaseScenery;
            if (scenery.Ready || keepFlying)
            {
                _awaitingScenery = false;
                _sim.FinishPlacement(startImmediately: false, keepFlying);
                _status = keepFlying
                    ? "Aircraft placed. You are flying."
                    : "Paused at the start. Press " + PauseKeybindReader.UnpauseHint() + " to unpause.";
            }
            else
            {
                _awaitingScenery = true;
                _status = "Scenery is still loading. Press " + PauseKeybindReader.UnpauseHint() + " when you can see the aircraft.";
            }
        }
        finally
        {
            _placing = false;
        }
        Push();
    }

    private string SceneryText()
    {
        var ident = _setup?.AirportIdent ?? _airport?.Ident ?? _airportIdent;
        return string.IsNullOrWhiteSpace(ident) ? "Loading scenery" : "Loading scenery at " + ident;
    }

    private void SendDirectRoute(double? latitude, double? longitude, double? altitudeFt)
    {
        if (!_settings.ShowMfdRoute || !_sim.Connected || _airport == null) return;
        if (latitude == null || longitude == null) return;
        try
        {
            AppStorage.Ensure();
            var planFile = Path.Combine(AppStorage.Root, "direct.pln");
            File.WriteAllText(planFile, DirectRoutePlan.Build(_airport.Ident, latitude.Value, longitude.Value, altitudeFt ?? _airport.ElevationFt, _airport.ElevationFt));
            _sim.LoadDirectRoute(Path.Combine(AppStorage.Root, "direct"));
        }
        catch (Exception ex)
        {
            _status = "Could not load the MFD route: " + ex.Message;
        }
    }

    private async Task WithLoadingAsync(string text, Func<Task> work)
    {
        _loading = true;
        _loadingText = text;
        _status = text;
        if (IsSceneryLoad(text))
        {
            SimWindow.Focus();
            RefreshGameOverlay();
        }
        Push();
        await Task.Yield();
        try
        {
            await work();
        }
        finally
        {
            _loading = false;
            _loadingText = "";
            RefreshGameOverlay();
            Push();
        }
    }

    private async Task ContinueAfterDebriefAsync(int score)
    {
        if (!_settings.ContinuationMode) return;
        var token = ++_continueToken;
        var passed = Continuation.Passed(score, _settings.ScoreMinimum);
        _status = passed
            ? "Continuation mode: next airport after the debrief."
            : "Continuation mode: returning to the start after the debrief.";
        Push();
        await Task.Delay(Continuation.DebriefWait(score));
        if (token != _continueToken || !_settings.ContinuationMode || !_approachScored) return;
        HideGradeOverlay();
        if (!_sim.CanAcceptFlight && !CanResume()) return;
        SimWindow.Focus();
        if (passed)
        {
            await WithLoadingAsync("Loading a random airport", () => NextAirportAsync(placeImmediately: true));
            if (_placed && !_approachScored) RefreshGameOverlay();
            return;
        }
        if (_setup == null) return;
        await WithLoadingAsync(SceneryText(), PlaceAsync);
        if (_placed && !_approachScored) RefreshGameOverlay();
    }

    private bool NeedsSkipConfirm() => _placed && !_approachScored;

    private async Task NextAirportAsync(bool placeImmediately = false)
    {
        _approachScored = false;
        _placed = false;
        var snapshot = _sim.Latest;
        var profile = CurrentProfile();
        var filter = new AirportFilter
        {
            Continent = _settings.Continent,
            Country = _settings.Country,
            Size = _settings.AirportSize,
            Daylight = _settings.Daylight,
            UtcNow = DateTime.UtcNow,
            MinRunwayFt = profile.MinRunwayFt
        };
        var catalog = _catalog;
        var pool = await Task.Run(() => AirportCatalog.Filter(catalog, filter));
        var pick = AirportCatalog.PickRandom(pool, Random.Shared, _airport?.Ident);
        if (pick == null)
        {
            _status = "No airport matches those filters and this aircraft.";
            Push();
            return;
        }
        _airportIdent = pick.Ident;
        _loadingText = "Loading " + pick.Ident;
        _status = _loadingText;
        Push();
        if (_settings.AtcSurprises)
        {
            _settings.Pattern = ApproachPlanner.Patterns[Random.Shared.Next(ApproachPlanner.Patterns.Length)];
        }
        await LoadAirportAsync();
        if (_airport == null || _setup == null) return;
        if (placeImmediately)
        {
            SimWindow.Focus();
            await PlaceAsync();
            return;
        }

        FocusCoach();
        _status = $"Random airport: {pick.Ident}. Review the approach, then Start approach.";
        Push();
    }

    private void SaveSettings(JsonElement root)
    {
        _settings.ScoreMinimum = ReadScore(root, "scoreMin", _settings.ScoreMinimum);
        _settings.ScoreMaximum = 100;
        _settings.Continent = root.GetProperty("continent").GetString() ?? "";
        _settings.Country = (root.GetProperty("country").GetString() ?? "").ToUpperInvariant();
        _settings.AirportSize = root.GetProperty("size").GetString() ?? "";
        if (root.TryGetProperty("daylight", out var daylight)) _settings.Daylight = daylight.GetString() ?? "";
        _settings.OpenAiModel = root.GetProperty("model").GetString() ?? "gpt-4.1-mini";
        _settings.AtcSurprises = root.GetProperty("surprises").GetBoolean();
        _settings.StartImmediately = false;
        if (root.TryGetProperty("matchGlideHeight", out var matchGlide)) _settings.MatchGlideHeight = matchGlide.GetBoolean();
        if (root.TryGetProperty("showMfdRoute", out var showMfd)) _settings.ShowMfdRoute = showMfd.GetBoolean();
        if (root.TryGetProperty("continuationMode", out var continuation)) _settings.ContinuationMode = continuation.GetBoolean();
        if (root.TryGetProperty("celebrationSound", out var celebrationSound)) _settings.CelebrationSound = celebrationSound.GetBoolean();
        _settings.Pattern = root.GetProperty("pattern").GetString() ?? "Straight-in";
        var key = root.GetProperty("key").GetString();
        if (!string.IsNullOrWhiteSpace(key)) _settings.SetOpenAiKey(key);
        AppStorage.SaveSettings(_settings);
        ApplyForcedDaylight();
        _status = !string.IsNullOrWhiteSpace(key) ? "OpenAI key saved." : "Settings saved.";
        Push();
    }

    private void ApplyForcedDaylight()
    {
        if (_airport == null || !_sim.Connected) return;
        var mode = _settings.Daylight ?? "";
        if (!mode.StartsWith("always-", StringComparison.OrdinalIgnoreCase)) return;
        var wantDay = mode.Equals("always-day", StringComparison.OrdinalIgnoreCase);
        _sim.SetUtc(SolarClock.UtcForForcedDaylight(_airport.Latitude, _airport.Longitude, DateTime.UtcNow, wantDay));
    }

    private async Task LoadModelsAsync(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) key = _settings.GetOpenAiKey() ?? "";
        if (string.IsNullOrWhiteSpace(key))
        {
            _status = "Enter an OpenAI key first.";
            Push();
            return;
        }
        var models = await OpenAiDebrief.ListModelsAsync(key);
        _status = "Models: " + string.Join(", ", models.Take(8));
        Push();
    }

    private async Task TestKeyAsync(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) key = _settings.GetOpenAiKey() ?? "";
        if (string.IsNullOrWhiteSpace(key))
        {
            _keyTest = "Paste a key, or save one first.";
            _status = _keyTest;
            Push();
            return;
        }
        _keyTest = "Testing the key...";
        _status = _keyTest;
        Push();
        try
        {
            var models = await OpenAiDebrief.ListModelsAsync(key);
            _keyTest = models.Count > 0 ? "Key works." : "Key works, but no GPT models were returned.";
        }
        catch (Exception ex)
        {
            _keyTest = "Key test failed: " + ShortOpenAiError(ex.Message);
        }
        _status = _keyTest;
        Push();
    }

    private static string ShortOpenAiError(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var message))
            {
                return message.GetString() ?? body;
            }
        }
        catch (JsonException)
        {
        }
        return body.Length > 180 ? body[..180] : body;
    }

    private void OpenHistory(long id)
    {
        var row = AppStorage.LoadHistory().FirstOrDefault(item => item.Id == id);
        if (row == null) return;
        _report = string.IsNullOrWhiteSpace(row.ReportJson)
            ? new LandingReport
            {
                Airport = row.Airport,
                Runway = row.Runway,
                Aircraft = row.Aircraft,
                Score = row.Score,
                Grade = row.Grade,
                Summary = "Saved landing.",
                Debrief = string.IsNullOrWhiteSpace(row.AiDebrief) ? row.Debrief : row.Debrief + "\n\n" + row.AiDebrief
            }
            : JsonSerializer.Deserialize<LandingReport>(row.ReportJson, _json);
        _celebrate = false;
        _liveReport = false;
        _activeLandingId = row.Id;
        _submitStatus = row.CanSubmit ? "" : "This saved landing has no recording, so it cannot be submitted.";
        Push();
    }

    private bool CanRedo()
    {
        if (_report == null) return false;
        if (!_liveReport) return !string.IsNullOrWhiteSpace(_report.Airport);
        return _approachScored
            && !_settings.ContinuationMode
            && !Continuation.Passed(_report.Score, _settings.ScoreMinimum);
    }

    private async Task<bool> RestoreRedoStartAsync()
    {
        if (_report == null || string.IsNullOrWhiteSpace(_report.Airport) || string.IsNullOrWhiteSpace(_report.Runway))
            return false;

        _airportIdent = _report.Airport.Trim().ToUpperInvariant();
        if (!await RequestAirportLayoutAsync() || _airport == null) return false;
        var saved = _airport.Runways.FirstOrDefault(runway =>
            string.Equals(runway.Ident, _report.Runway, StringComparison.OrdinalIgnoreCase));
        if (saved == null) return false;

        _runway = saved;
        _runwayReason = $"Runway {saved.Ident}, from the saved landing.";
        RefreshAtis();

        var restored = ApproachRestore.FromReport(_report, _airport, _runway, CurrentProfile());
        if (restored == null && _liveReport && ApproachRestore.Usable(_placedSetup, _airport.Ident, _runway.Ident))
            restored = ApproachRestore.Copy(_placedSetup!);
        if (restored == null) return false;

        restored.AirportIdent = _airport.Ident;
        restored.RunwayIdent = _runway.Ident;
        if (restored.SeaLevelAltitudeFt <= 0)
        {
            restored.SeaLevelAltitudeFt = Math.Round(Geo.SeaLevelAltitudeFt(_runway.ElevationFt, restored.HeightAboveRunwayFt));
        }
        _setup = restored;
        _settings.Pattern = restored.Pattern;
        Push();
        return true;
    }

    private bool StartIsExact(ApproachSetup setup)
    {
        var snapshot = _sim.Latest;
        if (snapshot == null) return false;
        var distanceFt = Geo.DistanceNm(snapshot.Latitude, snapshot.Longitude, setup.Latitude, setup.Longitude) * Geo.FeetPerNauticalMile;
        var heightError = Math.Abs((snapshot.AltitudeMslFt - (_runway?.ElevationFt ?? snapshot.AltitudeMslFt)) - setup.HeightAboveRunwayFt);
        return distanceFt <= 150 && heightError <= 80;
    }

    private void Push()
    {
        if (!_uiReady || _web.CoreWebView2 == null) return;
        var canNext = _sim.CanAcceptFlight;
        var canPlace = canNext;
        var canResume = CanResume();
        var confirmNext = NeedsSkipConfirm();
        var askSkip = _askSkip;
        _askSkip = false;
        var payload = new
        {
            status = _status,
            loading = _loading,
            loadingText = _loadingText,
            grading = _grading,
            gameOverlay = _gameOverlay,
            keyTest = _keyTest,
            connected = _sim.Connected,
            aircraft = AircraftState(),
            maximized = WindowState == FormWindowState.Maximized,
            patterns = ApproachPlanner.Patterns,
            surprises = _settings.AtcSurprises,
            canNext,
            canPlace,
            canResume,
            confirmNext,
            askSkip,
            placed = _placed,
            startImmediately = _settings.StartImmediately,
            matchGlideHeight = _settings.MatchGlideHeight,
            runwayReason = _runway == null ? "" : $"Runway {_runway.Ident}. {_setup?.RunwayReason}",
            airport = _airport,
            airportPlace = AirportPlace(),
            reportPlace = PlaceFor(_report?.Airport),
            atis = _atis,
            searchResults = _searchResults,
            setup = _setup,
            report = _report,
            celebrate = _celebrate,
            canRedo = CanRedo(),
            historyReport = !_liveReport && _report != null,
            pauseHint = "After placing or resetting, the coach waits for scenery, then pauses. That pause is the same as your unpause control, so the propeller keeps turning and you can start flying with " + PauseKeybindReader.UnpauseHint() + ".",
            settings = new
            {
                _settings.ScoreMinimum,
                _settings.ScoreMaximum,
                _settings.Continent,
                _settings.Country,
                _settings.AirportSize,
                _settings.Daylight,
                _settings.OpenAiModel,
                _settings.StartImmediately,
                _settings.MatchGlideHeight,
                _settings.ShowMfdRoute,
                _settings.ContinuationMode,
                _settings.CelebrationSound,
                sidebarWidth = _settings.SidebarWidth,
                sidebarCollapsed = _settings.SidebarCollapsed,
                hasOpenAiKey = _settings.HasOpenAiKey
            },
            history = AppStorage.LoadHistory().Select(row => new { row.Id, row.Airport, row.Runway, row.Score, row.Grade, row.Aircraft, row.TouchdownUtc, row.CanSubmit, row.SubmittedId }),
            filterOptions = FilterOptions(),
            updateStatus = UpdateService.Status,
            appVersion = ReleaseConfig.AppVersion,
            publicBoardUrl = ReleaseConfig.PublicBoardUrl,
            account = AccountState(),
            board = _board,
            boardError = _boardError,
            boardAirport = _boardAirport,
            boardFamily = _boardFamily,
            boardEntry = _boardEntry,
            submit = SubmitState()
        };
        _celebrate = false;
        _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(payload, _json));
    }

    private void StartPanel()
    {
        try
        {
            _panel = new PanelServer(18170, PanelState, PanelCommand);
            _panel.Start();
        }
        catch (Exception ex)
        {
            _status = "Panel server did not start: " + ex.Message;
        }
    }

    private object PanelState() => new
    {
        status = _status,
        connected = _sim.Connected,
        airport = _setup?.AirportIdent ?? _airport?.Ident ?? "",
        runway = _runway?.Ident ?? "",
        height = _setup == null ? "" : $"{_setup.HeightAboveRunwayFt:0} ft above runway",
        altitude = _setup == null ? "" : $"{_setup.SeaLevelAltitudeFt:0} ft sea level",
        airspeed = _setup == null ? "" : $"{_setup.AirspeedKt:0} kt",
        canPlace = _sim.CanAcceptFlight,
        canResume = CanResume(),
        canNext = _sim.CanAcceptFlight,
        loading = _loading,
        loadingText = _loadingText,
        confirmNext = NeedsSkipConfirm(),
        score = _lastScore
    };

    private Task PanelCommand(string command)
    {
        BeginInvoke(async () =>
        {
            if (command == "place" && ReadyForFlight()) await WithLoadingAsync(SceneryText(), PlaceAsync);
            if (command == "resume" && CanResume())
                ResumeFlight();
            if (command == "next")
            {
                if (!ReadyForFlight()) return;
                if (NeedsSkipConfirm())
                {
                    _askSkip = true;
                    _status = "This approach has started. Confirm Random airport in the coach window.";
                    Push();
                }
                else await WithLoadingAsync("Loading a random airport", () => NextAirportAsync());
            }
            if (command == "defaults" && _airport != null) await ApplyDefaultsAsync(_settings.UseRandomDefaults);
            if (command == "openSite") OpenExternal("https://brownkapitaal.com");
        });
        return Task.CompletedTask;
    }

    private static void OpenExternal(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
    }

    private object FilterOptions()
    {
        return new
        {
            continents = new[]
            {
                new { code = "AF", name = "Africa" },
                new { code = "AN", name = "Antarctica" },
                new { code = "AS", name = "Asia" },
                new { code = "EU", name = "Europe" },
                new { code = "NA", name = "North America" },
                new { code = "OC", name = "Oceania" },
                new { code = "SA", name = "South America" }
            },
            countries = _catalog
                .Where(airport => !string.IsNullOrWhiteSpace(airport.Country))
                .GroupBy(airport => airport.Country)
                .Select(group => new { code = group.Key, name = group.First().CountryName, continent = group.First().Continent })
                .OrderBy(country => country.name)
                .ToList()
        };
    }

    private AircraftProfile CurrentProfile()
    {
        var snapshot = _sim.Latest;
        var stall = snapshot?.StallLandingKt > 20 ? snapshot.StallLandingKt : (double?)null;
        return AircraftProfiles.ForTitle(snapshot?.Title ?? "Cessna 172", stall, snapshot?.SuggestedRunwayFt);
    }

    private object AircraftState()
    {
        var snapshot = _sim.Latest;
        if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.Title))
        {
            return new { ready = false, title = "" };
        }

        var profile = CurrentProfile();
        return new
        {
            ready = true,
            title = snapshot.Title,
            approachSpeedKt = profile.ApproachSpeedKt,
            stallSpeedKt = snapshot.StallLandingKt > 20 ? Math.Round(snapshot.StallLandingKt) : profile.StallSpeedKt,
            stallCleanKt = snapshot.StallCleanKt > 20 ? Math.Round(snapshot.StallCleanKt) : 0,
            rotationSpeedKt = snapshot.RotationSpeedKt > 0 ? Math.Round(snapshot.RotationSpeedKt) : 0,
            takeoffSpeedKt = snapshot.TakeoffSpeedKt > 0 ? Math.Round(snapshot.TakeoffSpeedKt) : 0,
            targetPitchDeg = profile.TargetPitchDeg,
            minRunwayFt = profile.MinRunwayFt,
            landingFlapsDeg = profile.LandingFlapsDeg,
            landingFlapsTarget = profile.LandingFlapsTarget,
            landingFlapsNote = profile.LandingFlapsNote,
            maxFlapsDeg = profile.MaxFlapsDeg,
            indicatedAirspeedKt = Math.Round(snapshot.IndicatedAirspeedKt),
            flapsPercent = Math.Round(snapshot.FlapsPercent),
            flapsText = profile.FormatFlaps(snapshot.FlapsPercent),
            gearDown = snapshot.GearDown,
            onGround = snapshot.OnGround,
            altitudeAglFt = Math.Round(snapshot.AltitudeAglFt),
            pitchDeg = Math.Round(snapshot.PitchDeg, 1),
            fuelPercent = _fuelFraction > 0 ? FuelLoad.Percent(_fuelFraction) : (int?)null
        };
    }

    private void ChooseFuelLoad()
    {
        _fuelTitle = _sim.Latest?.Title ?? "";
        _fuelFraction = FuelLoad.ArrivalFraction(_fuelTitle, Random.Shared);
        _sim.SetFuelFraction(_fuelFraction);
    }

    private object? AirportPlace() => PlaceFor(_airport?.Ident);

    private object? PlaceFor(string? ident)
    {
        if (string.IsNullOrWhiteSpace(ident)) return null;
        var catalog = _catalog.FirstOrDefault(item => item.Ident.Equals(ident, StringComparison.OrdinalIgnoreCase));
        if (catalog == null) return null;
        return new
        {
            name = catalog.Name,
            municipality = catalog.Municipality,
            region = catalog.Region,
            regionName = catalog.RegionName,
            country = catalog.Country,
            countryName = catalog.CountryName,
            continent = catalog.Continent,
            continentName = ContinentName(catalog.Continent)
        };
    }

    private static string ContinentName(string code) => code.ToUpperInvariant() switch
    {
        "AF" => "Africa",
        "AN" => "Antarctica",
        "AS" => "Asia",
        "EU" => "Europe",
        "NA" => "North America",
        "OC" => "Oceania",
        "SA" => "South America",
        _ => code
    };

    private CatalogAirport? NearestAirport(double lat, double lon)
    {
        return _catalog
            .Select(a => (Airport: a, Distance: Geo.DistanceNm(lat, lon, a.Latitude, a.Longitude)))
            .OrderBy(x => x.Distance)
            .Select(x => x.Airport)
            .FirstOrDefault();
    }

    private static List<CatalogAirport> LoadCatalog()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "airports.csv");
        return File.Exists(path) ? AirportCatalog.Load(path) : new List<CatalogAirport>();
    }

    private static int ReadScore(JsonElement root, string name, int fallback)
    {
        if (!root.TryGetProperty(name, out var value)) return fallback;
        var score = value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var whole)
            ? whole
            : value.ValueKind == JsonValueKind.Number
                ? (int)Math.Round(value.GetDouble())
                : fallback;
        return Math.Clamp(score, 0, 100);
    }

    private LandingRecord BuildRecord(
        List<FlightSample> samples,
        AirportLayout airport,
        RunwayEnd runway,
        WeatherSnapshot weather,
        AircraftProfile profile,
        ApproachSetup? setup,
        string? crashSummary,
        LandingScore score,
        LandingReport report,
        string title)
    {
        var crash = !string.IsNullOrWhiteSpace(crashSummary);
        var coachStarted = setup != null;
        return new LandingRecord
        {
            RecordSchema = LandingRecord.CurrentSchema,
            Samples = samples,
            Airport = airport,
            Runway = runway,
            Weather = weather,
            Profile = profile,
            Setup = setup,
            CrashSummary = crashSummary,
            ClaimedScore = score.Score,
            ClaimedGrade = score.Grade,
            AppVersion = ReleaseConfig.AppVersion,
            ScorerVersion = LandingRecord.CurrentScorerVersion,
            TouchdownUtc = DateTime.UtcNow.ToString("o"),
            AirportIdent = airport.Ident,
            RunwayIdent = runway.Ident,
            AircraftTitle = string.IsNullOrWhiteSpace(title) ? profile.Title : title,
            AircraftFamily = AircraftFamily.FromTitle(string.IsNullOrWhiteSpace(title) ? profile.Title : title),
            CoachStarted = coachStarted,
            FreeFlight = !coachStarted,
            Crash = crash,
            Report = report
        };
    }

    private bool BusyForAccount() =>
        _loading || _grading || _awaitingScenery || _saving || _watch.Recording;

    private object AccountState() => new
    {
        signedIn = _session != null && !string.IsNullOrWhiteSpace(_session.AccessToken),
        provider = _session?.Provider ?? "",
        callsign = _session?.Callsign ?? "",
        status = _accountStatus,
        busy = _accountBusy,
        privacy = "Practice stays on this PC. A leaderboard submit stores the callsign, score, wind, aircraft title, and the full landing recording on the server. The provider email is not stored. You can delete the account from Settings."
    };

    private object SubmitState()
    {
        var record = _activeLandingId is long id ? AppStorage.LoadRecord(id) : null;
        var history = _activeLandingId is long hid ? AppStorage.LoadHistoryRow(hid) : null;
        return new
        {
            landingId = _activeLandingId,
            canSubmit = record?.CanSubmit == true,
            submittedId = history?.SubmittedId ?? "",
            status = _submitStatus,
            airport = record?.AirportIdent ?? _report?.Airport ?? "",
            signedIn = _session != null,
            hasCallsign = !string.IsNullOrWhiteSpace(_session?.Callsign)
        };
    }

    private async Task RestoreSessionAsync()
    {
        if (_session == null || string.IsNullOrWhiteSpace(_session.RefreshToken)) return;
        try
        {
            _session = await _leaderboard.RefreshAsync(_session);
            var me = await _leaderboard.MeAsync(_session.AccessToken);
            _session.Callsign = me.TryGetProperty("callsign", out var callsign) && callsign.ValueKind == JsonValueKind.String ? callsign.GetString() ?? "" : _session.Callsign;
            _session.Provider = me.TryGetProperty("provider", out var provider) ? provider.GetString() ?? _session.Provider : _session.Provider;
            PersistSession();
            BeginInvoke(Push);
        }
        catch
        {
            // A missing API must not block practice.
        }
    }

    private async Task SignInAsync(string provider)
    {
        if (BusyForAccount())
        {
            _accountStatus = "Finish the current approach, scenery load, or debrief before signing in.";
            Push();
            return;
        }
        if (provider is not ("google" or "microsoft"))
        {
            _accountStatus = "Sign in with Google or Microsoft.";
            Push();
            return;
        }

        _accountBusy = true;
        _accountStatus = "Complete sign-in in the browser.";
        Push();
        try
        {
            _session = await _leaderboard.SignInAsync(provider, OpenExternal);
            PersistSession();
            _accountStatus = string.IsNullOrWhiteSpace(_session.Callsign)
                ? "Signed in. Choose a unique callsign before you submit."
                : "Signed in as " + _session.Callsign + ".";
        }
        catch (Exception ex)
        {
            _accountStatus = "Sign-in failed: " + ex.Message;
        }
        finally
        {
            _accountBusy = false;
            Push();
        }
    }

    private async Task SignOutAsync()
    {
        if (_session != null) await _leaderboard.LogoutAsync(_session);
        _session = null;
        PersistSession();
        _accountStatus = "Signed out. Practice stays available.";
        Push();
    }

    private async Task SaveCallsignAsync(string callsign)
    {
        if (_session == null)
        {
            _accountStatus = "Sign in before choosing a callsign.";
            Push();
            return;
        }
        if (!CallsignRules.TryNormalize(callsign, out var normalized, out var error))
        {
            _accountStatus = error;
            Push();
            return;
        }

        try
        {
            await EnsureAccessTokenAsync();
            var saved = await _leaderboard.SaveCallsignAsync(_session!.AccessToken, normalized);
            _session.Callsign = saved.TryGetProperty("callsign", out var value) ? value.GetString() ?? normalized : normalized;
            PersistSession();
            _accountStatus = "Callsign saved.";
        }
        catch (Exception ex)
        {
            _accountStatus = ex.Message;
        }
        Push();
    }

    private async Task DeleteAccountAsync()
    {
        if (_session == null)
        {
            _accountStatus = "There is no signed-in account to delete.";
            Push();
            return;
        }
        try
        {
            await EnsureAccessTokenAsync();
            await _leaderboard.DeleteAccountAsync(_session!.AccessToken);
            _session = null;
            PersistSession();
            _accountStatus = "Account deleted. Local History on this PC is unchanged.";
        }
        catch (Exception ex)
        {
            _accountStatus = ex.Message;
        }
        Push();
    }

    private async Task LoadBoardAsync(JsonElement root)
    {
        _boardAirport = (root.TryGetProperty("airport", out var airport) ? airport.GetString() : _boardAirport) ?? "";
        _boardAirport = _boardAirport.Trim().ToUpperInvariant();
        _boardFamily = (root.TryGetProperty("family", out var family) ? family.GetString() : _boardFamily) ?? "any";
        _boardEntry = null;
        if (string.IsNullOrWhiteSpace(_boardAirport))
        {
            _boardError = "Choose an airport to open its board.";
            _board = null;
            Push();
            return;
        }

        try
        {
            var json = await _leaderboard.GetBoardAsync(_boardAirport, _boardFamily);
            _board = JsonSerializer.Deserialize<object>(json.GetRawText(), _json);
            _boardError = "";
        }
        catch (Exception ex)
        {
            _board = null;
            _boardError = "The board is unavailable. Practice still works. " + ex.Message;
        }
        Push();
    }

    private async Task OpenBoardEntryAsync(JsonElement root)
    {
        var airport = (root.GetProperty("airport").GetString() ?? _boardAirport).Trim().ToUpperInvariant();
        var id = root.GetProperty("id").GetString() ?? "";
        try
        {
            var json = await _leaderboard.GetEntryAsync(airport, id);
            _boardEntry = JsonSerializer.Deserialize<object>(json.GetRawText(), _json);
            if (json.TryGetProperty("report", out var report) && report.ValueKind == JsonValueKind.Object)
            {
                _report = JsonSerializer.Deserialize<LandingReport>(report.GetRawText(), _json);
                _liveReport = false;
                _celebrate = false;
            }
            _boardError = "";
        }
        catch (Exception ex)
        {
            _boardError = ex.Message;
        }
        Push();
    }

    private async Task SubmitLandingAsync(JsonElement root)
    {
        if (BusyForAccount())
        {
            _submitStatus = "Finish the current approach, scenery load, or debrief before submitting.";
            Push();
            return;
        }

        long? landingId = _activeLandingId;
        if (root.TryGetProperty("id", out var idValue) && idValue.TryGetInt64(out var parsed)) landingId = parsed;
        if (landingId == null)
        {
            _submitStatus = "There is no landing to submit.";
            Push();
            return;
        }

        if (_session == null)
        {
            _submitStatus = "Sign in to submit.";
            _accountStatus = "Sign in with Google or Microsoft, then choose a callsign.";
            Push();
            return;
        }
        if (string.IsNullOrWhiteSpace(_session.Callsign))
        {
            _submitStatus = "Choose a callsign to submit.";
            _accountStatus = "Choose a unique callsign, 3 to 24 characters.";
            Push();
            return;
        }

        var record = AppStorage.LoadRecord(landingId.Value);
        if (record == null || !record.CanSubmit)
        {
            _submitStatus = "This landing has no recording, so it cannot be submitted.";
            Push();
            return;
        }

        try
        {
            await EnsureAccessTokenAsync();
            var submissionId = await _leaderboard.SubmitAsync(_session!, record, OpenExternal);
            AppStorage.MarkSubmitted(landingId.Value, submissionId);
            _submitStatus = "Submitted. The claimed score is on the board.";
            _boardAirport = record.AirportIdent;
            await LoadBoardAsync(JsonDocument.Parse($"{{\"airport\":\"{record.AirportIdent}\",\"family\":\"{_boardFamily}\"}}").RootElement);
        }
        catch (Exception ex)
        {
            _submitStatus = ex.Message;
            Push();
        }
    }

    private async Task EnsureAccessTokenAsync()
    {
        if (_session == null) throw new InvalidOperationException("Sign in first.");
        if (DateTime.TryParse(_session.ExpiresUtc, out var expires) && expires > DateTime.UtcNow.AddMinutes(2)) return;
        _session = await _leaderboard.RefreshAsync(_session);
        PersistSession();
    }

    private void PersistSession()
    {
        _settings.SetSession(_session);
        AppStorage.SaveSettings(_settings);
    }
}
