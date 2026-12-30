namespace FarmGame.Core.Grain;

/// <summary>All there is to know about a transfer, apart from its containers.</summary>
internal sealed record GrainTransferState(long GramsPerSecond, long PlannedMs, long EndMs, long TotalGrams, long MovedGrams);

/// <summary>
/// Grain flowing from one container to another at a constant rate (03, Machines working together). How much and until
/// when is planned by <see cref="PlanInto"/>, again whenever something changes. Both containers are behind until
/// <see cref="BringUpToDate"/> is called, like the ground under work.
/// </summary>
public sealed class GrainTransfer
{
    private readonly GrainContainer _from;
    private readonly GrainContainer _to;
    private readonly long _gramsPerSecond;

    /// <summary>When the plan was made. What was moved before that isn't in it.</summary>
    private long _plannedMs;

    private long _totalGrams;
    private long _movedGrams;

    internal GrainTransfer(GrainContainer from, GrainContainer to, long gramsPerSecond, long nowMs) =>
        (_from, _to, _gramsPerSecond, _plannedMs, EndMs) = (from, to, gramsPerSecond, nowMs, nowMs);

    /// <exception cref="InvalidDataException">The state isn't possible between these containers.</exception>
    internal GrainTransfer(GrainTransferState state, GrainContainer from, GrainContainer to)
        : this(from, to, state.GramsPerSecond, state.PlannedMs)
    {
        (_totalGrams, _movedGrams, EndMs) = (state.TotalGrams, state.MovedGrams, state.EndMs);
        if (_gramsPerSecond <= 0 || EndMs < _plannedMs || _movedGrams < 0 || _movedGrams > _totalGrams) throw new InvalidDataException("A transfer of grain isn't possible.");
        if (GramsLeft > from.Grams || GramsLeft > to.RoomGrams) throw new InvalidDataException("There is more grain to move than there is, or than there is room for.");
    }

    internal GrainTransferState ToState() => new(_gramsPerSecond, _plannedMs, EndMs, _totalGrams, _movedGrams);

    /// <summary>What it still has to move.</summary>
    internal long GramsLeft => _totalGrams - _movedGrams;

    /// <summary>When it is over: what it comes from is empty, or what it goes to is full.</summary>
    public long EndMs { get; private set; }

    /// <summary>Plans all the transfers that go into one container now. Together they never bring more than fits.</summary>
    /// <param name="transfers">In a fixed order.</param>
    internal static void PlanInto(GrainContainer to, IReadOnlyList<GrainTransfer> transfers, long nowMs)
    {
        foreach (var transfer in transfers) transfer.Restart(nowMs);
        foreach (var transfer in transfers) transfer.Plan(transfer._from.Grams, MsFor(transfer._from.Grams, transfer._gramsPerSecond));
        if (to.CapacityGrams is null || transfers.Count == 0) return;

        var fullAfterMs = MsFor(to.RoomGrams, transfers.Sum(t => t._gramsPerSecond));
        var roomGrams = to.RoomGrams;
        foreach (var transfer in transfers)
        {
            if (transfer.EndMs - nowMs > fullAfterMs) transfer.Plan(fullAfterMs * transfer._gramsPerSecond / 1000, fullAfterMs);
            transfer._totalGrams = Math.Min(transfer._totalGrams, roomGrams);
            roomGrams -= transfer._totalGrams;
        }
        // The last grams, lost to rounding, so that it is really full then.
        foreach (var transfer in transfers)
        {
            if (roomGrams <= 0 || transfer.EndMs - nowMs != fullAfterMs) continue;
            var more = Math.Min(roomGrams, transfer._from.Grams - transfer._totalGrams);
            transfer._totalGrams += more;
            roomGrams -= more;
        }
    }

    internal void BringUpToDate(long nowMs)
    {
        // Worked out from the start of the plan each time, so it doesn't matter how often this is called.
        var moved = nowMs >= EndMs ? _totalGrams : Math.Min(_totalGrams, (nowMs - _plannedMs) * _gramsPerSecond / 1000);
        _from.Take(moved - _movedGrams);
        _to.Add(moved - _movedGrams);
        _movedGrams = moved;
    }

    /// <summary>Ends the plan with what has been moved by now. Nothing more is moved until there is a new one.</summary>
    internal void Restart(long nowMs)
    {
        BringUpToDate(nowMs);
        (_plannedMs, _totalGrams, _movedGrams, EndMs) = (nowMs, 0, 0, nowMs);
    }

    private void Plan(long totalGrams, long durationMs) => (_totalGrams, EndMs) = (totalGrams, _plannedMs + durationMs);

    private static long MsFor(long grams, long gramsPerSecond) => (grams * 1000 + gramsPerSecond - 1) / gramsPerSecond;
}
