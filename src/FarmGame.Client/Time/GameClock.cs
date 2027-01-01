using System.Diagnostics;
using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Time;

/// <summary>
/// Runs the simulation at the chosen speed, or skips to a time, and pauses for alerts. When it can't keep up within
/// its share of a frame it falls behind; it never skips or coarsens anything (03, Cost at high speed).
/// </summary>
/// <param name="pausesForAlerts">False only for measuring, which has nobody to react to them.</param>
public sealed class GameClock(FarmSimulation simulation, PlayerOrders orders, bool pausesForAlerts)
{
    public const int FastestSpeed = 600;

    /// <summary>How fast a skip goes: a day per second.</summary>
    private const int SkipSpeed = 86_400;

    private const double BudgetMs = 10;

    /// <summary>Checked against the budget after each slice of this much simulation time.</summary>
    private const long SliceMs = 60_000;

    /// <summary>A long hitch, such as moving the window, isn't caught up on.</summary>
    private const double LongestFrameSeconds = 0.25;

    private double _remainderMs;

    /// <summary>Raised when a skip is over and the game is paused, unless the player stopped it.</summary>
    public event Action<SkipEnd>? SkipEnded;

    public static IReadOnlyList<int> Speeds { get; } = [0, 1, 10, 60, FastestSpeed];

    /// <summary>Simulated seconds per real second; 0 is paused, also during a skip. Setting it stops a skip.</summary>
    public int Speed
    {
        get;
        set
        {
            if (value is < 0 or > FastestSpeed) throw new ArgumentOutOfRangeException(nameof(value), value, $"The speed has to be from 0 to {FastestSpeed}.");
            if (value != 0) RunningSpeed = value;
            field = value;
            Skip = null;
            _remainderMs = 0;
        }
    } = 60;

    /// <summary>The speed while the game runs: the one before the pause when it is paused.</summary>
    public int RunningSpeed { get; private set; } = 60;

    /// <summary>The speed that time goes at now, also during a skip.</summary>
    public int CurrentSpeed => Skip is null ? Speed : SkipSpeed;

    /// <summary>The skip under way, or null.</summary>
    public TimeSkip? Skip { get; private set; }

    /// <summary>Pauses, or goes back to the speed before the pause. Stops a skip.</summary>
    public void TogglePause() => Speed = Speed == 0 && Skip is null ? RunningSpeed : 0;

    /// <summary>Starts to skip to a time, and pauses there. False if the time is already over.</summary>
    public bool StartSkip(long toMs)
    {
        if (toMs <= simulation.NowMs) return false;
        Speed = 0;
        Skip = new TimeSkip(simulation, orders, toMs);
        return true;
    }

    /// <summary>The time the last advance took.</summary>
    public double LastAdvanceMs { get; private set; }

    /// <summary>The simulation is running slower than asked.</summary>
    public bool IsBehind { get; private set; }

    public void Advance(double realSeconds)
    {
        var wanted = Math.Min(realSeconds, LongestFrameSeconds) * 1000 * CurrentSpeed + _remainderMs;
        var whole = (long)wanted;
        _remainderMs = wanted - whole;

        var reachMs = Skip is null ? long.MaxValue : pausesForAlerts ? Skip.FindReachMs() : Skip.ToMs;
        var target = Math.Min(simulation.NowMs + whole, reachMs);
        var alertsBefore = simulation.Alerts.Count;
        var start = Stopwatch.GetTimestamp();
        var hasAlert = false;
        IsBehind = false;
        while (simulation.NowMs < target && !hasAlert)
        {
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds > BudgetMs)
            {
                IsBehind = true;
                break;
            }
            var sliceEndMs = Math.Min(target, simulation.NowMs + SliceMs);
            if (pausesForAlerts) hasAlert = simulation.AdvanceToAlert(sliceEndMs);
            else simulation.AdvanceTo(sliceEndMs);
        }
        LastAdvanceMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        if (Skip is { } skip) EndIfOver(skip, hasAlert ? simulation.Alerts.Skip(alertsBefore).ToList() : []);
        else if (hasAlert) Speed = 0;
    }

    private void EndIfOver(TimeSkip skip, IReadOnlyList<Alert> alerts)
    {
        // Measuring doesn't look at the forecast.
        var hasFailed = pausesForAlerts && skip.HasFailed;
        var isAtWait = skip.EndlessWaits.Count > 0 && skip.EndlessWaits[0].Wait.StartMs == simulation.NowMs;
        if (alerts.Count == 0 && !hasFailed && !isAtWait && simulation.NowMs < skip.ToMs) return;
        Speed = 0;
        SkipEnded?.Invoke(new SkipEnd(alerts, isAtWait ? skip.EndlessWaits.Where(w => alerts.All(a => a.Vehicle != w.Vehicle)).ToList() : [], hasFailed));
    }
}
