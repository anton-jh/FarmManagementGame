using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Serialization;

namespace FarmGame.Core.Simulation;

/// <summary>A vehicle's place among all that have come to the farm, counted from 1.</summary>
[JsonConverter(typeof(VehicleIdJsonConverter))]
public readonly record struct VehicleId(int Value) : IComparable<VehicleId>
{
    public int CompareTo(VehicleId other) => Value.CompareTo(other.Value);
    public override string ToString() => $"vehicle {Value}";
}

internal sealed class VehicleIdJsonConverter() : NumberJsonConverter<VehicleId>("a vehicle", number => new VehicleId(number), id => id.Value);

/// <summary>
/// A vehicle with its implements and its queue of steps (07, Queue and jobs). It does the first step in the queue and
/// takes it out when it is done. It never does anything it isn't told to, except leave a field it has nothing to do on.
/// </summary>
public sealed class Vehicle : IEventHandler
{
    private readonly FarmSimulation _farm;
    private readonly StepQueue _queue;
    private readonly DrivingSpeeds _speeds;
    private readonly VehicleTank? _tank;

    // Where it stands or last stood. While it drives or works, the activity says where it is.
    private VehiclePose _pose;
    private Place _place;

    /// <summary>Whether the player sent it to where it stands.</summary>
    private bool _isAtChosenSpot;

    internal Vehicle(FarmSimulation farm, VehicleId id, int number, VehicleType type, MountedImplements mounted, VehiclePose pose, Place place, VehicleTank? tank)
    {
        _farm = farm;
        Id = id;
        Number = number;
        Name = $"{type.Name} {number}";
        Type = type;
        Mounted = mounted;
        _speeds = new DrivingSpeeds(type.RoadSpeedKmPerHour, type.FieldSpeedKmPerHour);
        _pose = pose;
        _place = place;
        _tank = tank;
        _queue = new StepQueue(farm);
        FieldWork = new FieldWorker(this, farm);
        Support = new SupportWorker(this, farm);
        Unloading = new UnloadWorker(this, farm);
        Activity = new Standing(farm.NowMs, null, null);
    }

    /// <summary>The farm's fields and implements have to be there already.</summary>
    /// <exception cref="InvalidDataException">The state isn't possible on this farm.</exception>
    internal Vehicle(FarmSimulation farm, VehicleId id, int number, VehicleType type, VehicleState state, VehicleTank? tank)
        : this(farm, id, number, type, Mount(farm, id, type, state.Mounted), state.Pose, state.Place, tank)
    {
        if (!_pose.IsPossible || !farm.TravelGraph.Has(_place)) throw new InvalidDataException($"The place of {id} isn't possible.");
        foreach (var step in state.Steps) farm.Check(step);
        _queue = new StepQueue(farm, state.Steps);
        _isAtChosenSpot = state.IsAtChosenSpot;
        if (state.WorkStartedMs is { } startedMs ? Steps is not [WorkField, ..] || Math.Abs((double)startedMs) > FarmSimulation.MaxMs || startedMs > farm.NowMs : state.Activity is WorkingState)
            throw new InvalidDataException($"The time when {id} started its work isn't possible.");
        FieldWork = new FieldWorker(this, farm, state.WorkStartedMs);
        Support = new SupportWorker(this, farm, state.Meets, state.SupportSinceMs);
        Unloading = new UnloadWorker(this, farm, state.UnloadsBy is { } way ? new Approach(new Route(way, farm.TravelGraph), farm.TravelGraph) : null);
        Activity = Restore(state.Activity, state.NextEventMs);
        if (state.NextEventMs is { } nextMs && nextMs >= farm.NowMs) farm.Events.Schedule(nextMs, this);
        else if (state.NextEventMs is not null || Activity is not (Standing or InLine)) throw new InvalidDataException($"What {id} does never ends or has ended already.");
    }

    internal VehicleState ToState()
    {
        if (Activity.Step != Steps.FirstOrDefault()) throw new InvalidOperationException($"{Name} doesn't do its first step.");
        return new VehicleState(
            Type.Id, _pose, _place, _isAtChosenSpot, Tank?.Grams, Mounted.Items.Select(i => new MountedState(i.Implement.Id, i.Place)).ToValueList(), [.. Steps],
            Activity.ToState(), _farm.Events.NextMs(this), Support.Meets, Support.StartMs, FieldWork.StartedMs, Unloading.Approach?.Route.ToState());
    }

