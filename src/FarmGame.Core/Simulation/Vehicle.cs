using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>A vehicle's place in the config's list, counted from 1.</summary>
public readonly record struct VehicleId(int Value) : IComparable<VehicleId>
{
    public int CompareTo(VehicleId other) => Value.CompareTo(other.Value);
    public override string ToString() => $"vehicle {Value}";
}

/// <summary>
/// A vehicle with its implements and its queue of steps (07, Queue and jobs). It does the first step in the queue and
/// takes it out when it is done. It never does anything it isn't told to, except leave a field it has nothing to do on.
/// </summary>
public sealed class Vehicle : IEventHandler
{
    private readonly FarmSimulation _farm;
    private readonly List<VehicleStep> _steps = [];
    private readonly DrivingSpeeds _speeds;
    private readonly VehiclePose _parking;
    private readonly VehicleTank? _tank;

    // Where it stands or last stood. While it drives or works, the activity says where it is.
    private VehiclePose _pose;
    private Place _place;

    internal Vehicle(FarmSimulation farm, VehicleId id, string name, VehicleKind kind, MountedImplements mounted, DrivingSpeeds speeds, VehiclePose parking, Place yard, VehicleTank? tank)
    {
        _farm = farm;
        Id = id;
        Name = name;
        Kind = kind;
        Mounted = mounted;
        _speeds = speeds;
        _parking = _pose = parking;
        _place = yard;
        _tank = tank;
        FieldWork = new FieldWorker(this, farm);
        Activity = new Standing(0, null, null);
    }

    internal Vehicle(Vehicle other, FarmSimulation farm)
        : this(farm, other.Id, other.Name, other.Kind, other.Mounted, other._speeds, other._parking, other._place, other._tank is { } tank ? tank with { Grain = new GrainContainer(tank.Grain) } : null)
    {
        _steps.AddRange(other._steps);
        _pose = other._pose;
        Activity = other.Activity switch
        {
            Emptying emptying => emptying with { Transfer = new GrainTransfer(emptying.Transfer, Tank!, farm.FarmyardGrain) },
            { Pass: { } pass } => other.Activity with { Pass = Own(pass) },
            _ => other.Activity,
        };
        if (other._farm.Events.NextMs(other) is { } nextMs) _farm.Events.Schedule(nextMs, this);
    }

    public VehicleId Id { get; }

    public string Name { get; }

    public VehicleKind Kind { get; }

    /// <summary>The implements attached now.</summary>
    public MountedImplements Mounted { get; private set; }

    /// <summary>Its own mounting points, from front to back.</summary>
    public IEnumerable<MountPoint> MountPoints => Mounted.Places.Where(p => p.Carrier is null).Select(p => p.Point);

    /// <summary>The grain in its own tank, or null if it has none.</summary>
    public GrainContainer? Tank => _tank?.Grain;

    internal FieldWorker FieldWork { get; }

    internal double FieldSpeedKmPerHour => _speeds.FieldKmPerHour;

    /// <summary>What it is to do, in order. The first is under way.</summary>
    public IReadOnlyList<VehicleStep> Steps => _steps;

    public Activity Activity { get; private set; }

    EventOrder IEventHandler.Order => new(EventPhase.Vehicles, Id.Value);

    public override string ToString() => Name;

    /// <summary>Where the vehicle is at <paramref name="nowMs"/>, the simulation's current time.</summary>
    public VehiclePose PoseAt(long nowMs) => Activity switch
    {
        Driving driving => driving.Route.PoseAt(nowMs - driving.StartMs),
        Working { Pass: { } pass } => pass.PoseAt(nowMs),
        _ => _pose,
    };

    /// <summary>What will be attached when it gets to the step in this place, as the queue is now.</summary>
    public MountedImplements MountedBefore(int place)
    {
        var mounted = Mounted;
        foreach (var step in _steps.Take(place))
        {
            if (step is DetachImplement detach) mounted = mounted.Without(detach.Implement);
            else if (step is AttachImplement attach && _farm.Implement(attach.Implement)!.Implement is var implement && mounted.PlacesFor(implement).Contains(attach.Place))
                mounted = mounted.With(implement, attach.Place);
        }
        return mounted;
    }

    internal void Add(VehicleStep step) => ChangeSteps(() => _steps.Add(step));

    internal void Remove(Predicate<VehicleStep> which) => ChangeSteps(() => _steps.RemoveAll(which));

    internal void Replace(VehicleStep step, VehicleStep by) => ChangeSteps(() => _steps[_steps.IndexOf(step)] = by);

    internal void Move(VehicleStep step, int position) => ChangeSteps(() =>
    {
        _steps.Remove(step);
        _steps.Insert(position, step);
    });

