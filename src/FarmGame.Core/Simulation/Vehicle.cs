using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>A vehicle's place in the config's list, counted from 1.</summary>
public readonly record struct VehicleId(int Value) : IComparable<VehicleId>
{
    public int CompareTo(VehicleId other) => Value.CompareTo(other.Value);
    public override string ToString() => $"vehicle {Value}";
}

/// <summary>
/// A vehicle with its implement and its queue of steps (07, Queue and jobs). It does the first step in the queue and
/// takes it out when it is done. It never does anything it isn't told to, except leave a field it has nothing to do on.
/// </summary>
public sealed class Vehicle : IEventHandler
{
    private readonly FarmSimulation _farm;
    private readonly List<VehicleStep> _steps = [];
    private readonly DrivingSpeeds _speeds;
    private readonly VehiclePose _parking;

    // Where it stands or last stood. While it drives or works, the activity says where it is.
    private VehiclePose _pose;
    private Place _place;
    private Implement? _attached;

    internal Vehicle(FarmSimulation farm, VehicleId id, string name, Implement? builtIn, DrivingSpeeds speeds, VehiclePose parking, Place yard)
    {
        _farm = farm;
        Id = id;
        Name = name;
        BuiltIn = builtIn;
        _speeds = speeds;
        _parking = _pose = parking;
        _place = yard;
        Activity = new Standing(0, null, null);
    }

    internal Vehicle(Vehicle other, FarmSimulation farm)
        : this(farm, other.Id, other.Name, other.BuiltIn, other._speeds, other._parking, other._place)
    {
        _attached = other._attached;
        _steps.AddRange(other._steps);
        _pose = other._pose;
        Activity = other.Activity switch
        {
            Driving { Job: { } job } driving => driving with { Job = farm.Field(job.Field.Pixels.Field.Id)!.Job },
            Working working => working with { Job = farm.Field(working.Job.Field.Pixels.Field.Id)!.Job! },
            var same => same,
        };
        if (other._farm.Events.NextMs(other) is { } nextMs) _farm.Events.Schedule(nextMs, this);
    }

    public VehicleId Id { get; }

    public string Name { get; }

    /// <summary>What a vehicle that can't attach implements works with, like a combine; null for a tractor.</summary>
    public Implement? BuiltIn { get; }

    /// <summary>What it can work with now, if anything.</summary>
    public Implement? Implement => BuiltIn ?? _attached;

    /// <summary>What it is to do, in order. The first is under way.</summary>
    public IReadOnlyList<VehicleStep> Steps => _steps;

    public Activity Activity { get; private set; }

    EventOrder IEventHandler.Order => new(EventPhase.Vehicles, Id.Value);

    public override string ToString() => Name;

    /// <summary>Where the vehicle is at <paramref name="nowMs"/>, the simulation's current time.</summary>
    public VehiclePose PoseAt(long nowMs) => Activity switch
    {
        Driving driving => driving.Route.PoseAt(nowMs - driving.StartMs),
        Working working => working.Job.Plan.PoseAt(nowMs - working.StartMs),
        _ => _pose,
    };

    internal void Add(VehicleStep step) => ChangeSteps(() => _steps.Add(step));

    /// <summary>Takes a step out, and puts it back at a new position if one is given.</summary>
    internal void Move(VehicleStep step, int? position) => ChangeSteps(() =>
    {
        _steps.Remove(step);
        if (position is { } at) _steps.Insert(at, step);
    });

