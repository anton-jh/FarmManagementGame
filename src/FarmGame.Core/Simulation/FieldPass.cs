using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>One vehicle's work on a job: its way over the ground that is left, from setting off until it is done or broken off.</summary>
public sealed class FieldPass
{
    private readonly GroundLayer _ground;
    private int _nextPiece;

    internal FieldPass(FieldJob job, VehicleId vehicle, WorkingImplements implements, FieldPassPlan plan, WorkWarning? warning, GroundLayer ground)
    {
        Job = job;
        Vehicle = vehicle;
        Implements = implements;
        Plan = plan;
        Warning = warning;
        _ground = ground;
    }

    internal FieldPass(FieldPass other, FieldJob job, GroundLayer ground)
        : this(job, other.Vehicle, other.Implements, other.Plan, other.Warning, ground) => (StartMs, _nextPiece) = (other.StartMs, other._nextPiece);

    public FieldJob Job { get; }

    public VehicleId Vehicle { get; }

    public WorkingImplements Implements { get; }

    public FieldPassPlan Plan { get; }

    public WorkWarning? Warning { get; }

    /// <summary>When the work started, or null while the vehicle is on its way.</summary>
    public long? StartMs { get; private set; }

    internal int PiecesDone => _nextPiece;

    internal bool IsDone => _nextPiece == Plan.PieceCount;

    /// <summary>When the swath under way is finished.</summary>
    internal long SwathEndMs => StartMs!.Value + Plan.SwathEndMs(_nextPiece);

    /// <summary>The pixels worked so far, as indexes into <see cref="GroundLayer.Cells"/>.</summary>
    internal ReadOnlySpan<int> WorkedCells => Plan.Cells(0, _nextPiece);

    /// <summary>How many pixels are worked at <paramref name="nowMs"/>.</summary>
    internal int WorkedPixelsAt(long nowMs) => StartMs is { } start ? Plan.Cells(0, Plan.PiecesDoneAt(nowMs - start)).Length : 0;

    internal void Start(long nowMs) => StartMs = nowMs;

    /// <summary>
    /// Applies the pieces the vehicle has finished by <paramref name="nowMs"/>. The ground under work is behind until
    /// this is called (03, Clock model). Returns whether any ground was worked.
    /// </summary>
    internal bool BringUpToDate(long nowMs)
    {
        if (StartMs is not { } start) return false;
        var done = Plan.PiecesDoneAt(nowMs - start);
        if (done == _nextPiece) return false;
        _ground.Change(Plan.Cells(_nextPiece, done), Implements.Leaves);
        _nextPiece = done;
        return true;
    }
}
