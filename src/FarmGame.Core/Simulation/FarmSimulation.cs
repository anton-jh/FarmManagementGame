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
    private readonly Vehicle[] _vehicles;
    private readonly List<LoggedCommand> _commands;
    private readonly List<Alert> _alerts = [];
    private readonly RoutePlanner _routes;
    private readonly PrototypeConfig _config;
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
        MountedImplements AtStart(VehicleConfig vehicle) => (vehicle.Attached ?? []).Aggregate(
            new MountedImplements(vehicle.MountPoints), (mounted, a) => mounted.With(config.Implements.First(i => i.Id == a.Implement), new MountPlace(a.Point)));
        _vehicles = config.Vehicles
            .Select((v, i) => new Vehicle(this, new VehicleId(i + 1), v.Name, v.Kind, AtStart(v), new DrivingSpeeds(v.RoadSpeedKmPerHour, v.FieldSpeedKmPerHour), YardPose, graph.Yard,
                v.Tank is { } tank ? new VehicleTank(new GrainContainer(tank.CapacityGrams(config.Grain)), tank.UnloadGramsPerSecond) : null))
            .ToArray();
        Implements = config.Implements
            .Select(implement => new FarmImplement(implement, implement.Tank is { } tank ? new GrainContainer(tank.CapacityGrams(config.Grain)) : null))
            .ToArray();
        Trailers = new FieldTrailers(this);
        Support = new JobSupport(this);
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
        Implements = other.Implements.Select(i => new FarmImplement(i)).ToArray();
        Trailers = new FieldTrailers(this);
        Support = new JobSupport(this);
        _vehicles = other._vehicles.Select(v => new Vehicle(v, this)).ToArray();
    }

    public WorldMap World { get; }

    public GroundLayer Ground { get; }

    public long NowMs => Events.NowMs;

    /// <summary>In the map file's order.</summary>
    public IReadOnlyList<FarmField> Fields => _fields;

    /// <summary>In the config's order.</summary>
    public IReadOnlyList<Vehicle> Vehicles => _vehicles;

    /// <summary>All implements, attached or not, in the config's order.</summary>
    public IReadOnlyList<FarmImplement> Implements { get; }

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

    /// <summary>How long attaching or detaching an implement takes in the farmyard.</summary>
    internal long ImplementChangeMs => (long)(_config.ImplementChangeMinutes * 60_000);

    /// <summary>Whether a vehicle has or is just attaching an implement.</summary>
    internal bool IsInUse(ImplementId id, Vehicle except) =>
        HolderOf(id) is { } holder && holder != except || _vehicles.Any(v => v != except && v.Activity is ChangingImplement { Step: AttachImplement attach } && attach.Implement == id);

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
            _ => throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command)),
        };
        if (refusal is not null) return refusal;
        _commands.Add(new LoggedCommand(NowMs, command));
        // Whatever the command set off right now has happened when this returns.
        AdvanceTo(NowMs);
        return null;
    }

    private string? Apply(VehicleCommand command, Vehicle vehicle)
    {
        const string stepIsGone = "The vehicle has already done this.";
        VehicleStep? StepWith(StepId id) => vehicle.Steps.FirstOrDefault(s => s.Id == id);
        switch (command)
        {
            case AddJob add:
                if (Field(add.Field) is not { } field) return $"There is no field {add.Field.Value}.";
                if (!TravelGraph.HasGround(add.Field)) return "No vehicle can drive on this field.";
                var added = new JobId(++_jobsAdded);
                field.AddJob(added, add.Start);
                vehicle.Add(new WorkField(NextStep(), add.Field, added, ValueList<ImplementId>.Empty));
                return null;
            case JoinJob join:
                if (Field(join.Field)?.Job(join.Job) is null) return "The job is already done.";
                vehicle.Add(new WorkField(NextStep(), join.Field, join.Job, ValueList<ImplementId>.Empty));
                return null;
            case AddDriveToFarmyard:
                vehicle.Add(new DriveToFarmyard(NextStep()));
                return null;
            case AddEmptyAtFarmyard:
                if (vehicle.Tank is null && vehicle.MountedBefore(vehicle.Steps.Count).Items.All(i => i.Implement.Tank is null)) return $"{vehicle.Name} has no tank or trailer.";
                vehicle.Add(new EmptyAtFarmyard(NextStep()));
                return null;
            case AddAttachImplement attach:
                if (Implement(attach.Implement)?.Implement is not { } implement) return $"There is no implement '{attach.Implement}'.";
                if (!implement.Fits.Contains(attach.Place.Point)) return $"{implement.Name} doesn't fit there.";
                var hasPlace = attach.Place.Carrier is { } carrier
                    ? carrier != implement.Id && Implement(carrier)?.Implement.Offers?.Contains(attach.Place.Point) == true
                    : vehicle.MountPoints.Contains(attach.Place.Point);
                if (!hasPlace) return $"{vehicle.Name} has nowhere to attach {implement.Name}.";
                vehicle.Add(new AttachImplement(NextStep(), implement.Id, attach.Place));
                return null;
            case AddDetachImplement detach:
                if (Implement(detach.Implement) is null) return $"There is no implement '{detach.Implement}'.";
                vehicle.Add(new DetachImplement(NextStep(), detach.Implement));
                return null;
            case AddLeaveTrailer leave:
                if (Implement(leave.Trailer)?.Implement is not { Tank: not null } trailer) return $"There is no trailer '{leave.Trailer}'.";
                if (!vehicle.MountedBefore(vehicle.Steps.Count).Has(trailer.Id)) return $"{vehicle.Name} won't have {trailer.Name} then.";
                if (ProblemWithSpot(leave.Field, leave.XPx, leave.YPx) is { } leaveProblem) return leaveProblem;
                vehicle.Add(new LeaveTrailer(NextStep(), trailer.Id, leave.Field, leave.XPx, leave.YPx));
                return null;
            case AddDriveToSpot drive:
                if (ProblemWithSpot(drive.Field, drive.XPx, drive.YPx) is { } driveProblem) return driveProblem;
                vehicle.Add(new DriveToSpot(NextStep(), drive.Field, drive.XPx, drive.YPx));
                return null;
            case AddSupportJob support:
                if (Field(support.Field)?.Job(support.Job) is null) return "The job is already done.";
                if (!IsHarvestQueued(w => w.Job == support.Job)) return "No combine is to work on this job.";
                if (vehicle.MountedBefore(vehicle.Steps.Count).Items.All(i => i.Implement.Tank is null)) return $"{vehicle.Name} won't have a trailer then.";
                vehicle.Add(new SupportJob(NextStep(), support.Field, support.Job));
                return null;
            case AddWaitForTrailer:
                if (vehicle.MountedBefore(vehicle.Steps.Count).Items.All(i => i.Implement.Tank is null)) return $"{vehicle.Name} won't have a trailer then.";
                if (vehicle.WaitingFieldAfterSteps() is not { } waitingField) return $"{vehicle.Name} has to drive to a spot on a field first.";
                vehicle.Add(new WaitForTrailer(NextStep(), waitingField));
                return null;
            case AddWaitUntil wait:
                if (wait.UntilMs <= NowMs) return "That time has passed.";
                vehicle.Add(new WaitUntil(NextStep(), wait.UntilMs));
                return null;
            case AddWaitForJob wait:
                if (Field(wait.Field)?.Job(wait.Job) is null) return "The job is already done.";
                vehicle.Add(new WaitForJob(NextStep(), wait.Field, wait.Job));
                return null;
            case RemoveStep remove:
                if (StepWith(remove.Step) is not { } removed) return stepIsGone;
                vehicle.Remove(s => s == removed);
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

    private string? ProblemWithSpot(FieldId id, double xPx, double yPx)
    {
        if (Field(id) is not { } field) return $"There is no field {id.Value}.";
        if (!TravelGraph.HasGround(id)) return "No vehicle can drive on this field.";
        return double.IsFinite(xPx) && double.IsFinite(yPx) && field.Has(xPx, yPx) ? null : "The spot isn't on the field.";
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

    private StepId NextStep() => new(++_stepsAdded);

    /// <summary>A copy that goes on by itself. It can run on another thread.</summary>
    public FarmSimulation Copy() => new(this);

    /// <summary>A hash of the whole simulation state, for comparing runs.</summary>
    public ulong StateHash()
    {
        var hash = Ground.StateHash();
        foreach (var value in new long[] { NowMs, _stepsAdded, _jobsAdded, FarmyardGrain.Grams }.Concat(_fields.SelectMany(f => f.StateToHash())).Concat(_vehicles.SelectMany(v => v.StateToHash())).Concat(Implements.SelectMany(i => i.StateToHash())))
            hash = (hash ^ (ulong)value) * 1099511628211UL;
        return hash;
    }

    /// <summary>Finds routes for the crops standing now.</summary>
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