    private static MountedImplements Mount(FarmSimulation farm, VehicleId id, VehicleType type, ValueList<MountedState> mounted)
    {
        var result = new MountedImplements(type.MountPoints);
        foreach (var (implementId, place) in mounted)
        {
            if (farm.Implement(implementId) is not { LeftAt: null, Implement: var implement } || farm.HolderOf(implementId) is not null || result.Has(implementId) || result.At(place) is not null || !result.PlacesFor(implement).Contains(place))
                throw new InvalidDataException($"The implement '{implementId}' can't be attached to {id}.");
            result = result.With(implement, place);
        }
        return result;
    }

    /// <summary>What it does, for its first step and with its work on a field if it has any.</summary>
    private Activity Restore(ActivityState state, long? nextEventMs)
    {
        var step = Steps.FirstOrDefault();
        var pass = _farm.Fields.SelectMany(f => f.Passes).SingleOrDefault(p => p.Vehicle == Id);
        if (pass is not null && !(step is WorkField work && work.Job == pass.Job.Id && work.Field == pass.Job.Field.Pixels.Field.Id)) throw Impossible();
        pass?.CheckVehicle(Tank, state is WorkingState, nextEventMs, _farm.NowMs);
        switch (state)
        {
            case StandingState standing when standing.Reason is null == step is null:
                if (standing.Reason is WaitReason.TankFull or WaitReason.TrailerComing != standing.GrainWaitsSinceMs is not null) throw Impossible();
                return new Standing(state.StartMs, step, standing.Reason, pass, standing.PlayerKnows) { GrainWaitsSinceMs = standing.GrainWaitsSinceMs };
            case DrivingState driving when (driving.ToTrailer is not { } to || _farm.Implement(to)?.Load is not null && step is WorkField) && (!Unloading.IsUnderWay || step is not null):
                return new Driving(state.StartMs, step, new Route(driving.Route, _farm.TravelGraph), pass, driving.ToTrailer);
            case InLineState line when step is not null && Unloading.Approach is { } approach && line.SpeedKmPerHour > 0 && line.ToMetres >= 0 && line.FromMetres >= line.ToMetres && double.IsFinite(line.FromMetres + line.SpeedKmPerHour):
                return new InLine(state.StartMs, step, approach, line.FromMetres, line.ToMetres, line.MovesMs, line.SpeedKmPerHour);
            case WorkingState when step is not null && pass is not null:
                return new Working(state.StartMs, step, pass);
            case ChangingImplementState changing when step is AttachImplement or DetachImplement or DetachInPlace or LeaveImplement:
                return new ChangingImplement(state.StartMs, step, changing.EndMs);
            case EmptyingState emptying when step is not null && (step is WorkField || Unloading.IsUnderWay):
                var from = emptying.From is { } trailer ? Mounted.Has(trailer) ? _farm.Implement(trailer)!.Load : null : Tank;
                var into = emptying.Into is { } other ? _farm.Implement(other)?.Load : _farm.BinSite.Grain;
                if (from is null || into is null || from == into) throw Impossible();
                return new Emptying(state.StartMs, step, new GrainTransfer(emptying.Transfer, from, into), pass, emptying.From, emptying.Into);
            default:
                throw Impossible();
        }

        InvalidDataException Impossible() => new($"What {Id} does isn't possible.");
    }

    public VehicleId Id { get; }

    /// <summary>Counted from 1 among the vehicles of its type.</summary>
    public int Number { get; }

    public string Name { get; }

    public VehicleType Type { get; }

    /// <summary>The implements attached now.</summary>
    public MountedImplements Mounted { get; private set; }

    /// <summary>Its own mounting points, from front to back.</summary>
    public IEnumerable<MountPoint> MountPoints => Mounted.Places.Where(p => p.Carrier is null).Select(p => p.Point);

    /// <summary>The grain in its own tank, or null if it has none.</summary>
    public GrainContainer? Tank => _tank?.Grain;

    /// <summary>How fast its own tank empties. Only for a vehicle that has one.</summary>
    internal long UnloadGramsPerSecond => _tank!.UnloadGramsPerSecond;

    internal FieldWorker FieldWork { get; }

    internal SupportWorker Support { get; }

    internal UnloadWorker Unloading { get; }

    /// <summary>The combine it is on its way to or stands at on a support job.</summary>
    public VehicleId? Meets => Support.Meets;

    /// <summary>Whether it is taking grain to the farmyard on a support job.</summary>
    public bool IsHauling => Support.IsHauling;

    /// <summary>Where it stands on a field, or null if it drives, works or isn't on one.</summary>
    public FieldSpot? StandsAt =>
        Activity is Standing or Emptying or ChangingImplement && _place is GroundPlace ground && _farm.TravelGraph.FieldAt(ground) is var id ? new FieldSpot(id, _pose) : null;

