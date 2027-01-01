using FarmGame.Core.Collections;
using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.World;

namespace FarmGame.Core.Simulation;

/// <summary>
/// The prototype farm: fields that grow, and vehicles that do what the player queues for them. Time is whole
/// milliseconds. Everything that happens is an event with an exact time or a command, so the state at a time doesn't
/// depend on the steps taken to get there.
/// </summary>
public sealed class FarmSimulation
{
    /// <summary>About a thousand years. The calendar has to have room for the farm's time.</summary>
    internal const long MaxMs = 1000L * 366 * 86_400_000;

    private readonly FarmField[] _fields;
    private readonly Dictionary<FieldId, FarmField> _fieldsById;
    private readonly FarmLand _land;
    private readonly List<Vehicle> _vehicles = [];
    private readonly List<FarmImplement> _implements = [];
    private readonly List<LoggedCommand> _commands = [];
    private readonly List<Alert> _alerts = [];
    private readonly RoutePlanner _routes;
    private readonly PrototypeConfig _config;
    private readonly StepCommands _stepCommands;
    private int _stepsAdded;
    private int _jobsAdded;

    public FarmSimulation(CheckedMap map, PrototypeConfig config)
        : this(map, config, new TravelGraph(map, config.Driving.HeadlandMetres))
    {
    }

    /// <param name="graph">The map's travel graph, for the config's headland width.</param>
    public FarmSimulation(CheckedMap map, PrototypeConfig config, TravelGraph graph)
        : this(new FarmLand(map, graph), config, nowMs: 0, storedGrams: 0)
    {
        _fields = _land.Fields.Select(f => new FarmField(this, f, config.Growth, config.StartCovers[f.Pixels.Field.Id.Value % config.StartCovers.Count])).ToArray();
        _fieldsById = _fields.ToDictionary(f => f.Pixels.Field.Id);

        // Everything starts in the first farmyard.
        foreach (var vehicle in config.Start.Vehicles)
            AddVehicle(TypeOf(vehicle.Type)!, (vehicle.Attached ?? []).Select(a => (NewImplement(TypeOf(a.Implement)!), a.Point)));
        foreach (var implement in config.Start.Implements) NewImplement(TypeOf(implement)!);
    }

    /// <summary>Goes on with a farm on the map it was on, by the rules there are now.</summary>
    /// <param name="snapshot">Is used up.</param>
    /// <exception cref="InvalidDataException">The farm isn't possible on this map or by these rules.</exception>
    public FarmSimulation(CheckedMap map, PrototypeConfig config, FarmSnapshot snapshot)
        : this(new FarmLand(map, new TravelGraph(map, config.Driving.HeadlandMetres)), config, snapshot)
    {
    }

    private FarmSimulation(FarmLand land, PrototypeConfig config, FarmSnapshot snapshot, RoutePlanner? routes = null)
        : this(land, config, snapshot.State.NowMs, snapshot.State.BinSite.StoredGrams, snapshot.Ground, routes)
    {
        var state = snapshot.State;
        if (NowMs is < 0 or > MaxMs || state.StepsAdded < 0 || state.JobsAdded < 0 || state.BinSite.StoredGrams > BinSite.MostGrams) throw new InvalidDataException("The farm's time or its numbers aren't possible.");
        if (Ground.WidthPx != World.WidthPx || Ground.HeightPx != World.HeightPx || state.Fields.Count != land.Fields.Count) throw new InvalidDataException("The farm belongs to another map.");
        (_stepsAdded, _jobsAdded) = (state.StepsAdded, state.JobsAdded);

        // Each needs what comes before it.
        foreach (var implement in state.Implements) Restore(implement);
        _fields = state.Fields.Select((f, i) => new FarmField(this, land.Fields[i], config.Growth, f)).ToArray();
        _fieldsById = _fields.ToDictionary(f => f.Pixels.Field.Id);
        foreach (var vehicle in state.Vehicles) Restore(vehicle);
        BinSite.RestoreLine(state.BinSite.Line);
        CheckTogether();
    }

    /// <summary>What new and restored farms have in common. The fields come after this.</summary>
    private FarmSimulation(FarmLand land, PrototypeConfig config, long nowMs, long storedGrams, GroundLayer? ground = null, RoutePlanner? routes = null)
    {
        _land = land;
        _config = config;
        _fields = [];
        _fieldsById = [];
        Ground = ground ?? new GroundLayer(World.WidthPx, World.HeightPx);
        Events = new EventQueue(nowMs);
        _routes = routes is null ? new RoutePlanner(land.Graph, config.Driving, Ground) : new RoutePlanner(routes, Ground);
        BinSite = new BinSite(this, config.BinSite, storedGrams);
        Trailers = new FieldTrailers(this);
        Support = new JobSupport(this);
        SupportWaiting = new SupportWaiting(this);
        _stepCommands = new StepCommands(this);
    }

