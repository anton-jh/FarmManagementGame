using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Maps;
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
    private readonly VehicleTank? _tank;

    // Where it stands or last stood. While it drives or works, the activity says where it is.
    private VehiclePose _pose;
    private Place _place;

    /// <summary>Whether the player sent it to where it stands.</summary>
    private bool _isAtChosenSpot;

    internal Vehicle(FarmSimulation farm, VehicleId id, string name, VehicleKind kind, MountedImplements mounted, DrivingSpeeds speeds, VehiclePose pose, Place place, VehicleTank? tank)
    {
        _farm = farm;
        Id = id;
        Name = name;
        Kind = kind;
        Mounted = mounted;
        _speeds = speeds;
        _pose = pose;
        _place = place;
        _tank = tank;
        FieldWork = new FieldWorker(this, farm);
        Support = new SupportWorker(this, farm);
        Activity = new Standing(0, null, null);
    }

    internal Vehicle(Vehicle other, FarmSimulation farm)
        : this(farm, other.Id, other.Name, other.Kind, other.Mounted, other._speeds, other._pose, other._place, other._tank is { } tank ? tank with { Grain = new GrainContainer(tank.Grain) } : null)
    {
        _steps.AddRange(other._steps);
        _isAtChosenSpot = other._isAtChosenSpot;
        Support = new SupportWorker(other.Support, this, farm);
        Activity = other.Activity switch
        {
            Emptying emptying => emptying with
            {
                Transfer = new GrainTransfer(emptying.Transfer, emptying.From is { } from ? farm.Implement(from)!.Load! : Tank!, emptying.Into is { } into ? farm.Implement(into)!.Load! : farm.FarmyardGrain),
                Pass = emptying.Pass is { } paused ? Own(paused) : null,
            },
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

    /// <summary>How fast its own tank empties. Only for a vehicle that has one.</summary>
    internal long UnloadGramsPerSecond => _tank!.UnloadGramsPerSecond;

    internal FieldWorker FieldWork { get; }

    internal SupportWorker Support { get; }

    /// <summary>The combine it is on its way to or stands at on a support job.</summary>
    public VehicleId? Meets => Support.Meets;

    /// <summary>Whether it is taking grain to the farmyard on a support job.</summary>
    public bool IsHauling => Support.IsHauling;

    /// <summary>Where it stands on a field, or null if it drives, works or isn't on one.</summary>
    public FieldSpot? StandsAt =>
        Activity is Standing or Emptying && _place is GroundPlace ground && _farm.TravelGraph.FieldAt(ground) is var id ? new FieldSpot(id, _pose) : null;

    /// <summary>The farmyard it is parked in, or null if it drives, works or stands elsewhere.</summary>
    public FarmyardArea? ParkedIn => Activity is not (Driving or Working) && _place is RoadPlace ? _farm.FarmyardAt(_pose.XPx, _pose.YPx) : null;

    /// <summary>Whether it stands on a field because the player sent it there.</summary>
    internal bool IsAtChosenSpot => _isAtChosenSpot && StandsAt is not null;

    internal double FieldSpeedKmPerHour => _speeds.FieldKmPerHour;

    /// <summary>On a support job, it keeps off crops that others harvest.</summary>
    private DrivingSpeeds Speeds => _steps is [SupportJob, ..] ? _speeds with { StandingCropWeight = _farm.SupportStandingCropWeight } : _speeds;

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
            else if (step is LeaveTrailer leave) mounted = mounted.Without(leave.Trailer);
            else if (step is AttachImplement attach && _farm.Implement(attach.Implement)!.Implement is var implement && mounted.PlacesFor(implement).Contains(attach.Place))
                mounted = mounted.With(implement, attach.Place);
        }
        return mounted;
    }

    /// <summary>The field it will stand on where the player has sent it, once its queue is done. Null if it won't.</summary>
    internal FieldId? WaitingFieldAfterSteps()
    {
        foreach (var step in _steps.AsEnumerable().Reverse())
        {
            if (step is DriveToSpot drive) return drive.Field;
            if (step is not (WaitUntil or WaitForJob or WaitForTrailer)) return null;
        }
        return IsAtChosenSpot ? StandsAt!.Field : null;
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
            case Driving { ToTrailer: { } trailer, Step: WorkField work, Pass: var pass }:
                Stop(nowMs);
                FieldWork.ArriveAtTrailer(work, pass, trailer, nowMs);
                break;
            case Driving { Pass: { } claimed, Step: WorkField work }:
                Stop(nowMs);
                FieldWork.StartStrip(work, claimed, nowMs);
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
            case Emptying { Step: { } step }:
                Stop(nowMs);
                Arrive(step, nowMs);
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
        yield return Activity switch { Standing => 0, Driving => 1, Working => 2, Emptying => 3, ChangingImplement => 4, _ => throw new InvalidOperationException($"Unknown activity {Activity}.") };
        yield return Activity.StartMs;
        yield return _farm.Events.NextMs(this) ?? -1;
        yield return Tank?.Grams ?? -1;
        yield return _isAtChosenSpot ? 1 : 0;
        yield return (Activity as Standing)?.GrainWaitsSinceMs ?? -1;
        foreach (var value in Support.StateToHash()) yield return value;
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
                LeaveTrailer leave => [8, IndexOf(leave.Trailer), leave.Field.Value, BitConverter.DoubleToInt64Bits(leave.XPx), BitConverter.DoubleToInt64Bits(leave.YPx)],
                DriveToSpot drive => [9, drive.Field.Value, BitConverter.DoubleToInt64Bits(drive.XPx), BitConverter.DoubleToInt64Bits(drive.YPx)],
                WaitForTrailer wait => [10, wait.Field.Value],
                SupportJob support => [11, support.Field.Value, support.Job.Value],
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
        WakeThoseWaitingForGrain();
        if (!mustChange) return;
        StartFirstStep(nowMs);
    }

    internal void FinishStep(long nowMs)
    {
        _steps.RemoveAt(0);
        WakeThoseWaitingForGrain();
        StartFirstStep(nowMs);
    }

    private void StartFirstStep(long nowMs)
    {
        Support.Reset();
        switch (_steps.FirstOrDefault())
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
                DriveToYard(step, nowMs);
                break;
            case DriveToFarmyard step:
                DriveToYard(step, nowMs);
                break;
            case AttachImplement step when Mounted.At(step.Place)?.Implement.Id == step.Implement:
            case DetachImplement other when !Mounted.Has(other.Implement):
            case LeaveTrailer leave when !Mounted.Has(leave.Trailer):
                FinishStep(nowMs);
                break;
            case AttachImplement step:
                DriveToImplement(step, step.Implement, nowMs);
                break;
            case DetachImplement step:
                DriveToImplement(step, step.Implement, nowMs);
                break;
            case LeaveTrailer step:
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

    internal void DriveToYard(VehicleStep step, long nowMs)
    {
        if (IsAt(_farm.YardPose)) Arrive(step, nowMs);
        else Drive(step, _farm.Routes(nowMs).ToFarmyard(_pose, _place, Speeds), null, nowMs);
    }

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
    internal RouteStart RouteStart => new(_pose, _place, Speeds);

    internal Route RouteTo(FieldSpot spot, long nowMs) =>
        _farm.Routes(nowMs).ToField(_pose, _place, Speeds, spot.Field, spot.Pose.XPx, spot.Pose.YPx);

    /// <summary>Whether it stands at a spot, apart from rounding.</summary>
    internal bool IsAt(VehiclePose pose) => Math.Abs(pose.XPx - _pose.XPx) + Math.Abs(pose.YPx - _pose.YPx) < 0.01;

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
            case AttachImplement attach:
                Attach(attach, nowMs);
                break;
            case DetachImplement:
                StartChange(step, nowMs);
                break;
            case LeaveTrailer leave:
                _farm.Implement(leave.Trailer)!.LeftAt = new FieldSpot(leave.Field, _pose);
                Change(Mounted.Without(leave.Trailer), nowMs);
                _farm.Field(leave.Field)!.ReplanStops(nowMs);
                FinishStep(nowMs);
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
            case EmptyAtFarmyard:
                if (!TryEmptyNext(step, nowMs)) FinishStep(nowMs);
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

    /// <summary>Attaches an implement if it is here and free, which takes a while in the farmyard. If it has moved meanwhile, the vehicle drives after it.</summary>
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
        else if (implement.LeftAt is not { } spot) StartChange(step, nowMs);
        else if (Mounted.At(step.Place) is not null) Stand(step, WaitReason.MountingPointTaken, nowMs);
        else
        {
            implement.LeftAt = null;
            Change(Mounted.With(implement.Implement, step.Place), nowMs);
            _farm.Field(spot.Field)!.ReplanStops(nowMs);
            FinishStep(nowMs);
        }
    }

    private void StartChange(VehicleStep step, long nowMs)
    {
        var endMs = nowMs + _farm.ImplementChangeMs;
        Begin(new ChangingImplement(nowMs, step, endMs), endMs);
    }

    private void FinishChange(ChangingImplement change, long nowMs)
    {
        Change(change.Step switch
        {
            AttachImplement attach => Mounted.With(_farm.Implement(attach.Implement)!.Implement, attach.Place),
            DetachImplement detach => Mounted.Without(detach.Implement),
            _ => throw new InvalidOperationException($"{change.Step} doesn't change implements."),
        }, nowMs);
        FinishStep(nowMs);
    }

    /// <summary>What isn't attached any more is where it was put, for others to attach. Combines may find a trailer there.</summary>
    private void Change(MountedImplements mounted, long nowMs)
    {
        var old = Mounted;
        Mounted = mounted;
        _farm.WakeVehiclesWaitingFor((_, step) => step is AttachImplement attach && old.Has(attach.Implement) && !mounted.Has(attach.Implement));
        foreach (var item in old.Items)
            if (item.Implement.Tank is not null && !mounted.Has(item.Implement.Id)) _farm.Trailers.PlanFilling(_farm.Implement(item.Implement.Id)!, nowMs);
    }

    /// <summary>The trailers it has attached.</summary>
    internal IEnumerable<FarmImplement> Trailers() => Mounted.Items.Where(i => i.Implement.Tank is not null).Select(i => _farm.Implement(i.Implement.Id)!);

    /// <summary>What it carries grain in, with its own tank first, as far as there is any.</summary>
    private IEnumerable<(ImplementId? Trailer, VehicleTank Load)> Loads() =>
        Trailers().Select(t => ((ImplementId?)t.Implement.Id, new VehicleTank(_farm.Trailers.LoadOf(t)!, t.Implement.Tank!.UnloadGramsPerSecond)))
            .Prepend((null, _tank!)).Where(l => l.Item2 is { Grain.Grams: > 0 });

    /// <summary>Whether it carries any grain, in its tank or on its trailers.</summary>
    internal bool HasGrain => Loads().Any();

    /// <summary>At the bin site: starts with one load after another. False if there is none left.</summary>
    internal bool TryEmptyNext(VehicleStep step, long nowMs)
    {
        if (Loads().Select(l => ((ImplementId? Trailer, VehicleTank Load)?)l).FirstOrDefault() is not { } next) return false;
        var transfer = new GrainTransfer(next.Load.Grain, _farm.FarmyardGrain, next.Load.UnloadGramsPerSecond, nowMs);
        GrainTransfer.PlanInto(_farm.FarmyardGrain, [transfer], nowMs);
        Begin(new Emptying(nowMs, step, transfer, null, next.Trailer, null), transfer.EndMs);
        return true;
    }

    /// <summary>Empties its own tank into a trailer on the field.</summary>
    internal void EmptyInto(ImplementId trailer, WorkField work, FieldPass? pass, long nowMs)
    {
        var transfer = new GrainTransfer(_tank!.Grain, _farm.Implement(trailer)!.Load!, _tank.UnloadGramsPerSecond, nowMs);
        Begin(new Emptying(nowMs, work, transfer, pass, null, trailer), nowMs);
    }

    /// <summary>The queue of a combine has changed: there may be no more grain to come on a field.</summary>
    private void WakeThoseWaitingForGrain()
    {
        if (Tank is not null) _farm.WakeVehiclesWaitingFor((_, step) => step is WaitForTrailer or SupportJob);
    }

    private bool StandsOnField => _place is GroundPlace;

    internal bool IsOn(FieldId field) => _place is GroundPlace ground && _farm.TravelGraph.FieldAt(ground) == field;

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
        Begin(new Standing(nowMs, step, reason, pass) { GrainWaitsSinceMs = grainWaitsSinceMs }, (step as WaitUntil)?.UntilMs);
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

    /// <summary>What a pass of the simulation this one was copied from is here.</summary>
    private FieldPass Own(FieldPass pass) => _farm.Field(pass.Job.Field.Pixels.Field.Id)!.Passes.First(p => p.Vehicle == Id);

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

        // An implement it didn't get attached is free for others.
        if (before is ChangingImplement { Step: AttachImplement tried } && !Mounted.Has(tried.Implement))
            _farm.WakeVehiclesWaitingFor((_, step) => step is AttachImplement attach && attach.Implement == tried.Implement);

        // Combines with grain find out whether there is anybody to come for it.
        var (supported, supports) = ((before.Step as SupportJob)?.Job, (activity.Step as SupportJob)?.Job);
        if (supported != supports)
            _farm.WakeVehiclesWaitingFor((other, step) => other.Activity is Standing { Reason: WaitReason.TankFull or WaitReason.TrailerComing }
                && step is WorkField work && (work.Job == supported || work.Job == supports)
                || step is SupportJob support && support.Job == supported);

        static ImplementId? TrailerFor(Activity activity) => (activity as Emptying)?.Into ?? (activity as Driving)?.ToTrailer;
    }

    /// <summary>Has it face the same way as something else. Only before it stands.</summary>
    internal void TurnLike(VehiclePose other) => _pose = _pose with { DirectionX = other.DirectionX, DirectionY = other.DirectionY };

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

/// <summary>Where a vehicle's routes start, and how it drives.</summary>
internal readonly record struct RouteStart(VehiclePose Pose, Place Place, DrivingSpeeds Speeds);

/// <summary>A vehicle's own tank and how fast it empties it.</summary>
internal sealed record VehicleTank(GrainContainer Grain, long UnloadGramsPerSecond);
