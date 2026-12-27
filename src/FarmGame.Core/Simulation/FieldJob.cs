using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>
/// A vehicle's claim on a field and the pass it makes over the ground its implement can work. Breaking it off leaves
/// the rest of the ground as it was, for a later job.
/// </summary>
public sealed class FieldJob
{
    private readonly GroundLayer _ground;
    private int _nextPiece;

    internal FieldJob(FarmField field, VehicleId vehicle, Implement implement, FieldPassPlan plan, GroundLayer ground)
    {
        Field = field;
        Vehicle = vehicle;
        Implement = implement;
        Plan = plan;
        _ground = ground;
    }

    internal FieldJob(FieldJob other, FarmField field, GroundLayer ground)
        : this(field, other.Vehicle, other.Implement, other.Plan, ground) => (StartMs, _nextPiece) = (other.StartMs, other._nextPiece);

    public FarmField Field { get; }

    public VehicleId Vehicle { get; }

    public Implement Implement { get; }

    public FieldPassPlan Plan { get; }

    /// <summary>When the pass started, or null while the vehicle is on its way.</summary>
    public long? StartMs { get; private set; }

    internal int PiecesDone => _nextPiece;

    internal bool IsDone => _nextPiece == Plan.PieceCount;

    /// <summary>How much of the field's area is worked at <paramref name="nowMs"/>, from 0 to 1. Ground that was already worked before counts too.</summary>
    public double WorkedShareAt(long nowMs)
    {
        var left = Plan.AllCells.Length - (StartMs is { } start ? Plan.Cells(0, Plan.PiecesDoneAt(nowMs - start)).Length : 0);
        return 1 - (double)left / Field.Pixels.Pixels.PixelCount;
    }

    internal void Start(long nowMs) => StartMs = nowMs;

    /// <summary>When the swath under way is finished.</summary>
    internal long SwathEndMs => StartMs!.Value + Plan.SwathEndMs(_nextPiece);

    /// <summary>
    /// Applies the pieces the vehicle has finished by <paramref name="nowMs"/>. The ground under work is behind until
    /// this is called (03, Clock model).
    /// </summary>
    internal void BringUpToDate(long nowMs)
    {
        if (StartMs is not { } start) return;
        var done = Plan.PiecesDoneAt(nowMs - start);
        if (done == _nextPiece) return;
        _ground.Set(Plan.Cells(_nextPiece, done), Implement.Leaves);
        _nextPiece = done;
    }

    public override string ToString() => $"{Implement.Name} on {Field.Pixels.Field.Name}";
}