    public WorldMap World => _land.World;

    public GroundLayer Ground { get; }

    public long NowMs => Events.NowMs;

    /// <summary>In the map file's order.</summary>
    public IReadOnlyList<FarmField> Fields => _fields;

    /// <summary>Every type of vehicle there is, in the config's order.</summary>
    public IReadOnlyList<VehicleType> VehicleTypes => _config.VehicleTypes;

    /// <summary>Every type of implement there is, in the config's order.</summary>
    public IReadOnlyList<ImplementType> ImplementTypes => _config.ImplementTypes;

    /// <summary>In the order they came to the farm. More can come at any time, but none leaves.</summary>
    public IReadOnlyList<Vehicle> Vehicles => _vehicles;

    /// <summary>All implements, attached or not, in the order they came to the farm. More can come at any time, but none leaves.</summary>
    public IReadOnlyList<FarmImplement> Implements => _implements;

    /// <summary>Every command applied since the farm was started, opened or copied. Applying them again from there, at their times, gives the same state. Not part of the state.</summary>
    public IReadOnlyList<LoggedCommand> Commands => _commands;

    /// <summary>What the player should know of what has happened, in order. Not part of the state.</summary>
    public IReadOnlyList<Alert> Alerts => _alerts;

    /// <summary>Where vehicles unload grain in the first farmyard.</summary>
    public BinSite BinSite { get; }

    /// <summary>What a crop gives.</summary>
    public GrainConfig Grain => _config.Grain;

    internal PrototypeConfig Config => _config;

    /// <summary>In the map file's order. Vehicles drive to the first one, which also has the bin site and the implements.</summary>
    public IReadOnlyList<FarmyardArea> Farmyards => _land.Farmyards;

    /// <summary>Where vehicles arrive at the first farmyard and leave it.</summary>
    internal VehiclePose YardPose => _land.YardPose;

    /// <summary>What stands on the fields.</summary>
    internal FieldTrailers Trailers { get; }

    /// <summary>How combines and trailers meet.</summary>
    internal SupportConfig SupportRules => _config.Support;

    internal double SupportStandingCropWeight => _config.Driving.SupportStandingCropWeight;

    /// <summary>Who supports whom.</summary>
    internal JobSupport Support { get; }

    /// <summary>Where support vehicles wait.</summary>
    internal SupportWaiting SupportWaiting { get; }

    /// <summary>Whether a vehicle has or is just attaching an implement.</summary>
    internal bool IsInUse(ImplementId id, Vehicle except) =>
        HolderOf(id) is { } holder && holder != except || AttacherOf(id) is { } attacher && attacher != except;

    /// <summary>The vehicle that is just attaching an implement, if there is one.</summary>
    internal Vehicle? AttacherOf(ImplementId id) => _vehicles.Find(v => v.Activity is ChangingImplement { Step: AttachImplement attach } && attach.Implement == id);

    /// <summary>How long a vehicle may be blocked without an alert for the player.</summary>
    internal long BlockedAlertMs => (long)(_config.BlockedAlertMinutes * 60_000);

    /// <summary>How far ahead the forecast looks.</summary>
    public long ForecastMs => _config.ForecastDays * 86_400_000L;

    /// <summary>From how long a wait for copied work the player is told.</summary>
    public long LongWaitMs => (long)(_config.LongWaitMinutes * 60_000);

    internal EventQueue Events { get; }

    internal TravelGraph TravelGraph => _land.Graph;

    /// <summary>Called when a vehicle has begun something else, for the forecast to write down.</summary>
    internal Action<Vehicle>? ActivityBegan { get; set; }

    public FarmField? Field(FieldId id) => _fieldsById.GetValueOrDefault(id);

    public FarmImplement? Implement(ImplementId id) => Implements.FirstOrDefault(i => i.Implement.Id == id);

    /// <summary>The vehicle an implement is attached to, or null if it stands somewhere by itself.</summary>
    public Vehicle? HolderOf(ImplementId id)
    {
        foreach (var vehicle in _vehicles)
        {
            var items = vehicle.Mounted.Items;
            for (var i = 0; i < items.Count; i++)
                if (items[i].Implement.Id == id) return vehicle;
        }
        return null;
    }