    /// <summary>The farmyard it is parked in, or null if it drives, works, unloads, waits for that on the road or stands elsewhere.</summary>
    public FarmyardArea? ParkedIn => Activity is Standing or ChangingImplement or InLine { IsAtBinSite: true } && _place is RoadPlace ? _farm.FarmyardAt(_pose.XPx, _pose.YPx) : null;

    /// <summary>Whether it stands on a field because the player sent it there.</summary>
    internal bool IsAtChosenSpot => _isAtChosenSpot && StandsAt is not null;

    /// <summary>Whether the player sent it to where it is. It stays there while it waits.</summary>
    internal bool StaysWhereSent => _isAtChosenSpot;

    internal double FieldSpeedKmPerHour => _speeds.FieldKmPerHour;

    /// <summary>On a support job, it keeps off crops that others harvest.</summary>
    internal DrivingSpeeds Speeds => Steps is [SupportJob, ..] ? _speeds with { StandingCropWeight = _farm.SupportStandingCropWeight } : _speeds;

    /// <summary>What it is to do, in order. The first is under way.</summary>
    public IReadOnlyList<VehicleStep> Steps => _queue.Steps;

    /// <summary>Whether it has a tank or a trailer now.</summary>
    public bool CanCarryGrain => Tank is not null || Mounted.Items.Any(i => i.Implement.Tank is not null);

    public Activity Activity { get; private set; }

    EventOrder IEventHandler.Order => new(EventPhase.Vehicles, Id.Value);

    public override string ToString() => Name;

    /// <summary>Where the vehicle is at <paramref name="nowMs"/>, the simulation's current time.</summary>
    public VehiclePose PoseAt(long nowMs) => Activity switch
    {
        Driving driving => driving.Route.PoseAt(nowMs - driving.StartMs),
        Working { Pass: { } pass } => pass.PoseAt(nowMs),
        InLine waiting => waiting.Approach.PoseAt(waiting.LeftAt(nowMs)),
        _ => _pose,
    };

    /// <summary>What it drives over at <paramref name="nowMs"/>, the simulation's current time, or null if it stands or works.</summary>
    public RouteSurface? SurfaceAt(long nowMs) => Activity switch
    {
        Driving driving => driving.Route.SurfaceAt(nowMs - driving.StartMs),
        InLine waiting when nowMs < waiting.ArrivesMs => RouteSurface.Road,
        _ => null,
    };

    /// <summary>What will be attached when it gets to the step in this place, as the queue is now.</summary>
    public MountedImplements MountedBefore(int place) => _queue.MountedAfter(place, Mounted);

    /// <summary>The implements that will work in a step of the queue, as it is now, from front to back. None if it isn't field work.</summary>
    public IReadOnlyList<Implement> WorkingIn(int place) => Steps[place] is WorkField work ? work.WorkingOf(MountedBefore(place)) : [];

    /// <summary>What will be attached after a step, if this is before it.</summary>
    internal MountedImplements MountedAfter(MountedImplements mounted, VehicleStep step) => _queue.MountedAfter(mounted, step);

    /// <summary>What will be attached when it gets to something new in this place.</summary>
    public MountedImplements MountedBefore(QueuePlace place) => MountedBefore(StepsBefore(place));

    /// <summary>How many steps it does before a new one in this place.</summary>
    internal int StepsBefore(QueuePlace place) => _queue.IndexOf(place);

    /// <summary>The field it will stand on where the player has sent it, once it has done these steps. Null if it won't.</summary>
    internal FieldId? WaitingFieldAfter(IEnumerable<VehicleStep> steps)
    {
        foreach (var step in steps.Reverse())
        {
            if (step is DriveToSpot drive) return drive.Field;
            if (step is not (WaitUntil or WaitForJob or WaitForTrailer)) return null;
        }
        return IsAtChosenSpot ? StandsAt!.Field : null;
    }

    // Changing the queue does nothing else. The vehicle turns to its first step once the whole command is applied.
    internal void Add(IReadOnlyList<VehicleStep> steps, QueuePlace place) => _queue.Add(steps, place, Mounted);

    internal void Remove(Predicate<VehicleStep> which) => _queue.Remove(which);

    internal void Replace(VehicleStep step, VehicleStep by) => _queue.Replace(step, by);

    internal void Move(VehicleStep step, int position) => _queue.Move(step, position);