    /// <summary>It has arrived, finished a strip, or may find that what it waits for is over.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        switch (Activity)
        {
            case Driving { Pass: { } claimed, Step: WorkField work }:
                Stop(nowMs);
                FieldWork.StartStrip(work, claimed, nowMs);
                break;
            case Driving driving:
                Stop(nowMs);
                Arrive(driving.Step, nowMs);
                break;
            case { Pass: { } pass, Step: WorkField work }:
                FieldWork.GoOn(work, pass, nowMs);
                break;
            case Emptying:
                Stop(nowMs);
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
        yield return Activity switch { Standing => 0, Driving => 1, Working => 2, Emptying => 3, _ => throw new InvalidOperationException($"Unknown activity {Activity}.") };
        yield return Activity.StartMs;
        yield return _farm.Events.NextMs(this) ?? -1;
        yield return Tank?.Grams ?? -1;
        yield return BitConverter.DoubleToInt64Bits(pose.XPx);
        yield return BitConverter.DoubleToInt64Bits(pose.YPx);
        foreach (var value in Mounted.Items.SelectMany(i => Numbers(i.Implement.Id, i.Place))) yield return value;
        foreach (var step in _steps)
        {
            yield return step.Id.Value;
            IEnumerable<long> values = step switch
            {
                WorkField work => [1, work.Field.Value, work.Job.Value, .. work.SwitchedOff.Select(IndexOf)],
                AttachImplement attach => [2, .. Numbers(attach.Implement, attach.Place)],
                DetachImplement detach => [3, IndexOf(detach.Implement)],
                DriveToFarmyard => [4],
                WaitUntil wait => [5, wait.UntilMs],
                WaitForJob wait => [6, wait.Field.Value, wait.Job.Value],
                EmptyAtFarmyard => [7],
                _ => throw new InvalidOperationException($"Unknown step {step.GetType().Name}."),
            };
            foreach (var value in values) yield return value;
        }

        long IndexOf(ImplementId id) => _farm.Implements.TakeWhile(i => i.Implement.Id != id).Count();
        IEnumerable<long> Numbers(ImplementId id, MountPlace place) => [IndexOf(id), (long)place.Point, place.Carrier is { } carrier ? IndexOf(carrier) : -1];
    }

    /// <summary>Changes the queue. If another step is first after that, or the first has changed, what is under way is broken off for it.</summary>
    private void ChangeSteps(Action change)
    {
        change();
        var nowMs = _farm.NowMs;
        var mustChange = Activity.Step != _steps.FirstOrDefault();
        if (mustChange)
        {
            Stop(nowMs);
            if (Activity.Pass is { } pass) pass.Job.Field.Release(pass, nowMs);
        }
        _farm.RemoveUnusedJobs();
        if (!mustChange) return;
        StartFirstStep(nowMs);
    }

    internal void FinishStep(long nowMs)
    {
        _steps.RemoveAt(0);
        StartFirstStep(nowMs);
    }

    private void StartFirstStep(long nowMs)
    {
        switch (_steps.FirstOrDefault())
        {
            case WorkField work:
                FieldWork.Begin(work, nowMs);
                break;
            case EmptyAtFarmyard when Tank is not { Grams: > 0 }:
                FinishStep(nowMs);
                break;
            case EmptyAtFarmyard step:
                DriveToYard(step, _farm.BinSite, nowMs);
                break;
            case DriveToFarmyard step:
                DriveToYard(step, _parking, nowMs);
                break;
            case AttachImplement step when Mounted.At(step.Place)?.Implement.Id == step.Implement:
            case DetachImplement other when !Mounted.Has(other.Implement):
                FinishStep(nowMs);
                break;
            case AttachImplement step:
                DriveToYard(step, _farm.Implement(step.Implement)!.Parking, nowMs);
                break;
            case DetachImplement step:
                DriveToYard(step, _farm.Implement(step.Implement)!.Parking, nowMs);
                break;
            case var step:
                Arrive(step, nowMs);
                break;
        }
    }

    private void DriveToYard(VehicleStep step, VehiclePose spot, long nowMs) =>
        DriveOrArrive(step, _farm.Routes(nowMs).ToFarmyard(_pose, _place, _speeds, spot.XPx, spot.YPx), nowMs);

    internal void DriveToEntrance(VehicleStep step, FieldId field, long nowMs) =>
        DriveOrArrive(step, _farm.Routes(nowMs).ToEntrance(_pose, _place, _speeds, field), nowMs);

