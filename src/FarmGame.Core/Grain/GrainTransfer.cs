namespace FarmGame.Core.Grain;

/// <summary>
/// Grain flowing from one container to another at a constant rate, until one is empty or the other full (03, Machines
/// handing over). Both are behind until <see cref="BringUpToDate"/> is called, like the ground under work.
/// </summary>
public sealed class GrainTransfer
{
    private readonly GrainContainer _from;
    private readonly GrainContainer _to;
    private readonly long _gramsPerSecond;
    private readonly long _startMs;
    private readonly long _totalGrams;
    private long _movedGrams;

    internal GrainTransfer(GrainContainer from, GrainContainer to, long gramsPerSecond, long startMs)
    {
        (_from, _to, _gramsPerSecond, _startMs) = (from, to, gramsPerSecond, startMs);
        _totalGrams = Math.Min(from.Grams, to.RoomGrams);
    }

    /// <summary>The same one between copies of its containers.</summary>
    internal GrainTransfer(GrainTransfer other, GrainContainer from, GrainContainer to)
    {
        (_from, _to, _gramsPerSecond, _startMs) = (from, to, other._gramsPerSecond, other._startMs);
        (_totalGrams, _movedGrams) = (other._totalGrams, other._movedGrams);
    }

    /// <summary>When it is over.</summary>
    public long EndMs => _startMs + (_totalGrams * 1000 + _gramsPerSecond - 1) / _gramsPerSecond;

    internal void BringUpToDate(long nowMs)
    {
        // Worked out from the start each time, so it doesn't matter how often this is called.
        var moved = Math.Min(_totalGrams, (nowMs - _startMs) * _gramsPerSecond / 1000);
        _from.Take(moved - _movedGrams);
        _to.Add(moved - _movedGrams);
        _movedGrams = moved;
    }
}