    /// <summary>Has it do its work with other implements. What is under way isn't disturbed.</summary>
    internal void ContinueWork() => _queue.ForgetPlannedImplements(from: Activity is Standing { Reason: WaitReason.ImplementsChanged } ? 0 : 1);

    /// <summary>It has arrived, finished a strip, or may find that what it waits for is over.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        switch (Activity)
        {
            case { Step: { } step } when Unloading.IsUnderWay:
                if (Unloading.GoOn(nowMs)) GoOnAfterUnloading(step, nowMs);
                break;
            case Driving { ToTrailer: { } trailer, Step: WorkField work, Pass: var pass }:
                Stop(nowMs);
                FieldWork.ArriveAtTrailer(work, pass, trailer, nowMs);
                break;
            case Driving { Pass: { } claimed, Step: WorkField work }:
                Stop(nowMs);
                FieldWork.StartStrip(work, claimed, nowMs);
                break;
            case Driving { Step: SupportJob support } driving when nowMs < driving.EndMs:
                Support.LookOnTheWay(support, driving, nowMs);
                break;
            case Driving driving:
                Stop(nowMs);
                Arrive(driving.Step, nowMs);
                break;
            case Emptying { Step: WorkField work, Pass: var pass }:
                Stop(nowMs);
                _farm.Support.Release(this);
                FieldWork.GoOnAfterEmptying(work, pass, nowMs);
                break;
            case ChangingImplement change:
                Stop(nowMs);
                FinishChange(change, nowMs);
                break;
            case { Pass: { } pass, Step: WorkField work }:
                FieldWork.GoOn(work, pass, nowMs);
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
        yield return _farm.VehicleTypes.TakeWhile(t => t.Id != Type.Id).Count();
        yield return Activity switch { Standing => 0, Driving => 1, Working => 2, Emptying => 3, ChangingImplement => 4, InLine => 5, _ => throw new InvalidOperationException($"Unknown activity {Activity}.") };
        yield return Activity.StartMs;
        yield return _farm.Events.NextMs(this) ?? -1;
        yield return Tank?.Grams ?? -1;
        yield return _isAtChosenSpot ? 1 : 0;
        yield return Unloading.IsUnderWay ? 1 : 0;
        yield return (Activity as Standing)?.GrainWaitsSinceMs ?? -1;
        yield return FieldWork.StartedMs ?? -1;
        foreach (var value in Support.StateToHash()) yield return value;
        yield return BitConverter.DoubleToInt64Bits(pose.XPx);
        yield return BitConverter.DoubleToInt64Bits(pose.YPx);
        foreach (var value in Mounted.Items.SelectMany(i => Numbers(i.Implement.Id, i.Place))) yield return value;
        foreach (var step in Steps)
        {
            yield return step.Id.Value;
            IEnumerable<long> values = step switch
            {
                WorkField work => [1, work.Field.Value, work.Job.Value, work.SwitchedOff.Count, .. work.SwitchedOff.Select(IndexOf), work.PlannedWith?.Count ?? -1, .. (work.PlannedWith ?? []).Select(IndexOf)],
                AttachImplement attach => [2, .. Numbers(attach.Implement, attach.Place)],
                DetachImplement detach => [3, IndexOf(detach.Implement)],
                DriveToFarmyard => [4],
                WaitUntil wait => [5, wait.UntilMs],
                WaitForJob wait => [6, wait.Field.Value, wait.Job.Value],
                EmptyAtFarmyard => [7],
                LeaveImplement leave => [8, IndexOf(leave.Implement), leave.Field.Value, BitConverter.DoubleToInt64Bits(leave.XPx), BitConverter.DoubleToInt64Bits(leave.YPx)],
                DriveToSpot drive => [9, drive.Field.Value, BitConverter.DoubleToInt64Bits(drive.XPx), BitConverter.DoubleToInt64Bits(drive.YPx)],
                WaitForTrailer wait => [10, wait.Field.Value],
                SupportJob support => [11, support.Field.Value, support.Job.Value],
                DetachInPlace detach => [12, IndexOf(detach.Implement)],
                _ => throw new InvalidOperationException($"Unknown step {step.GetType().Name}."),
            };
            foreach (var value in values) yield return value;
        }

        long IndexOf(ImplementId id) => _farm.Implements.TakeWhile(i => i.Implement.Id != id).Count();
        IEnumerable<long> Numbers(ImplementId id, MountPlace place) => [IndexOf(id), (long)place.Point, place.Carrier is { } carrier ? IndexOf(carrier) : -1];
    }

    /// <summary>Whether what it does is still its first step.</summary>
    internal bool DoesFirstStep => Activity.Step == Steps.FirstOrDefault();