    /// <summary>The farmyard that covers a point in map pixels, or null if there is none.</summary>
    public FarmyardArea? FarmyardAt(double xPx, double yPx)
    {
        for (var i = 0; i < Farmyards.Count; i++)
            if (Farmyards[i].Contains(xPx, yPx)) return Farmyards[i];
        return null;
    }

    /// <summary>The farmyard an implement is kept in, or null while it is attached or stands on a field.</summary>
    public FarmyardArea? FarmyardOf(FarmImplement implement) => implement.LeftAt is null && HolderOf(implement.Implement.Id) is null ? Farmyards[0] : null;

    /// <summary>Jobs that were started and have ground left, but aren't in any vehicle's queue.</summary>
    public IEnumerable<FieldJob> AbandonedJobs() => _fields.SelectMany(f => f.Jobs).Where(j => j is { IsStarted: true, HasGroundToClaim: true } && !IsQueued(j));

    /// <summary>The calendar's date and time at a simulation time.</summary>
    public DateTime DateAt(long ms) => _config.StartDate.ToDateTime(TimeOnly.MinValue).AddTicks(ms * TimeSpan.TicksPerMillisecond);

    /// <summary>Runs the simulation up to and including <paramref name="ms"/>.</summary>
    public void AdvanceTo(long ms)
    {
        Events.AdvanceTo(ms);
        BringUpToDate();
    }

    /// <summary>The same, but stops at the moment of the first alert, with everything done that happens at that moment (03, Interrupting events).</summary>
    /// <returns>Whether it stopped for an alert.</returns>
    public bool AdvanceToAlert(long ms)
    {
        var isStopped = Events.AdvanceToStop(ms);
        BringUpToDate();
        return isStopped;
    }

    /// <summary>What goes on between events, at the end of an advance.</summary>
    private void BringUpToDate()
    {
        BringGroundUpToDate(NowMs);
        foreach (var vehicle in _vehicles) (vehicle.Activity as Emptying)?.Transfer.BringUpToDate(NowMs);
    }

