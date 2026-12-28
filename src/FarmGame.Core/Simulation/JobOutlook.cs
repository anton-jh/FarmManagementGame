using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>
/// When the ground of a job will be finished if the vehicles on it go on as they do now (07, Following). Hands out the
/// job's strips on a copy, only as far as it is asked. Only sets speeds: nobody claims ground because of it.
/// </summary>
internal sealed class JobOutlook
{
    /// <param name="FreeMs">When it is done with its last strip here.</param>
    private readonly record struct Worker(FieldPass Pass, VehiclePose At, long FreeMs);

    /// <param name="EndMs">Null if it is never finished.</param>
    private readonly record struct Claimed(long AcrossFrom, long? EndMs);

    private readonly StripLedger _unclaimed;
    private readonly List<Worker> _workers = [];
    private readonly List<Claimed> _claimed = [];
    private readonly long _gapBehind;
    private readonly JobOutlook? _before;
    private readonly long _nowMs;

    /// <param name="passes">The work under way on the job.</param>
    /// <param name="gapBehind">How far the job that follows it stays back.</param>
    /// <param name="before">The job it follows, if any.</param>
    public JobOutlook(StripLedger unclaimed, IEnumerable<FieldPass> passes, long gapBehind, JobOutlook? before, long nowMs)
    {
        _unclaimed = new StripLedger(unclaimed);
        _gapBehind = gapBehind;
        _before = before;
        _nowMs = nowMs;
        foreach (var pass in passes)
        {
            if (pass.StripEndMs is { } endMs) _workers.Add(new Worker(pass, pass.End, Math.Max(nowMs, endMs)));
            if (!pass.IsStripFinished) _claimed.Add(new Claimed(pass.Claimed.AcrossFrom, pass.StripEndMs));
        }
    }

    /// <summary>When the job that follows it may claim ground up to this far across, or null if that never comes.</summary>
    public long? ReadyMs(long acrossTo) => FinishedMs(Math.Min(acrossTo + _gapBehind, _unclaimed.AcrossTo));

    /// <summary>When all ground up to this far across will be finished, or null if nobody will.</summary>
    private long? FinishedMs(long acrossTo)
    {
        while (_unclaimed.FirstAcross < acrossTo && _workers.Count > 0) HandOut();
        if (_unclaimed.FirstAcross < acrossTo) return null;
        var finishedMs = _nowMs;
        foreach (var (acrossFrom, endMs) in _claimed)
        {
            if (acrossFrom >= acrossTo) continue;
            if (endMs is not { } end) return null;
            finishedMs = Math.Max(finishedMs, end);
        }
        return finishedMs;
    }

    /// <summary>Gives the vehicle that is free first its next strip. The number of the vehicle decides a tie, as it does for events.</summary>
    private void HandOut()
    {
        var next = 0;
        for (var i = 1; i < _workers.Count; i++)
            if ((_workers[i].FreeMs, _workers[i].Pass.Vehicle).CompareTo((_workers[next].FreeMs, _workers[next].Pass.Vehicle)) < 0) next = i;

        var (pass, at, freeMs) = _workers[next];
        var strip = _unclaimed.Claim(pass.Implements.Settings, at);
        var readyMs = strip is null || _before is null ? freeMs : _before.ReadyMs(strip.Area.AcrossTo);
        if (strip is not null && readyMs is { } ready)
        {
            var endMs = Math.Max(freeMs, ready) + pass.TurnTo(strip, at).DurationMs + strip.DurationMs;
            _claimed.Add(new Claimed(strip.Area.AcrossFrom, endMs));
            _workers[next] = new Worker(pass, strip.End, endMs);
            return;
        }
        if (strip is not null) _claimed.Add(new Claimed(strip.Area.AcrossFrom, null));
        _workers.RemoveAt(next);
    }
}
