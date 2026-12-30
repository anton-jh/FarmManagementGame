using System.Text.Json.Serialization;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Serialization;

namespace FarmGame.Core.Simulation;

/// <summary>Jobs are numbered in the order they are added, across all fields.</summary>
[JsonConverter(typeof(JobIdJsonConverter))]
public readonly record struct JobId(int Value);

internal sealed class JobIdJsonConverter() : NumberJsonConverter<JobId>("a job", number => new JobId(number), id => id.Value);

/// <summary>When work on a job can start if there are jobs before it on the field.</summary>
public enum JobStart
{
    /// <summary>When the ones before it are done.</summary>
    AfterEarlier,

    /// <summary>Right away, on ground the job before it has finished (07, Following).</summary>
    Following,
}

/// <summary>All there is to know about a job, apart from what the vehicles on it have claimed.</summary>
internal sealed record FieldJobState(JobId Id, JobStart Start, int FinishedPixels, StripLedgerState Unclaimed);

/// <summary>One pass over a whole field, and how far it is (07, Queue and jobs). It outlives the vehicles that work on it.</summary>
public sealed class FieldJob
{
    private readonly StripLedger _unclaimed;
    private int _finishedPixels;

    internal FieldJob(JobId id, JobStart start, FarmField field, FieldLines lines)
        : this(id, start, field, new StripLedger(lines))
    {
    }

    /// <exception cref="InvalidDataException">The state isn't possible on this field.</exception>
    internal FieldJob(FieldJobState state, FarmField field, FieldLines lines)
        : this(state.Id, state.Start, field, new StripLedger(lines, state.Unclaimed)) => _finishedPixels = state.FinishedPixels;

    private FieldJob(JobId id, JobStart start, FarmField field, StripLedger unclaimed) => (Id, Start, Field, _unclaimed) = (id, start, field, unclaimed);

    internal FieldJobState ToState() => new(Id, Start, _finishedPixels, _unclaimed.ToState());

    /// <exception cref="InvalidDataException">Some of the field is in two places or none.</exception>
    internal void CheckGround()
    {
        var claimed = Field.Passes.Where(p => p.Job == this).Sum(p => p.ClaimedPixels);
        if (_finishedPixels < 0 || (long)_finishedPixels + _unclaimed.PixelCount + claimed != Field.PixelCount) throw new InvalidDataException($"The ground of job {Id.Value} doesn't add up to its field.");
    }

    public JobId Id { get; }

    /// <summary>Counts for whichever job is before it, also after jobs were moved or removed.</summary>
    public JobStart Start { get; }

    public FarmField Field { get; }

    /// <summary>Whether a vehicle that comes now would find ground to work.</summary>
    public bool HasGroundToClaim => _unclaimed.PixelCount > 0;

    /// <summary>Whether any of it is done or claimed.</summary>
    public bool IsStarted => _unclaimed.PixelCount < Field.PixelCount;

    internal bool IsDone => _finishedPixels == Field.PixelCount;

    /// <summary>How far across the field all of its ground is finished. A strip counts once the vehicle is at its end.</summary>
    internal long FinishedTo
    {
        get
        {
            var finishedTo = _unclaimed.FirstAcross;
            foreach (var pass in Field.Passes)
                if (pass.Job == this && !pass.IsStripFinished) finishedTo = Math.Min(finishedTo, pass.Claimed.AcrossFrom);
            return finishedTo;
        }
    }

    /// <summary>How much of the field the job has covered at <paramref name="nowMs"/>, from 0 to 1.</summary>
    public double WorkedShareAt(long nowMs)
    {
        var worked = _finishedPixels;
        foreach (var pass in Field.Passes)
            if (pass.Job == this) worked += pass.WorkedPixelsAt(nowMs);
        return (double)worked / Field.PixelCount;
    }

    /// <summary>Whether a vehicle of this width would get a strip.</summary>
    /// <param name="readyTo">How far across the ground may be claimed.</param>
    internal bool CanClaim(double widthMetres, long readyTo) => _unclaimed.ReachOfNext(widthMetres) <= readyTo;

    internal Strip? Claim(PassSettings settings, VehiclePose from, long readyTo) => _unclaimed.Claim(settings, from, readyTo);

    /// <summary>
    /// How far across the ground reaches that a vehicle needs once it has finished its strip, or null if there will be
    /// none. Vehicles that finish theirs before it claim before it.
    /// </summary>
    internal long? NextReachOf(FieldPass pass)
    {
        var unclaimed = new StripLedger(_unclaimed);
        foreach (var other in Field.Passes)
            if (other.Job == this && other != pass && (other.StripEndMs ?? long.MaxValue) < (pass.StripEndMs ?? long.MaxValue)) unclaimed.Skip(other.Implements.Settings.WidthMetres);
        return unclaimed.ReachOfNext(pass.Implements.Settings.WidthMetres);
    }

    /// <summary>When its ground will be finished if everything goes on as it does now.</summary>
    /// <param name="gapBehind">How far the job that follows it stays back.</param>
    /// <param name="before">The same for the job it follows, if any.</param>
    internal JobOutlook Outlook(long gapBehind, JobOutlook? before, long nowMs) => new(_unclaimed, Field.Passes.Where(p => p.Job == this), gapBehind, before, nowMs);

    /// <summary>Whether a point is on ground that nobody has claimed for the job.</summary>
    internal bool IsUnclaimed(double along, double across) => _unclaimed.Has(along, across);

    /// <summary>Takes over what a vehicle has done of a strip. The rest can be claimed again.</summary>
    internal void Close(Strip strip, int piecesDone)
    {
        _finishedPixels += strip.Cells(0, piecesDone).Length;
        _unclaimed.GiveBack(strip, piecesDone);
    }

    /// <summary>Counts how many of the pixels to claim have each cover, indexed by cover.</summary>
    /// <param name="readyTo">Ground further across isn't counted.</param>
    internal void CountCovers(GroundLayer ground, Span<int> counts, long readyTo) => _unclaimed.CountCovers(ground, counts, readyTo);

    internal IEnumerable<long> StateToHash() => [Id.Value, (long)Start, _finishedPixels, .. _unclaimed.StateToHash()];
}
