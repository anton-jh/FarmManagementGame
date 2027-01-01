using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Time;

/// <summary>
/// A skip to a time. Besides alerts, it stops where a wait begins that has no end in sight, which only the forecast
/// knows (03, Skipping). It relies on the first half of the forecast only, so that the other half shows whether a wait ends.
/// </summary>
public sealed class TimeSkip(FarmSimulation simulation, PlayerOrders orders, long toMs)
{
    private Forecast? _checked;

    public long FromMs { get; } = simulation.NowMs;

    public long ToMs => toMs;

    /// <summary>How much of the time is skipped already, from 0 to 1.</summary>
    public double Progress => (double)(simulation.NowMs - FromMs) / (toMs - FromMs);

    /// <summary>Whether it stands still until the forecast is ready.</summary>
    public bool IsLookingAhead => orders.IsForecasting;

    /// <summary>The forecast failed, so nobody knows where to stop.</summary>
    public bool HasFailed => !orders.IsForecasting && orders.Forecast is null;

    /// <summary>The next waits without an end in sight, which all begin at the same moment.</summary>
    public IReadOnlyList<(VehicleId Vehicle, ForecastEntry Wait)> EndlessWaits { get; private set; } = [];

    /// <summary>How far it can go now. That is no further than now while it has to wait for a forecast.</summary>
    public long FindReachMs()
    {
        if (orders.IsForecasting || orders.Forecast is not { } forecast) return simulation.NowMs;
        var reliableMs = forecast.StartMs + (forecast.EndMs - forecast.StartMs) / 2;
        if (simulation.NowMs >= reliableMs)
        {
            orders.RenewForecast();
            return simulation.NowMs;
        }
        if (_checked != forecast)
        {
            _checked = forecast;
            EndlessWaits = forecast.NextEndlessWaits(simulation.NowMs);
        }
        var reachMs = Math.Min(toMs, reliableMs);
        return EndlessWaits.Count > 0 ? Math.Min(reachMs, EndlessWaits[0].Wait.StartMs) : reachMs;
    }
}

/// <summary>Why a skip is over, unless the player stopped it. Without any of these reasons, it has reached its time.</summary>
/// <param name="Alerts">The alerts it stopped for.</param>
/// <param name="EndlessWaits">What other vehicles began to wait for just then, with no end in sight.</param>
/// <param name="HasFailed">The forecast that it needs failed.</param>
public sealed record SkipEnd(IReadOnlyList<Alert> Alerts, IReadOnlyList<(VehicleId Vehicle, ForecastEntry Wait)> EndlessWaits, bool HasFailed);