    /// <summary>Breaks off what is under way. Has to be followed by <see cref="StartFirstStep"/>.</summary>
    internal void BreakOff(long nowMs)
    {
        Stop(nowMs);
        if (Activity.Pass is { } pass) pass.Job.Field.Release(pass, nowMs);
    }

    internal void FinishStep(long nowMs)
    {
        _queue.RemoveFirst();
        if (Tank is not null) _farm.WakeThoseWaitingForGrain();
        StartFirstStep(nowMs);
    }

    internal void StartFirstStep(long nowMs)
    {
        FieldWork.Reset();
        Support.Reset();
        Unloading.Reset();
        switch (Steps.FirstOrDefault())
        {
            case WorkField work:
                FieldWork.Begin(work, nowMs);
                break;
            case SupportJob support:
                Support.Begin(support, nowMs);
                break;
            case EmptyAtFarmyard when !HasGrain:
                FinishStep(nowMs);
                break;
            case EmptyAtFarmyard step:
                Unloading.Begin(step, nowMs);
                break;
            case DriveToFarmyard step:
                DriveToYard(step, nowMs);
                break;
            case AttachImplement step when Mounted.At(step.Place)?.Implement.Id == step.Implement:
            case DetachImplement other when !Mounted.Has(other.Implement):
            case DetachInPlace here when !Mounted.Has(here.Implement):
            case LeaveImplement leave when !Mounted.Has(leave.Implement):
                FinishStep(nowMs);
                break;
            case AttachImplement step:
                DriveToImplement(step, step.Implement, nowMs);
                break;
            case DetachImplement step:
                DriveToImplement(step, step.Implement, nowMs);
                break;
            case LeaveImplement step:
                DriveToSpotOn(step, new FieldSpot(step.Field, new VehiclePose(step.XPx, step.YPx, 0, 0, false)), nowMs);
                break;
            case DriveToSpot step:
                DriveToSpotOn(step, new FieldSpot(step.Field, new VehiclePose(step.XPx, step.YPx, 0, 0, false)), nowMs);
                break;
            case var step:
                Arrive(step, nowMs);
                break;
        }
    }

    /// <summary>All its grain is at the bin site.</summary>
    private void GoOnAfterUnloading(VehicleStep step, long nowMs)
    {
        if (step is SupportJob support) Support.GoOnAfterUnloading(support, nowMs);
        else FinishStep(nowMs);
    }

    private void DriveToYard(VehicleStep step, long nowMs)
    {
        if (IsAt(_farm.YardPose)) Arrive(step, nowMs);
        else Drive(step, RouteToYard(nowMs), null, nowMs);
    }

    internal Route RouteToYard(long nowMs) => _farm.Routes(nowMs).ToFarmyard(_pose, _place, Speeds);

    internal void DriveToEntrance(VehicleStep step, FieldId field, long nowMs) =>
        DriveOrArrive(step, _farm.Routes(nowMs).ToEntrance(_pose, _place, Speeds, field), nowMs);

    /// <summary>To where an implement stands, or to the farmyard if it is there or a vehicle has it.</summary>
    private void DriveToImplement(VehicleStep step, ImplementId id, long nowMs)
    {
        if (_farm.Implement(id)!.LeftAt is { } spot) DriveToSpotOn(step, spot, nowMs);
        else DriveToYard(step, nowMs);
    }

    private void DriveToSpotOn(VehicleStep step, FieldSpot spot, long nowMs) => Drive(step, RouteTo(spot, nowMs), null, nowMs);

    /// <summary>All that its routes depend on, apart from the ground.</summary>
    internal RouteStart RouteStart => new(PoseAt(_farm.NowMs), PlaceAt(_farm.NowMs), Speeds);

    internal Route RouteTo(FieldSpot spot, long nowMs) =>
        _farm.Routes(nowMs).ToField(PoseAt(nowMs), PlaceAt(nowMs), Speeds, spot.Field, spot.Pose.XPx, spot.Pose.YPx);

    /// <summary>To where a way into a field leaves the road.</summary>
    internal Route RouteToRoadOf(WayIn way, long nowMs) => _farm.Routes(nowMs).ToRoadOf(way, _pose, _place, Speeds);

    /// <summary>Whether it stands at a spot, apart from rounding.</summary>
    internal bool IsAt(VehiclePose pose) => Math.Abs(pose.XPx - _pose.XPx) + Math.Abs(pose.YPx - _pose.YPx) < 0.01;

