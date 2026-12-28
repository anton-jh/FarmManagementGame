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
    private readonly FarmField[] _fields;
    private readonly Dictionary<FieldId, FarmField> _fieldsById;
    private readonly List<Vehicle> _vehicles = [];
    private readonly List<FarmImplement> _implements = [];
    private readonly List<LoggedCommand> _commands;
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
    {
        _config = config;
        World = map.ToWorld();
        Ground = new GroundLayer(World.WidthPx, World.HeightPx);
        Events = new EventQueue();
        TravelGraph = graph;
        _routes = new RoutePlanner(graph, config.Driving, Ground);
        _commands = [];
        FarmyardGrain = new GrainContainer(capacityGrams: null);

        _fields = map.Fields.Fields
            .Select(f => new FarmField(this, f, config.StartCovers[f.Field.Id.Value % config.StartCovers.Count], config.Growth))
            .ToArray();
        _fieldsById = _fields.ToDictionary(f => f.Pixels.Field.Id);

        // Everything starts in the first farmyard.
        Farmyards = map.Farmyards;
        var yard = Farmyards[0].Position;
        YardPose = new VehiclePose(yard.X, yard.Y, 0, -1, false);
        Trailers = new FieldTrailers(this);
        Support = new JobSupport(this);
        SupportWaiting = new SupportWaiting(this);
        _stepCommands = new StepCommands(this);
        foreach (var vehicle in config.Start.Vehicles)
            AddVehicle(TypeOf(vehicle.Type)!, (vehicle.Attached ?? []).Select(a => (NewImplement(TypeOf(a.Implement)!), a.Point)));
        foreach (var implement in config.Start.Implements) NewImplement(TypeOf(implement)!);
    }

    private FarmSimulation(FarmSimulation other)
    {
        _config = other._config;
        World = other.World;
        Ground = other.Ground.Copy();
        Events = new EventQueue(other.NowMs);
        TravelGraph = other.TravelGraph;
        _routes = new RoutePlanner(other._routes, Ground);
        _commands = [.. other._commands];
        FarmyardGrain = new GrainContainer(other.FarmyardGrain);
        Farmyards = other.Farmyards;
        YardPose = other.YardPose;
        _stepsAdded = other._stepsAdded;
        _jobsAdded = other._jobsAdded;
        _fields = other._fields.Select(f => new FarmField(f, this)).ToArray();
        _fieldsById = _fields.ToDictionary(f => f.Pixels.Field.Id);
        _implements = [.. other._implements.Select(i => new FarmImplement(i))];
        Trailers = new FieldTrailers(this);
        Support = new JobSupport(this);
        SupportWaiting = new SupportWaiting(this);
        _stepCommands = new StepCommands(this);
        foreach (var vehicle in other._vehicles) _vehicles.Add(new Vehicle(vehicle, this));
    }

    public WorldMap World { get; }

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

    /// <summary>Every command applied so far. Starting again and applying them at their times gives the same state.</summary>
    public IReadOnlyList<LoggedCommand> Commands => _commands;

    /// <summary>What the player should know of what has happened, in order. Not part of the state; a copy starts without any.</summary>
    public IReadOnlyList<Alert> Alerts => _alerts;

    /// <summary>The grain stored at the farmyard's bin site.</summary>
    public GrainContainer FarmyardGrain { get; }

    /// <summary>What a crop gives.</summary>
    public GrainConfig Grain => _config.Grain;

    /// <summary>In the map file's order. Vehicles drive to the first one, which also has the bin site and the implements.</summary>
    public IReadOnlyList<FarmyardArea> Farmyards { get; }

    /// <summary>Where vehicles arrive at the first farmyard and leave it.</summary>
    internal VehiclePose YardPose { get; }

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

    internal EventQueue Events { get; }

    internal TravelGraph TravelGraph { get; }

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
        BringGroundUpToDate(ms);
        foreach (var vehicle in _vehicles) (vehicle.Activity as Emptying)?.Transfer.BringUpToDate(ms);
    }

    /// <summary>Applies a command now, or changes nothing and returns why it can't be.</summary>
    public string? Apply(Command command)
    {
        var refusal = command switch
        {
            VehicleCommand to => _vehicles.FirstOrDefault(v => v.Id == to.Vehicle) is { } vehicle ? Apply(to, vehicle) : $"There is no {to.Vehicle}.",
            JobCommand about => Field(about.Field) is { } field && field.Job(about.Job) is { } job ? Apply(about, field, job) : "The job is already done.",
            AddVehicle add => Apply(add),
            AddImplement add => Apply(add),
            _ => throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command)),
        };
        if (refusal is not null) return refusal;
        _commands.Add(new LoggedCommand(NowMs, command));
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
        var number = _vehicles.Count(v => v.Type.Id == type.Id) + 1;
        var tank = type.Tank is { } config ? new VehicleTank(new GrainContainer(config.CapacityGrams(_config.Grain)), config.UnloadGramsPerSecond) : null;
        _vehicles.Add(new Vehicle(this, new VehicleId(_vehicles.Count + 1), $"{type.Name} {number}", type, mounted, YardPose, TravelGraph.Yard, tank));
    }

    /// <summary>Adds an implement to the farm, kept in the first farmyard unless a vehicle starts with it.</summary>
    private Implement NewImplement(ImplementType type)
    {
        var implement = type.Create(_implements.Count(i => i.Implement.Type.Id == type.Id) + 1);
        _implements.Add(new FarmImplement(implement, type.Tank is { } tank ? new GrainContainer(tank.CapacityGrams(_config.Grain)) : null));
        return implement;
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
                // The receiver gets it first, so that a job is never without anybody in between.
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
                field.RemoveJob(job);
                foreach (var vehicle in _vehicles) vehicle.Remove(s => s is WorkField work && work.Job == job.Id);
                return null;
            default:
                throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command));
        }
    }

    internal Vehicle Vehicle(VehicleId id) => _vehicles[id.Value - 1];

    /// <summary>Tells the player about a vehicle on a field.</summary>
    internal void Raise(AlertKind kind, Vehicle vehicle, FieldId field) => _alerts.Add(new Alert(NowMs, kind, vehicle.Id, field, vehicle.Tank?.Grams ?? 0));

    /// <summary>The step added last, whether or not it is done.</summary>
    public StepId LastStep => new(_stepsAdded);

    internal StepId NextStep() => new(++_stepsAdded);

    internal JobId NextJob() => new(++_jobsAdded);

    /// <summary>A copy that goes on by itself. It can run on another thread.</summary>
    public FarmSimulation Copy() => new(this);

    /// <summary>A hash of the whole simulation state, for comparing runs.</summary>
    public ulong StateHash()
    {
        var hash = Ground.StateHash();
        foreach (var value in new long[] { NowMs, _stepsAdded, _jobsAdded, FarmyardGrain.Grams }.Concat(_fields.SelectMany(f => f.StateToHash())).Concat(_vehicles.SelectMany(v => v.StateToHash())).Concat(Implements.SelectMany(i => i.StateToHash().Prepend(ImplementTypes.TakeWhile(t => t.Id != i.Implement.Type.Id).Count()))))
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
    internal void RemoveUnusedJobs()
    {
        foreach (var field in _fields)
            for (var i = field.Jobs.Count - 1; i >= 0; i--)
                if (field.Jobs[i] is { IsStarted: false } job && !IsQueued(job)) field.RemoveJob(job);
    }

    private bool IsQueued(FieldJob job) => _vehicles.Any(v => v.Steps.Any(s => s is WorkField work && work.Job == job.Id));

    /// <summary>Whether a combine is still to do such work, or is just finishing it.</summary>
    internal bool IsHarvestQueued(Func<WorkField, bool> isSuch) => _vehicles.Any(v => v.Tank is not null
        && v.Steps.Any(s => s is WorkField work && isSuch(work) && (s == v.Steps[0] || Field(work.Field)!.Job(work.Job) is not null)));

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
