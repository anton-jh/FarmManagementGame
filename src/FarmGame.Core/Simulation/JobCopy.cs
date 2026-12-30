using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>A step in a vehicle's queue.</summary>
public readonly record struct QueuedStep(Vehicle Vehicle, VehicleStep Step);

/// <summary>Work that a vehicle will do with other implements than on the first field, or support it will have no trailer for.</summary>
/// <param name="Job">The job on the first field.</param>
/// <param name="Before">What it does the step with there: working implements from front to back, or trailers.</param>
/// <param name="After">What it will have by the time it gets to the copy.</param>
public sealed record CopyDifference(Vehicle Vehicle, FieldJob Job, ValueList<ImplementId> Before, ValueList<ImplementId> After);

/// <summary>
/// What copying the jobs of a field to another one comes to (07, Copying jobs), as things are now. Made anew each time
/// it is needed.
/// </summary>
public sealed class JobCopy
{
    private readonly FarmSimulation _farm;
    private readonly FarmField _from;
    private readonly FarmField _to;
    private readonly List<FieldJob> _jobs;
    private readonly List<QueuedStep> _steps = [];
    private readonly List<QueuedStep> _leftOut = [];
    private readonly List<CopyDifference> _differences = [];

    public JobCopy(FarmSimulation farm, FarmField from, FarmField to)
    {
        (_farm, _from, _to) = (farm, from, to);
        _jobs = JobsToCopy(farm, from).ToList();
        foreach (var vehicle in farm.Vehicles)
            for (var place = 0; place < vehicle.Steps.Count; place++) Add(vehicle, place);
    }

    /// <summary>The jobs of the first field that are copied, in order.</summary>
    public IReadOnlyList<FieldJob> Jobs => _jobs;

    /// <summary>What belongs to a spot on the first field and has no place on the other.</summary>
    public IReadOnlyList<QueuedStep> LeftOut => _leftOut;

    public IReadOnlyList<CopyDifference> Differences => _differences;

    /// <summary>Why it can't be done, or null if it can.</summary>
    public string? Problem =>
        _from == _to ? "The jobs are on this field already."
        : !_farm.TravelGraph.HasGround(_to.Pixels.Field.Id) ? "No vehicle can drive on this field."
        : _jobs.Count == 0 ? $"No vehicle has work on {_from}."
        : null;

    /// <summary>Whether a field has any job to copy.</summary>
    public static bool IsPossibleFrom(FarmSimulation farm, FarmField field) => JobsToCopy(farm, field).Any();

    /// <summary>Those that somebody is to work on. Nobody would do the others on the other field either.</summary>
    private static IEnumerable<FieldJob> JobsToCopy(FarmSimulation farm, FarmField field) => field.Jobs.Where(farm.IsQueued);

    /// <summary>Adds the jobs and the steps. Only without a <see cref="Problem"/>.</summary>
    internal void Give(CopyStart start)
    {
        if (start == CopyStart.Replace)
            foreach (var job in _to.Jobs.ToList()) _farm.Remove(job);

        var copies = new Dictionary<JobId, JobId>();
        foreach (var job in _jobs)
        {
            var id = _farm.NextJob();
            _to.AddJob(id, copies.Count > 0 ? job.Start : start == CopyStart.Following ? JobStart.Following : JobStart.AfterEarlier);
            copies.Add(job.Id, id);
        }
        foreach (var (vehicle, step) in _steps) vehicle.Add([CopyOf(step, copies)], QueuePlace.End);
    }

    private VehicleStep CopyOf(VehicleStep step, Dictionary<JobId, JobId> copies)
    {
        var (id, field) = (_farm.NextStep(), _to.Pixels.Field.Id);
        return step switch
        {
            WorkField work => new WorkField(id, field, copies[work.Job], work.SwitchedOff),
            SupportJob support => new SupportJob(id, field, copies[support.Job]),
            WaitForJob wait => new WaitForJob(id, field, copies[wait.Job]),
            _ => throw new ArgumentException($"{step.GetType().Name} can't be copied.", nameof(step)),
        };
    }

    private void Add(Vehicle vehicle, int place)
    {
        var step = vehicle.Steps[place];
        switch (step)
        {
            case WorkField work when JobOf(work.Job) is { } job:
                _steps.Add(new QueuedStep(vehicle, step));
                Compare(vehicle, job, work.PlannedWith ?? Working(vehicle.MountedBefore(place)), Working(vehicle.MountedBefore(QueuePlace.End)), work.SwitchedOff);
                break;
            case SupportJob support when JobOf(support.Job) is { } job:
                _steps.Add(new QueuedStep(vehicle, step));
                // Any trailer will do.
                if (Trailers(vehicle.MountedBefore(QueuePlace.End)) is { Count: 0 } none) Compare(vehicle, job, Trailers(vehicle.MountedBefore(place)), none, []);
                break;
            case WaitForJob wait when JobOf(wait.Job) is not null:
                _steps.Add(new QueuedStep(vehicle, step));
                break;
            case LeaveImplement { Field: var field } when field == _from.Pixels.Field.Id:
            case DriveToSpot { Field: var spotField } when spotField == _from.Pixels.Field.Id:
            case WaitForTrailer { Field: var waitField } when waitField == _from.Pixels.Field.Id:
                _leftOut.Add(new QueuedStep(vehicle, step));
                break;
        }
    }

    private void Compare(Vehicle vehicle, FieldJob job, ValueList<ImplementId> before, ValueList<ImplementId> after, ValueList<ImplementId> switchedOff)
    {
        var (used, willUse) = (On(before), On(after));
        if (used != willUse) _differences.Add(new CopyDifference(vehicle, job, used, willUse));

        ValueList<ImplementId> On(ValueList<ImplementId> implements) => implements.Where(i => !switchedOff.Contains(i)).ToValueList();
    }

    private FieldJob? JobOf(JobId id) => _jobs.Find(j => j.Id == id);

    private static ValueList<ImplementId> Working(MountedImplements mounted) => mounted.Items.Where(i => i.Implement.Work is not null).Select(i => i.Implement.Id).ToValueList();

    private static ValueList<ImplementId> Trailers(MountedImplements mounted) => mounted.Items.Where(i => i.Implement.Tank is not null).Select(i => i.Implement.Id).ToValueList();
}