    internal void DriveOrArrive(VehicleStep? step, Route route, long nowMs)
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
            case AttachImplement attach:
                Attach(attach, nowMs);
                break;
            case DetachImplement or LeaveImplement:
                StartChange(step, nowMs);
                break;
            case DetachInPlace when CanDetachWhereItIs:
                StartChange(step, nowMs);
                break;
            case DetachInPlace:
                Stand(step, WaitReason.OnRoad, nowMs);
                break;
            case DriveToSpot:
                _isAtChosenSpot = true;
                FinishStep(nowMs);
                break;
            case WaitUntil until when nowMs >= until.UntilMs:
            case WaitForJob other when _farm.Field(other.Field)!.Job(other.Job) is null:
                FinishStep(nowMs);
                break;
            case WaitForTrailer wait:
                if (Trailers().All(t => _farm.Trailers.IsFull(t) && !_farm.Trailers.IsBeingFilled(t)) || !_farm.IsHarvestQueued(w => w.Field == wait.Field)) FinishStep(nowMs);
                else StandOffField(step, WaitReason.TrailerNotFull, nowMs);
                break;
            case WorkField work:
                FieldWork.Arrive(work, nowMs);
                break;
            case SupportJob support:
                Support.Arrive(support, nowMs);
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

    /// <summary>Attaches an implement if it is here and free. If it has moved meanwhile, the vehicle drives after it.</summary>
    private void Attach(AttachImplement step, long nowMs)
    {
        var implement = _farm.Implement(step.Implement)!;
        if (_farm.IsInUse(step.Implement, except: this))
        {
            if (StandsOnField) StandOffField(step, WaitReason.ImplementInUse, nowMs);
            else Stand(step, WaitReason.ImplementInUse, nowMs);
        }
        else if (!Mounted.Has(step.Implement) && !IsAt(implement.LeftAt?.Pose ?? _farm.YardPose)) DriveToImplement(step, step.Implement, nowMs);
        else if (_farm.Trailers.IsBeingFilled(implement)) Stand(step, WaitReason.ImplementInUse, nowMs);
        else if (!Mounted.PlacesFor(implement.Implement).Contains(step.Place)) Stand(step, WaitReason.NoMountingPoint, nowMs);
        else if (implement.LeftAt is not null && Mounted.At(step.Place) is not null) Stand(step, WaitReason.MountingPointTaken, nowMs);
        else StartChange(step, nowMs);
    }

    /// <summary>A swap takes as long as attaching.</summary>
    private void StartChange(VehicleStep step, long nowMs)
    {
        var endMs = nowMs + (long)Math.Round(_farm.Implement(ChangedBy(step))!.Implement.ChangeSeconds * 1000);
        Begin(new ChangingImplement(nowMs, step, endMs), endMs);
    }

    private void FinishChange(ChangingImplement change, long nowMs)
    {
        Change(_queue.MountedAfter(Mounted, change.Step!), nowMs);
        FinishStep(nowMs);
    }

    private static ImplementId ChangedBy(VehicleStep step) => step switch
    {
        AttachImplement attach => attach.Implement,
        DetachImplement detach => detach.Implement,
        DetachInPlace detach => detach.Implement,
        LeaveImplement leave => leave.Implement,
        _ => throw new ArgumentException($"{step} doesn't change implements.", nameof(step)),
    };

    /// <summary>What isn't attached any more stands where the vehicle does, for others to attach. Combines may find a trailer there.</summary>
    private void Change(MountedImplements mounted, long nowMs)
    {
        var (old, here) = (Mounted, StandsAt);
        Mounted = mounted;
        foreach (var item in mounted.Items) _farm.Implement(item.Implement.Id)!.LeftAt = null;
        var removed = old.Items.Where(i => !mounted.Has(i.Implement.Id)).Select(i => _farm.Implement(i.Implement.Id)!).ToList();
        foreach (var implement in removed) implement.LeftAt = here;
        _farm.WakeVehiclesWaitingFor((_, step) => step is AttachImplement attach && removed.Any(i => i.Implement.Id == attach.Implement));
        foreach (var trailer in removed.Where(i => i.Load is not null)) _farm.Trailers.PlanFilling(trailer, nowMs);
        if (here is not null) _farm.Field(here.Field)!.ReplanStops(nowMs);
        if (Tank is not null) _farm.WakeThoseWaitingForGrain();
    }

    /// <summary>The trailers it has attached.</summary>
    internal IEnumerable<FarmImplement> Trailers() => Mounted.Items.Where(i => i.Implement.Tank is not null).Select(i => _farm.Implement(i.Implement.Id)!);

