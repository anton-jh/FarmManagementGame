using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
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
    private const double SpacingMetres = 14;

    private readonly FarmField[] _fields;
    private readonly Dictionary<FieldId, FarmField> _fieldsById;
    private readonly Vehicle[] _vehicles;
    private readonly List<LoggedCommand> _commands;
    private readonly RoutePlanner _routes;
    private readonly PrototypeConfig _config;
    private int _stepsAdded;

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

        _fields = map.Fields.Fields
            .Select(f => new FarmField(this, f, config.StartCovers[f.Field.Id.Value % config.StartCovers.Count], config.Growth))
            .ToArray();
        _fieldsById = _fields.ToDictionary(f => f.Pixels.Field.Id);

        // The vehicles are parked in a row at the first farmyard, with the implements in a row of their own.
        var yard = map.Definition.Roads().Node(map.Definition.Farmyards[0].Node).Position;
        VehiclePose Spot(int row, int place) => new(yard.X + place * SpacingMetres / World.MetresPerPixel, yard.Y + row * SpacingMetres / World.MetresPerPixel, 0, -1, false);
        _vehicles = config.Vehicles
            .Select((v, i) => new Vehicle(this, new VehicleId(i + 1), v.Name, v.BuiltIn, new DrivingSpeeds(v.RoadSpeedKmPerHour, v.FieldSpeedKmPerHour), Spot(0, i), graph.Yard))
            .ToArray();
        Implements = config.Implements.Select((implement, i) => new FarmImplement(implement, Spot(1, i))).ToArray();
    }

    private FarmSimulation(FarmSimulation other)
    {
        _config = other._config;
        World = other.World;
        Ground = other.Ground.Copy();
        Events = new EventQueue(other.NowMs);
        TravelGraph = other.TravelGraph;
        _routes = new RoutePlanner(TravelGraph, _config.Driving, Ground);
        _commands = [.. other._commands];
        _stepsAdded = other._stepsAdded;
        _fields = other._fields.Select(f => new FarmField(f, this)).ToArray();
        _fieldsById = _fields.ToDictionary(f => f.Pixels.Field.Id);
        Implements = other.Implements;
        _vehicles = other._vehicles.Select(v => new Vehicle(v, this)).ToArray();
    }

    public WorldMap World { get; }

    public GroundLayer Ground { get; }

    public long NowMs => Events.NowMs;

    /// <summary>In the map file's order.</summary>
    public IReadOnlyList<FarmField> Fields => _fields;

    /// <summary>In the config's order.</summary>
    public IReadOnlyList<Vehicle> Vehicles => _vehicles;

    /// <summary>The implements tractors can attach, in the config's order.</summary>
    public IReadOnlyList<FarmImplement> Implements { get; }

    /// <summary>Every command applied so far. Starting again and applying them at their times gives the same state.</summary>
    public IReadOnlyList<LoggedCommand> Commands => _commands;

    /// <summary>How far ahead the forecast looks.</summary>
    public long ForecastMs => _config.ForecastDays * 86_400_000L;

    internal EventQueue Events { get; }

    internal TravelGraph TravelGraph { get; }

    /// <summary>Called when a vehicle has begun something else, for the forecast to write down.</summary>
    internal Action<Vehicle>? ActivityBegan { get; set; }

    public FarmField? Field(FieldId id) => _fieldsById.GetValueOrDefault(id);

    public FarmImplement? Implement(ImplementId id) => Implements.FirstOrDefault(i => i.Implement.Id == id);

    /// <summary>The vehicle an implement is attached to, or null if it is in its place in the farmyard.</summary>
    public Vehicle? HolderOf(ImplementId id)
    {
        foreach (var vehicle in _vehicles)
            if (vehicle.Implement is { } implement && implement.Id == id) return vehicle;
        return null;
    }

    /// <summary>The calendar's date and time at a simulation time.</summary>
    public DateTime DateAt(long ms) => _config.StartDate.ToDateTime(TimeOnly.MinValue).AddTicks(ms * TimeSpan.TicksPerMillisecond);

    /// <summary>Runs the simulation up to and including <paramref name="ms"/>.</summary>
    public void AdvanceTo(long ms)
    {
        Events.AdvanceTo(ms);
        BringGroundUpToDate(ms);
    }

    /// <summary>Applies a command now, or changes nothing and returns why it can't be.</summary>
    public string? Apply(Command command)
    {
        if (_vehicles.FirstOrDefault(v => v.Id == command.Vehicle) is not { } vehicle) return $"There is no {command.Vehicle}.";
        VehicleStep? StepWith(StepId id) => vehicle.Steps.FirstOrDefault(s => s.Id == id);
        const string stepIsGone = "The vehicle has already done this.";
        Action apply;
        switch (command)
        {
            case AddFieldWork add:
                if (Field(add.Field) is null) return $"There is no field {add.Field.Value}.";
                if (!TravelGraph.HasGround(add.Field)) return "No vehicle can drive on this field.";
                if (vehicle.BuiltIn is { } builtIn && builtIn.Kind != add.Kind) return $"{vehicle.Name} can't do this kind of work.";
                apply = () => vehicle.Add(new WorkField(new StepId(++_stepsAdded), add.Field, add.Kind));
                break;
            case AddDriveToFarmyard:
                apply = () => vehicle.Add(new DriveToFarmyard(new StepId(++_stepsAdded)));
                break;
            case AddAttachImplement attach:
                if (vehicle.BuiltIn is not null) return $"{vehicle.Name} can't attach implements.";
                if (Implement(attach.Implement) is null) return $"There is no implement '{attach.Implement}'.";
                apply = () => vehicle.Add(new AttachImplement(new StepId(++_stepsAdded), attach.Implement));
                break;
            case AddDetachImplement:
                if (vehicle.BuiltIn is not null) return $"{vehicle.Name} can't detach its implement.";
                apply = () => vehicle.Add(new DetachImplement(new StepId(++_stepsAdded)));
                break;
            case RemoveStep remove:
                if (StepWith(remove.Step) is not { } removed) return stepIsGone;
                apply = () => vehicle.Move(removed, null);
                break;
            case MoveStep move:
                if (StepWith(move.Step) is not { } moved) return stepIsGone;
                if (move.Position < 0 || move.Position >= vehicle.Steps.Count) return $"The queue has no place {move.Position}.";
                apply = () => vehicle.Move(moved, move.Position);
                break;
            default:
                throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command));
        }
        apply();
        _commands.Add(new LoggedCommand(NowMs, command));
        // Whatever the command set off right now has happened when this returns.
        AdvanceTo(NowMs);
        return null;
    }

    /// <summary>A copy that goes on by itself. It can run on another thread.</summary>
    public FarmSimulation Copy() => new(this);

    /// <summary>A hash of the whole simulation state, for comparing runs.</summary>
    public ulong StateHash()
    {
        var hash = Ground.StateHash();
        foreach (var value in new long[] { NowMs, _stepsAdded }.Concat(_fields.SelectMany(f => f.StateToHash())).Concat(_vehicles.SelectMany(v => v.StateToHash())))
            hash = (hash ^ (ulong)value) * 1099511628211UL;
        return hash;
    }

    /// <summary>Finds routes for the crops standing now.</summary>
    internal RoutePlanner Routes(long nowMs)
    {
        BringGroundUpToDate(nowMs);
        return _routes;
    }

    /// <summary>Lets vehicles that wait look again, if this concerns their step.</summary>
    internal void WakeVehiclesWaitingFor(Func<VehicleStep, bool> concerns)
    {
        foreach (var vehicle in _vehicles)
            if (vehicle.Activity is Standing { Step: { } step } && concerns(step)) Events.Schedule(NowMs, vehicle);
    }

    private void BringGroundUpToDate(long nowMs)
    {
        foreach (var field in _fields) field.Job?.BringUpToDate(nowMs);
    }
}