    internal Route RouteToStrip(FieldId field, Strip strip, long nowMs) =>
        _farm.Routes(nowMs).ToField(_pose, _place, _speeds, field, strip.Start.XPx, strip.Start.YPx);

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
            case AttachImplement attach when _farm.HolderOf(attach.Implement) is { } holder && holder != this:
                Stand(step, WaitReason.ImplementInUse, nowMs);
                break;
            case AttachImplement attach when _farm.Implement(attach.Implement)!.Implement is var implement:
                if (!Mounted.PlacesFor(implement).Contains(attach.Place))
                {
                    Stand(step, WaitReason.NoMountingPoint, nowMs);
                    break;
                }
                Change(Mounted.With(implement, attach.Place));
                FinishStep(nowMs);
                break;
            case DetachImplement detach:
                Change(Mounted.Without(detach.Implement));
                FinishStep(nowMs);
                break;
            case WaitUntil until when nowMs >= until.UntilMs:
            case WaitForJob other when _farm.Field(other.Field)!.Job(other.Job) is null:
                FinishStep(nowMs);
                break;
            case WorkField work:
                FieldWork.Arrive(work, nowMs);
                break;
            case EmptyAtFarmyard:
                var transfer = new GrainTransfer(Tank!, _farm.FarmyardGrain, _tank!.UnloadGramsPerSecond, nowMs);
                Begin(new Emptying(nowMs, step, transfer), transfer.EndMs);
                break;
            case WaitUntil:
                StandOffField(step, WaitReason.NotTimeYet, nowMs);
                break;
            case WaitForJob:
                StandOffField(step, WaitReason.JobNotDone, nowMs);
                break;
            case null:
                StandOffField(null, null, nowMs);
                break;
            default:
                throw new InvalidOperationException($"Unknown step {step.GetType().Name}.");
        }
    }

    /// <summary>What isn't attached any more is back in its spot, for others to attach.</summary>
    private void Change(MountedImplements mounted)
    {
        var old = Mounted;
        Mounted = mounted;
        _farm.WakeVehiclesWaitingFor((_, step) => step is AttachImplement attach && old.Has(attach.Implement) && !mounted.Has(attach.Implement));
    }

    internal bool IsOn(FieldId field) =>
        _place is GroundPlace ground && _farm.TravelGraph.Cells[_farm.TravelGraph.CellAt(ground.X, ground.Y)].Field == _farm.TravelGraph.FieldIndex(field);

    internal void Drive(VehicleStep? step, Route route, FieldPass? pass, long nowMs) =>
        Begin(new Driving(nowMs, step, route, pass), nowMs + route.DurationMs);

    /// <summary>Waits by the road, driving there first if it is on a field.</summary>
    internal void StandOffField(VehicleStep? step, WaitReason? reason, long nowMs)
    {
        var route = _farm.Routes(nowMs).ToRoad(_pose, _place, _speeds);
        if (route.DurationMs > 0) Drive(step, route, null, nowMs);
        else Stand(step, reason, nowMs);
    }

    /// <param name="pass">Its work on a field, if it waits there to go on with it.</param>
    internal void Stand(VehicleStep? step, WaitReason? reason, long nowMs, FieldPass? pass = null)
    {
        // Still waiting for the same thing.
        if (Activity is Standing standing && standing.Step == step && standing.Reason == reason) return;
        Begin(new Standing(nowMs, step, reason, pass), (step as WaitUntil)?.UntilMs);
    }

    /// <summary>What a pass of the simulation this one was copied from is here.</summary>
    private FieldPass Own(FieldPass pass) => _farm.Field(pass.Job.Field.Pixels.Field.Id)!.Passes.First(p => p.Vehicle == Id);

    internal void Begin(Activity activity, long? nextEventMs)
    {
        Activity = activity;
        if (nextEventMs is { } ms) _farm.Events.Schedule(ms, this);
        else _farm.Events.Cancel(this);
        _farm.ActivityBegan?.Invoke(this);
    }

    /// <summary>Remembers where the vehicle is now, so that something else can start from there.</summary>
    internal void Stop(long nowMs)
    {
        var pose = PoseAt(nowMs) with { IsWorking = false };
        _place = Activity switch
        {
            Driving driving => nowMs < driving.EndMs ? driving.Route.PlaceAt(nowMs - driving.StartMs, _farm.TravelGraph) : driving.Route.End,
            Working { Pass: { } pass } => _farm.TravelGraph.NearestGround(pass.Job.Field.Pixels.Field.Id, pose.XPx, pose.YPx),
            _ => _place,
        };
        _pose = pose;
        (Activity as Emptying)?.Transfer.BringUpToDate(nowMs);
        _farm.Events.Cancel(this);
    }
}

/// <summary>A vehicle's own tank and how fast it empties it.</summary>
internal sealed record VehicleTank(GrainContainer Grain, long UnloadGramsPerSecond);