    /// <summary>It has arrived, finished a swath, or may find that what it waits for is over.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        switch (Activity)
        {
            case Driving driving:
                Stop(nowMs);
                if (driving.Job is { } claimed)
                {
                    claimed.Start(nowMs);
                    Begin(new Working(nowMs, driving.Step!, claimed), claimed.SwathEndMs);
                }
                else Arrive(driving.Step, nowMs);
                break;
            case Working { Job: var job }:
                job.BringUpToDate(nowMs);
                if (!job.IsDone)
                {
                    _farm.Events.Schedule(job.SwathEndMs, this);
                    break;
                }
                Stop(nowMs);
                job.Field.Release(nowMs);
                FinishStep(nowMs);
                break;
            case Standing standing:
                Arrive(standing.Step, nowMs);
                break;
        }
    }

    internal IEnumerable<long> StateToHash()
    {
        var pose = PoseAt(_farm.NowMs);
        yield return Id.Value;
        yield return Activity switch { Standing => 0, Driving => 1, Working => 2, _ => throw new InvalidOperationException($"Unknown activity {Activity}.") };
        yield return Activity.StartMs;
        yield return _farm.Events.NextMs(this) ?? -1;
        yield return BitConverter.DoubleToInt64Bits(pose.XPx);
        yield return BitConverter.DoubleToInt64Bits(pose.YPx);
        yield return IndexOf(_attached?.Id);
        foreach (var step in _steps)
        {
            yield return step.Id.Value;
            var (kind, about) = step switch
            {
                WorkField work => (1 + (int)work.Kind, work.Field.Value),
                AttachImplement attach => (-1, IndexOf(attach.Implement)),
                DetachImplement => (-2, 0),
                DriveToFarmyard => (-3, 0),
                _ => throw new InvalidOperationException($"Unknown step {step.GetType().Name}."),
            };
            yield return kind;
            yield return about;
        }

        int IndexOf(ImplementId? id) => _farm.Implements.TakeWhile(i => i.Implement.Id != id).Count();
    }

    /// <summary>Changes the queue. If another step is first after that, what is under way is broken off for it.</summary>
    private void ChangeSteps(Action change)
    {
        change();
        if (Activity.Step?.Id == _steps.FirstOrDefault()?.Id) return;
        var nowMs = _farm.NowMs;
        var job = Activity switch { Driving driving => driving.Job, Working working => working.Job, _ => null };
        Stop(nowMs);
        job?.Field.Release(nowMs);
        StartFirstStep(nowMs);
    }

    private void FinishStep(long nowMs)
    {
        _steps.RemoveAt(0);
        StartFirstStep(nowMs);
    }

    private void StartFirstStep(long nowMs)
    {
        switch (_steps.FirstOrDefault())
        {
            case WorkField work when Implement?.Kind != work.Kind:
                DriveOrArrive(work, _farm.Routes(nowMs).ToRoad(_pose, _place, _speeds), nowMs);
                break;
            case WorkField work:
                if (TryDriveToWork(work, nowMs)) return;
                DriveOrArrive(work, _farm.Routes(nowMs).ToEntrance(_pose, _place, _speeds, work.Field), nowMs);
                break;
            case DriveToFarmyard step:
                DriveToYard(step, _parking, nowMs);
                break;
            case AttachImplement step when _attached?.Id != step.Implement:
                DriveToYard(step, _farm.Implement(step.Implement)!.Parking, nowMs);
                break;
            case DetachImplement step when _attached is not null:
                DriveToYard(step, _farm.Implement(_attached.Id)!.Parking, nowMs);
                break;
            case AttachImplement or DetachImplement:
                FinishStep(nowMs);
                break;
            case null:
                DriveOrArrive(null, _farm.Routes(nowMs).ToRoad(_pose, _place, _speeds), nowMs);
                break;
            case var other:
                throw new InvalidOperationException($"Unknown step {other.GetType().Name}.");
        }
    }

    private void DriveToYard(VehicleStep step, VehiclePose spot, long nowMs) =>
        DriveOrArrive(step, _farm.Routes(nowMs).ToFarmyard(_pose, _place, _speeds, spot.XPx, spot.YPx), nowMs);

    private void DriveOrArrive(VehicleStep? step, Route route, long nowMs)
    {
        if (route.DurationMs > 0) Drive(step, route, null, nowMs);
        else Arrive(step, nowMs);
    }

    /// <summary>It is where the step needs it: does the step if it can, otherwise waits there.</summary>
    private void Arrive(VehicleStep? step, long nowMs)
    {
        switch (step)
        {
            case DriveToFarmyard:
                FinishStep(nowMs);
                break;
            case AttachImplement attach when _farm.HolderOf(attach.Implement) is not null:
                Stand(step, WaitReason.ImplementInUse, nowMs);
                break;
            case AttachImplement attach:
                ChangeImplement(_farm.Implement(attach.Implement)!.Implement);
                FinishStep(nowMs);
                break;
            case DetachImplement:
                ChangeImplement(null);
                FinishStep(nowMs);
                break;
            case WorkField work when Implement?.Kind != work.Kind:
                Stand(step, WaitReason.WrongImplement, nowMs);
                break;
            case WorkField work:
                if (!TryDriveToWork(work, nowMs)) Stand(step, WaitReason.FieldNotReady, nowMs);
                break;
            case null:
                Stand(null, null, nowMs);
                break;
            default:
                throw new InvalidOperationException($"Unknown step {step.GetType().Name}.");
        }
    }

    /// <summary>The implement attached until now is back in its place, for others to attach.</summary>
    private void ChangeImplement(Implement? implement)
    {
        var old = _attached;
        _attached = implement;
        if (old is not null) _farm.WakeVehiclesWaitingFor(step => step is AttachImplement attach && attach.Implement == old.Id);
    }

    /// <summary>Claims the field and sets off for where the pass starts. False if the field isn't ready.</summary>
    private bool TryDriveToWork(WorkField work, long nowMs)
    {
        if (_farm.Field(work.Field)!.TryClaim(Id, Implement!) is not { } job) return false;
        var start = job.Plan.PoseAt(0);
        Drive(work, _farm.Routes(nowMs).ToField(_pose, _place, _speeds, work.Field, start.XPx, start.YPx), job, nowMs);
        return true;
    }

    private void Drive(VehicleStep? step, Route route, FieldJob? job, long nowMs) =>
        Begin(new Driving(nowMs, step, route, job), nowMs + route.DurationMs);

    private void Stand(VehicleStep? step, WaitReason? reason, long nowMs)
    {
        // Still waiting for the same thing.
        if (Activity is Standing standing && standing.Step == step && standing.Reason == reason) return;
        Begin(new Standing(nowMs, step, reason), null);
    }

    private void Begin(Activity activity, long? nextEventMs)
    {
        Activity = activity;
        if (nextEventMs is { } ms) _farm.Events.Schedule(ms, this);
        else _farm.Events.Cancel(this);
        _farm.ActivityBegan?.Invoke(this);
    }

    /// <summary>Remembers where the vehicle is now, so that something else can start from there.</summary>
    private void Stop(long nowMs)
    {
        var pose = PoseAt(nowMs) with { IsWorking = false };
        _place = Activity switch
        {
            Driving driving => nowMs < driving.EndMs ? driving.Route.PlaceAt(nowMs - driving.StartMs, _farm.TravelGraph) : driving.Route.End,
            Working working => _farm.TravelGraph.NearestGround(working.Job.Field.Pixels.Field.Id, pose.XPx, pose.YPx),
            _ => _place,
        };
        _pose = pose;
        _farm.Events.Cancel(this);
    }
}
