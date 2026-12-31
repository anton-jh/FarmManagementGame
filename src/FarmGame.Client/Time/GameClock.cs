using System.Diagnostics;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Time;

/// <summary>
/// Runs the simulation at the chosen speed. When it can't keep up within its share of a frame it falls behind; it
/// never skips or coarsens anything (03, Cost at high speed).
/// </summary>
public sealed class GameClock(FarmSimulation simulation)
{
    private const double BudgetMs = 10;

    /// <summary>Checked against the budget after each slice of this much simulation time.</summary>
    private const long SliceMs = 60_000;

    /// <summary>A long hitch, such as moving the window, isn't caught up on.</summary>
    private const double LongestFrameSeconds = 0.25;

    private double _remainderMs;

    public static IReadOnlyList<int> Speeds { get; } = [0, 1, 10, 60, 600, 3600, 21600, 86400];

    /// <summary>Simulated seconds per real second; 0 is paused.</summary>
    public int Speed
    {
        get;
        set
        {
            if (value != 0) RunningSpeed = value;
            field = value;
        }
    } = 60;

    /// <summary>The speed while the game runs: the one before the pause when it is paused.</summary>
    public int RunningSpeed { get; private set; } = 60;

    /// <summary>Pauses, or goes back to the speed before the pause.</summary>
    public void TogglePause() => Speed = Speed == 0 ? RunningSpeed : 0;

    /// <summary>The time the last advance took.</summary>
    public double LastAdvanceMs { get; private set; }

    /// <summary>The simulation is running slower than asked.</summary>
    public bool IsBehind { get; private set; }

    public void Advance(double realSeconds)
    {
        var wanted = Math.Min(realSeconds, LongestFrameSeconds) * 1000 * Speed + _remainderMs;
        var whole = (long)wanted;
        _remainderMs = wanted - whole;

        var target = simulation.NowMs + whole;
        var start = Stopwatch.GetTimestamp();
        IsBehind = false;
        while (simulation.NowMs < target)
        {
            if (Stopwatch.GetElapsedTime(start).TotalMilliseconds > BudgetMs)
            {
                IsBehind = true;
                break;
            }
            simulation.AdvanceTo(Math.Min(target, simulation.NowMs + SliceMs));
        }
        LastAdvanceMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
}