    /// <summary>Applies a command now, or changes nothing and returns why it can't be.</summary>
    public string? Apply(Command command)
    {
        var refusal = command switch
        {
            VehicleCommand to => _vehicles.FirstOrDefault(v => v.Id == to.Vehicle) is { } vehicle ? Apply(to, vehicle) : $"There is no {to.Vehicle}.",
            JobCommand about => Field(about.Field) is { } field && field.Job(about.Job) is { } job ? Apply(about, field, job) : "The job is already done.",
            CopyJobs copy => Apply(copy),
            AddVehicle add => Apply(add),
            AddImplement add => Apply(add),
            _ => throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command)),
        };
        if (refusal is not null) return refusal;
        _commands.Add(new LoggedCommand(NowMs, command));
        FollowQueues();
        // Whatever the command set off right now has happened when this returns.
        AdvanceTo(NowMs);
        return null;
    }

    /// <summary>Why adding something to a vehicle's queue would be refused now, or null if it wouldn't.</summary>
    public string? ProblemWith(QueueCommand command) => _stepCommands.ProblemWith(command, Vehicle(command.Vehicle));

    private string? Apply(AddVehicle command)
    {
        if (TypeOf(command.Type) is not { } type) return $"There is no vehicle type '{command.Type}'.";
        AddVehicle(type, []);
        return null;
    }

    private string? Apply(AddImplement command)
    {
        if (TypeOf(command.Type) is not { } type) return $"There is no implement type '{command.Type}'.";
        NewImplement(type);
        return null;
    }

    private VehicleType? TypeOf(VehicleTypeId id) => _config.VehicleTypes.FirstOrDefault(t => t.Id == id);

    private ImplementType? TypeOf(ImplementTypeId id) => _config.ImplementTypes.FirstOrDefault(t => t.Id == id);

    /// <summary>Adds a vehicle to the farm, parked in the first farmyard.</summary>
    private void AddVehicle(VehicleType type, IEnumerable<(Implement Implement, MountPoint Point)> attached)
    {
        var mounted = attached.Aggregate(new MountedImplements(type.MountPoints), (sofar, a) => sofar.With(a.Implement, new MountPlace(a.Point)));
        _vehicles.Add(new Vehicle(this, NextVehicle, NumberOfNext(type), type, mounted, YardPose, TravelGraph.Yard, TankOf(type, 0)));
    }

    private void Restore(VehicleState state)
    {
        if (TypeOf(state.Type) is not { } type) throw new InvalidDataException($"The game has no vehicle type '{state.Type}'.");
        if (type.Tank is null != state.TankGrams is null) throw new InvalidDataException($"The game's '{state.Type}' has a tank and the farm's hasn't, or the other way round.");
        _vehicles.Add(new Vehicle(this, NextVehicle, NumberOfNext(type), type, state, TankOf(type, state.TankGrams ?? 0)));
    }

    private VehicleId NextVehicle => new(_vehicles.Count + 1);

    private int NumberOfNext(VehicleType type) => _vehicles.Count(v => v.Type.Id == type.Id) + 1;

    private VehicleTank? TankOf(VehicleType type, long grams) => type.Tank is { } tank ? new VehicleTank(new GrainContainer(tank.CapacityGrams(_config.Grain), grams), tank.UnloadGramsPerSecond) : null;

    /// <summary>Adds an implement to the farm, kept in the first farmyard unless a vehicle starts with it.</summary>
    /// <param name="loadGrams">What is on it, if it is a trailer.</param>
    private Implement NewImplement(ImplementType type, long loadGrams = 0, FieldSpot? leftAt = null)
    {
        var implement = type.Create(_implements.Count(i => i.Implement.Type.Id == type.Id) + 1);
        _implements.Add(new FarmImplement(implement, type.Tank is { } tank ? new GrainContainer(tank.CapacityGrams(_config.Grain), loadGrams) : null) { LeftAt = leftAt });
        return implement;
    }

    private void Restore(FarmImplementState state)
    {
        if (TypeOf(state.Type) is not { } type) throw new InvalidDataException($"The game has no implement type '{state.Type}'.");
        if (type.Tank is null != state.LoadGrams is null) throw new InvalidDataException($"The game's '{state.Type}' is a trailer and the farm's isn't, or the other way round.");
        if (state.LeftAt is { } spot && (!spot.Pose.IsPossible || _land.Fields.All(f => f.Pixels.Field.Id != spot.Field))) throw new InvalidDataException($"A '{state.Type}' stands where there is no field.");
        NewImplement(type, state.LoadGrams ?? 0, state.LeftAt);
    }

    /// <exception cref="InvalidDataException">The step is about something the farm doesn't have.</exception>
    internal void Check(VehicleStep step)
    {
        var (field, implements) = About(step);
        if (step.Id.Value < 1 || step.Id.Value > _stepsAdded || field is { } id && Field(id) is null || implements.Any(i => Implement(i) is null))
            throw new InvalidDataException("A vehicle has a step about something that isn't there.");

        static (FieldId? Field, IEnumerable<ImplementId> Implements) About(VehicleStep step) => step switch
        {
            WorkField work => (work.Field, work.SwitchedOff.Concat(work.PlannedWith ?? [])),
            AttachImplement attach => (null, [attach.Implement]),
            DetachImplement detach => (null, [detach.Implement]),
            DetachInPlace detach => (null, [detach.Implement]),
            LeaveImplement leave when double.IsFinite(leave.XPx + leave.YPx) => (leave.Field, [leave.Implement]),
            DriveToSpot drive when double.IsFinite(drive.XPx + drive.YPx) => (drive.Field, []),
            WaitForJob wait => (wait.Field, []),
            WaitForTrailer wait => (wait.Field, []),
            SupportJob support => (support.Field, []),
            DriveToFarmyard or WaitUntil { UntilMs: >= 0 and <= MaxMs } or EmptyAtFarmyard => (null, []),
            _ => throw new InvalidDataException("A vehicle has a step that isn't possible."),
        };
    }

    /// <summary>What only the whole farm shows.</summary>
    /// <exception cref="InvalidDataException">Its parts don't fit together.</exception>
    private void CheckTogether()
    {
        var jobs = _fields.SelectMany(f => f.Jobs).Select(j => j.Id.Value).ToList();
        if (jobs.Distinct().Count() < jobs.Count || jobs.Any(j => j < 1 || j > _jobsAdded)) throw new InvalidDataException("Two jobs have the same number, or one has a number that wasn't given yet.");
        var steps = _vehicles.SelectMany(v => v.Steps).Select(s => s.Id).ToList();
        if (steps.Distinct().Count() < steps.Count) throw new InvalidDataException("Two steps have the same number.");
        if (_fields.SelectMany(f => f.Passes).Any(p => _vehicles.All(v => v.Activity.Pass != p))) throw new InvalidDataException("Work is under way that no vehicle does.");
        if (_vehicles.Any(v => v.Meets is { } combine && _vehicles.All(c => c.Id != combine || c == v || c.Tank is null))) throw new InvalidDataException("A vehicle supports a combine that isn't there.");
        foreach (var filled in _vehicles.Select(v => v.Activity).OfType<Emptying>().Where(e => e.Into is not null).GroupBy(e => e.Into!.Value))
            if (filled.Sum(e => e.Transfer.GramsLeft) > Implement(filled.Key)!.Load!.RoomGrams) throw new InvalidDataException("More grain is on its way into a trailer than it has room for.");
    }

    private string? Apply(VehicleCommand command, Vehicle vehicle)
    {
        const string stepIsGone = "The vehicle has already done this.";
        VehicleStep? StepWith(StepId id) => vehicle.Steps.FirstOrDefault(s => s.Id == id);
        switch (command)
        {
            case QueueCommand add:
                return _stepCommands.Apply(add, vehicle);
            case RemoveStep remove:
                if (StepWith(remove.Step) is not { } removed) return stepIsGone;
                vehicle.Remove(s => s == removed);
                return null;
            case ClearQueue:
                if (vehicle.Steps.Count == 0) return $"{vehicle.Name} has nothing to do.";
                vehicle.Remove(_ => true);
                return null;
            case ContinueWork:
                if (!vehicle.Steps.Any(s => s is WorkField { PlannedWith: not null })) return $"{vehicle.Name} already goes on with its work.";
                vehicle.ContinueWork();
                return null;
            case GiveStep give:
                if (StepWith(give.Step) is not { } given) return stepIsGone;
                if (_vehicles.FirstOrDefault(v => v.Id == give.To) is not { } receiver) return $"There is no {give.To}.";
                if (receiver == vehicle) return $"{vehicle.Name} already has this step.";
                if (_stepCommands.Apply(StepCommands.CommandFor(given, give.To) with { At = give.At }, receiver) is { } refusal) return refusal;
                vehicle.Remove(s => s == given);
                return null;
            case MoveStep move:
                if (StepWith(move.Step) is not { } moved) return stepIsGone;
                if (move.Position < 0 || move.Position >= vehicle.Steps.Count) return $"The queue has no place {move.Position}.";
                vehicle.Move(moved, move.Position);
                return null;
            case SwitchImplement change:
                if (StepWith(change.Step) is not { } step) return stepIsGone;
                if (step is not WorkField work) return "Only field work uses implements.";
                if (Implement(change.Implement) is null) return $"There is no implement '{change.Implement}'.";
                var others = work.SwitchedOff.Where(i => i != change.Implement);
                vehicle.Replace(work, work with { SwitchedOff = (change.IsOn ? others : others.Append(change.Implement)).ToValueList() });
                return null;
            default:
                throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command));
        }
    }

    private string? Apply(JobCommand command, FarmField field, FieldJob job)
    {
        switch (command)
        {
            case MoveJob move:
                return field.MoveJob(job, move.Position);
            case RemoveJob:
                Remove(job);
                return null;
            default:
                throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command));
        }
    }

    private string? Apply(CopyJobs command)
    {
        if (Field(command.From) is not { } from) return $"There is no field {command.From.Value}.";
        if (Field(command.To) is not { } to) return $"There is no field {command.To.Value}.";
        var copy = new JobCopy(this, from, to);
        if (copy.Problem is { } problem) return problem;
        copy.Give(command.Start);
        return null;
    }

    /// <summary>Takes a job away, with the work on it in every queue.</summary>
    internal void Remove(FieldJob job)
    {
        job.Field.RemoveJob(job);
        foreach (var vehicle in _vehicles) vehicle.Remove(s => s is WorkField work && work.Job == job.Id);
    }

    /// <summary>
    /// Has the vehicles turn to their first steps after a command, if those have changed. The command has changed all
    /// queues and jobs by then, so nobody acts on half of it.
    /// </summary>
    private void FollowQueues()
    {
        var turning = _vehicles.Where(v => !v.DoesFirstStep).ToList();
        foreach (var vehicle in turning) vehicle.BreakOff(NowMs);
        RemoveUnusedJobs();
        WakeThoseWaitingForGrain();
        foreach (var vehicle in turning) vehicle.StartFirstStep(NowMs);
    }

    internal Vehicle Vehicle(VehicleId id) => _vehicles[id.Value - 1];

    /// <summary>Tells the player about a vehicle on a field.</summary>
    internal void Raise(AlertKind kind, Vehicle vehicle, FieldId field) => Raise(new Alert(NowMs, kind, vehicle.Id, field, vehicle.Tank?.Grams ?? 0));

    /// <summary>Tells the player that a vehicle has begun a wait that only they can end. Making room for others and then waiting on isn't news.</summary>
    internal void RaiseNeedsPlayer(Vehicle vehicle, Standing wait)
    {
        var lastCommandMs = _commands.Count > 0 ? _commands[^1].AtMs : 0;
        if (_alerts.Exists(a => a.Vehicle == vehicle.Id && a.AtMs >= lastCommandMs && a.Wait?.Step == wait.Step && a.Wait?.Reason == wait.Reason)) return;
        Raise(new Alert(NowMs, AlertKind.NeedsPlayer, vehicle.Id, null, vehicle.Tank?.Grams ?? 0, wait));
    }

    private void Raise(Alert alert)
    {
        _alerts.Add(alert);
        Events.RequestStop();
    }

    /// <summary>The step added last, whether or not it is done.</summary>
    public StepId LastStep => new(_stepsAdded);

    internal StepId NextStep() => new(++_stepsAdded);

    internal JobId NextJob() => new(++_jobsAdded);

    /// <summary>A copy that goes on by itself. It can run on another thread.</summary>
    public FarmSimulation Copy() => new(_land, _config, Capture(), _routes);

    /// <summary>The farm as it is now.</summary>
    public FarmSnapshot Capture() => new(Ground.Copy(), new FarmState(
        NowMs, _stepsAdded, _jobsAdded, BinSite.ToState(), _fields.Select(f => f.ToState()).ToValueList(), _implements.Select(i => i.ToState()).ToValueList(), _vehicles.Select(v => v.ToState()).ToValueList()));

    /// <summary>A hash of the whole simulation state, for comparing runs.</summary>
    public ulong StateHash()
    {
        var hash = Ground.StateHash();
        foreach (var value in new long[] { NowMs, _stepsAdded, _jobsAdded }.Concat(BinSite.StateToHash()).Concat(_fields.SelectMany(f => f.StateToHash())).Concat(_vehicles.SelectMany(v => v.StateToHash())).Concat(Implements.SelectMany(i => i.StateToHash().Prepend(ImplementTypes.TakeWhile(t => t.Id != i.Implement.Type.Id).Count()))))
            hash = (hash ^ (ulong)value) * 1099511628211UL;
        return hash;
    }

    /// <summary>Finds routes for the ground as it is now.</summary>
    internal RoutePlanner Routes(long nowMs)
    {
        BringGroundUpToDate(nowMs);
        return _routes;
    }

    /// <summary>Takes away jobs that nobody has started and nobody is to do any more.</summary>
    private void RemoveUnusedJobs()
    {
        foreach (var field in _fields)
            for (var i = field.Jobs.Count - 1; i >= 0; i--)
                if (field.Jobs[i] is { IsStarted: false } job && !IsQueued(job)) field.RemoveJob(job);
    }

    internal bool IsQueued(FieldJob job) => _vehicles.Any(v => v.Steps.Any(s => s is WorkField work && work.Job == job.Id));

    /// <summary>Whether a combine is still to do such work, or is just finishing it.</summary>
    internal bool IsHarvestQueued(Func<WorkField, bool> isSuch) => _vehicles.Any(v => v.Tank is not null
        && v.Steps.Any(s => s is WorkField work && isSuch(work) && (s == v.Steps[0] || Field(work.Field)!.Job(work.Job) is not null)));

    /// <summary>A combine may have something else to do or attached: there may be no more grain to come on a field.</summary>
    internal void WakeThoseWaitingForGrain()
    {
        WakeVehiclesWaitingFor((_, step) => step is WaitForTrailer or SupportJob);
        // The job behind may have less of a gap to leave.
        foreach (var field in _fields) field.WakeWaiting();
    }

    /// <summary>Lets vehicles that wait look again, if this concerns them and their step.</summary>
    internal void WakeVehiclesWaitingFor(Func<Vehicle, VehicleStep, bool> concerns)
    {
        foreach (var vehicle in _vehicles)
            if (vehicle.Activity is Standing { Step: { } step } && concerns(vehicle, step)) Events.Schedule(NowMs, vehicle);
    }

    private void BringGroundUpToDate(long nowMs)
    {
        foreach (var field in _fields) field.BringUpToDate(nowMs);
    }
}
