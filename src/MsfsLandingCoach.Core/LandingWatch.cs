namespace MsfsLandingCoach.Core;

public enum LandingEnd
{
    None,
    Stopped,
    Crashed,
    Aborted
}

public readonly record struct LandingFrame(
    DateTime Utc,
    bool OnGround,
    double GroundSpeedKt,
    double IndicatedAirspeedKt,
    bool Paused,
    bool Crashed,
    int CrashFlag,
    bool Slew);

public sealed class LandingWatch
{
    public const double StoppedSpeedKt = 1.5;
    public const double StoppedHoldSeconds = 1.0;
    public const double MinAirborneSeconds = 5.0;

    private bool _armed;
    private bool _airborne;
    private bool _touchedDown;
    private bool _ended;
    private DateTime? _airborneSince;
    private DateTime? _stoppedSince;

    public bool Recording => !_ended && (_armed || _airborne);
    public bool TouchedDown => _touchedDown;
    public int CrashFlag { get; private set; }

    public void Arm()
    {
        Reset();
        _armed = true;
    }

    public void Reset()
    {
        _armed = false;
        _airborne = false;
        _touchedDown = false;
        _ended = false;
        _airborneSince = null;
        _stoppedSince = null;
        CrashFlag = 0;
    }

    public LandingEnd Observe(LandingFrame frame)
    {
        if (_ended) return LandingEnd.None;

        if (frame.Slew)
        {
            if (!Recording) return LandingEnd.None;
            return End(_touchedDown ? LandingEnd.Stopped : LandingEnd.Aborted);
        }

        if (!frame.OnGround && frame.IndicatedAirspeedKt > 30)
        {
            _airborne = true;
            _airborneSince ??= frame.Utc;
            _touchedDown = false;
            _stoppedSince = null;
        }

        if (!Recording) return LandingEnd.None;

        if (frame.Crashed)
        {
            CrashFlag = frame.CrashFlag;
            return End(LandingEnd.Crashed);
        }

        var airborneLongEnough = _airborneSince != null
            && (frame.Utc - _airborneSince.Value).TotalSeconds >= MinAirborneSeconds;
        if (_airborne && airborneLongEnough && frame.OnGround)
        {
            _touchedDown = true;
        }

        if (_touchedDown && frame.OnGround && !frame.Paused && frame.GroundSpeedKt <= StoppedSpeedKt)
        {
            _stoppedSince ??= frame.Utc;
            if ((frame.Utc - _stoppedSince.Value).TotalSeconds >= StoppedHoldSeconds)
            {
                return End(LandingEnd.Stopped);
            }
        }
        else
        {
            _stoppedSince = null;
        }

        return LandingEnd.None;
    }

    public LandingEnd Interrupt()
    {
        if (_ended || !Recording) return LandingEnd.None;
        return End(_touchedDown ? LandingEnd.Stopped : LandingEnd.Aborted);
    }

    private LandingEnd End(LandingEnd reason)
    {
        _ended = true;
        return reason;
    }

    public static string CrashSummary(int flag) => flag switch
    {
        2 => "The aircraft crashed into terrain.",
        6 or 14 => "The aircraft crashed into a building.",
        8 => "The aircraft crashed into water.",
        10 => "The aircraft crashed with the gear up.",
        12 => "The aircraft crashed from overstress.",
        16 => "The aircraft crashed into another aircraft.",
        18 => "The aircraft crashed into a fuel truck.",
        _ => "The aircraft crashed."
    };
}