    /// <summary>What it carries grain in, with its own tank first, as far as there is any.</summary>
    internal IEnumerable<(ImplementId? Trailer, VehicleTank Load)> Loads() =>
        Trailers().Select(t => ((ImplementId?)t.Implement.Id, new VehicleTank(_farm.Trailers.LoadOf(t)!, t.Implement.Tank!.UnloadGramsPerSecond)))
            .Prepend((null, _tank!)).Where(l => l.Item2 is { Grain.Grams: > 0 });

    /// <summary>Whether it carries any grain, in its tank or on its trailers.</summary>
    internal bool HasGrain => Loads().Any();

    /// <summary>What it has attached and carries, and where it is.</summary>
    internal ForecastState StateNow() => new(Mounted, Loads().Sum(l => l.Load.Grain.Grams), PoseAt(_farm.NowMs));

    /// <summary>Empties its own tank into a trailer on the field.</summary>
    internal void EmptyInto(ImplementId trailer, WorkField work, FieldPass? pass, long nowMs)
    {
        var transfer = new GrainTransfer(_tank!.Grain, _farm.Implement(trailer)!.Load!, _tank.UnloadGramsPerSecond, nowMs);
        Begin(new Emptying(nowMs, work, transfer, pass, null, trailer), nowMs);
    }

    private bool StandsOnField => _place is GroundPlace;

    /// <summary>The field it is on now that it has stopped, or null if it is on a road.</summary>
    internal FieldId? FieldItIsOn => _place is GroundPlace ground ? _farm.TravelGraph.FieldAt(ground) : null;

    /// <summary>Whether an implement can stay where the vehicle is now: on a field, or in the farmyard that has the implements.</summary>
    internal bool CanDetachWhereItIs =>
        PlaceAt(_farm.NowMs) is GroundPlace || PoseAt(_farm.NowMs) is var pose && _farm.FarmyardAt(pose.XPx, pose.YPx) == _farm.Farmyards[0];

    internal bool IsOn(FieldId field) => FieldItIsOn == field;

    internal void Drive(VehicleStep? step, Route route, FieldPass? pass, long nowMs, ImplementId? toTrailer = null)
    {
        _isAtChosenSpot = false;
        Begin(new Driving(nowMs, step, route, pass, toTrailer), nowMs + route.DurationMs);
    }

    /// <summary>Waits by the road, driving there first if it is on a field. Where the player has sent it, it stays.</summary>
    internal void StandOffField(VehicleStep? step, WaitReason? reason, long nowMs)
    {
        if (_isAtChosenSpot)
        {
            Stand(step, reason, nowMs);
            return;
        }
        var route = _farm.Routes(nowMs).ToRoad(_pose, _place, Speeds);
        if (route.DurationMs > 0) Drive(step, route, null, nowMs);
        else Stand(step, reason, nowMs);
    }

    /// <param name="pass">Its work on a field, if it waits there to go on with it.</param>
    internal void Stand(VehicleStep? step, WaitReason? reason, long nowMs, FieldPass? pass = null)
    {
        // Still waiting for the same thing.
        if (Activity is Standing standing && standing.Step == step && standing.Reason == reason) return;
        long? grainWaitsSinceMs = reason is WaitReason.TankFull or WaitReason.TrailerComing ? (Activity as Standing)?.GrainWaitsSinceMs ?? nowMs : null;
        var wait = new Standing(nowMs, step, reason, pass) { GrainWaitsSinceMs = grainWaitsSinceMs };
        Begin(wait, (step as WaitUntil)?.UntilMs);
        if (reason is WaitReason.NoImplement or WaitReason.ImplementsChanged or WaitReason.OnRoad or WaitReason.NoMountingPoint or WaitReason.MountingPointTaken) _farm.RaiseNeedsPlayer(this, wait);
    }

    /// <summary>Alerts the player if it will be blocked for more than a few minutes or nobody knows how long. Otherwise looks again if it still is by then.</summary>
    internal void AlertIfBlockedLong(long? clearMs, FieldId field, long nowMs)
    {
        if (Activity is not Standing { PlayerKnows: false } standing) return;
        var limitMs = standing.StartMs + _farm.BlockedAlertMs;
        if (nowMs < limitMs && clearMs <= limitMs)
        {
            _farm.Events.Schedule(limitMs, this);
            return;
        }
        Activity = standing with { PlayerKnows = true };
        _farm.Raise(AlertKind.Blocked, this, field);
    }

    /// <summary>Drives on in line. To everybody else it is still doing the same.</summary>
    /// <param name="arrivesMs">When it is at the bin site, if it is its turn.</param>
    internal void MoveUp(InLine moving, long? arrivesMs)
    {
        Activity = moving;
        if (arrivesMs is { } ms) _farm.Events.Schedule(ms, this);
    }

    internal void Begin(Activity activity, long? nextEventMs)
    {
        var (before, stoodAt) = (Activity, StandsAt);
        Activity = activity;
        if (nextEventMs is { } ms) _farm.Events.Schedule(ms, this);
        else _farm.Events.Cancel(this);
        _farm.ActivityBegan?.Invoke(this);

        // Others on the field may have to stop for it now, or can go on.
        var standsAt = StandsAt;
        var hasMoved = standsAt != stoodAt;
        if (hasMoved && stoodAt is not null) _farm.Field(stoodAt.Field)!.ReplanStops(_farm.NowMs);
        if (hasMoved && standsAt is not null && standsAt.Field != stoodAt?.Field) _farm.Field(standsAt.Field)!.ReplanStops(_farm.NowMs);
        if (hasMoved)
            foreach (var trailer in Trailers()) _farm.Trailers.PlanFilling(trailer, _farm.NowMs);
        var (used, uses) = (TrailerFor(before), TrailerFor(activity));
        if (used is { } old) _farm.Trailers.PlanFilling(_farm.Implement(old)!, _farm.NowMs);
        if (uses is { } now && now != used) _farm.Trailers.PlanFilling(_farm.Implement(now)!, _farm.NowMs);

        // Nobody can empty into a trailer while it is being attached.
        foreach (var changing in new[] { before, activity })
            if (changing is ChangingImplement { Step: AttachImplement attached } && _farm.Implement(attached.Implement) is { Load: not null } attachedTrailer) _farm.Trailers.PlanFilling(attachedTrailer, _farm.NowMs);

        // An implement it didn't get attached is free for others.
        if (before is ChangingImplement { Step: AttachImplement tried } && !Mounted.Has(tried.Implement))
            _farm.WakeVehiclesWaitingFor((_, step) => step is AttachImplement attach && attach.Implement == tried.Implement);

        // Combines with grain find out whether there is anybody to come for it.
        var (supported, supports) = ((before.Step as SupportJob)?.Job, (activity.Step as SupportJob)?.Job);
        if (supported == supports) return;
        _farm.WakeVehiclesWaitingFor((other, step) => other.Activity is Standing { Reason: WaitReason.TankFull or WaitReason.TrailerComing }
            && step is WorkField work && (work.Job == supported || work.Job == supports)
            || step is SupportJob support && support.Job == supported);
        // The job behind the harvest has a gap to leave now, or none any more.
        foreach (var step in new[] { before.Step, activity.Step })
            if (step is SupportJob { Field: var field }) _farm.Field(field)!.WakeWaiting();

        static ImplementId? TrailerFor(Activity activity) => (activity as Emptying)?.Into ?? (activity as Driving)?.ToTrailer;
    }

    /// <summary>Has it face the same way as something else. Only before it stands.</summary>
    internal void TurnLike(VehiclePose other) => _pose = _pose with { DirectionX = other.DirectionX, DirectionY = other.DirectionY };

    /// <summary>Remembers where the vehicle is now, so that something else can start from there.</summary>
    internal void Stop(long nowMs)
    {
        var pose = PoseAt(nowMs) with { IsWorking = false };
        _place = PlaceAt(nowMs);
        _pose = pose;
        (Activity as Emptying)?.Transfer.BringUpToDate(nowMs);
        _farm.Events.Cancel(this);
    }

    private Place PlaceAt(long nowMs) => Activity switch
    {
        Driving driving => nowMs < driving.EndMs ? driving.Route.PlaceAt(nowMs - driving.StartMs, _farm.TravelGraph) : driving.Route.End,
        InLine waiting => waiting.Approach.PlaceAt(waiting.LeftAt(nowMs)),
        Working { Pass: { } pass } => pass.PoseAt(nowMs) is var pose ? _farm.TravelGraph.NearestGround(pass.Job.Field.Pixels.Field.Id, pose.XPx, pose.YPx) : _place,
        _ => _place,
    };
}

/// <summary>Where a vehicle's routes start, and how it drives.</summary>
internal readonly record struct RouteStart(VehiclePose Pose, Place Place, DrivingSpeeds Speeds);

/// <summary>A vehicle's own tank and how fast it empties it.</summary>
internal sealed record VehicleTank(GrainContainer Grain, long UnloadGramsPerSecond);
