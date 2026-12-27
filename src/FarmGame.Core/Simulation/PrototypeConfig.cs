using System.Text.Json;
using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>One step of the yearly round a field goes through.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(WorkStep), "work")]
[JsonDerivedType(typeof(GrowStep), "grow")]
public abstract record CycleStep;

/// <summary>A vehicle works the whole field with an implement.</summary>
public sealed record WorkStep(ImplementId Implement) : CycleStep;

/// <summary>Nothing happens for a while, then every pixel turns into <paramref name="Becomes"/>.</summary>
public sealed record GrowStep(double Hours, GroundCover Becomes) : CycleStep;

/// <summary>A vehicle and the one implement it always works with.</summary>
public sealed record VehicleConfig(string Name, ImplementId Implement);

/// <summary>
/// What the prototype farm does: its vehicles and the round every worked field repeats. A stand-in for player
/// decisions and the crop model.
/// </summary>
/// <param name="StartDate">The calendar date the simulation starts on, at midnight. Only shown; nothing depends on the season yet.</param>
/// <param name="PlanAheadDays">How far ahead work is planned. It doesn't change what is planned.</param>
public sealed record PrototypeConfig(
    DateOnly StartDate, int PlanAheadDays, int WorkedFields, double MinFieldHectares, ValueList<Implement> Implements, ValueList<VehicleConfig> Vehicles, ValueList<CycleStep> Cycle)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowOutOfOrderMetadataProperties = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <param name="source">The file's name, for errors.</param>
    /// <exception cref="InvalidDataException">The config is invalid; the message names the file and the value.</exception>
    public static PrototypeConfig Parse(string json, string source)
    {
        PrototypeConfig config;
        try
        {
            config = JsonSerializer.Deserialize<PrototypeConfig>(json, JsonOptions) ?? throw new InvalidDataException($"{source}: the file is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{source}: {ex.Message}", ex);
        }
        if (config.Validate() is { } error) throw new InvalidDataException($"{source}: {error}");
        return config;
    }

    public Implement Implement(ImplementId id) => Implements.First(i => i.Id == id);

    private string? Validate()
    {
        if (PlanAheadDays is < 0 or > 3650) return $"'planAheadDays' must be from 0 to 3650, got {PlanAheadDays}.";
        if (WorkedFields < 0) return $"'workedFields' can't be negative, got {WorkedFields}.";
        foreach (var implement in Implements)
        {
            if (Implements.Count(i => i.Id == implement.Id) > 1) return $"there are two implements called '{implement.Id}'.";
            if (!IsPositive(implement.WorkingWidthMetres)) return $"'{implement.Id}' must have a positive 'workingWidthMetres', got {implement.WorkingWidthMetres}.";
            if (!IsPositive(implement.SpeedKmPerHour)) return $"'{implement.Id}' must have a positive 'speedKmPerHour', got {implement.SpeedKmPerHour}.";
            if (!IsPositive(implement.TurnSeconds)) return $"'{implement.Id}' must have a positive 'turnSeconds', got {implement.TurnSeconds}.";
            if (implement.Leaves == GroundCover.Unfarmed) return $"'{implement.Id}' can't leave a field 'unfarmed'.";
        }
        foreach (var vehicle in Vehicles)
        {
            if (string.IsNullOrWhiteSpace(vehicle.Name)) return "'vehicles' has a vehicle without a 'name'.";
            if (Vehicles.Count(m => m.Name == vehicle.Name) > 1) return $"there are two vehicles called '{vehicle.Name}'.";
            if (Implements.All(i => i.Id != vehicle.Implement)) return $"'{vehicle.Name}' uses an implement that doesn't exist: '{vehicle.Implement}'.";
        }
        if (Cycle.Count == 0) return "'cycle' has no steps.";
        foreach (var step in Cycle)
        {
            switch (step)
            {
                case WorkStep work when Implements.All(i => i.Id != work.Implement): return $"'cycle' uses an implement that doesn't exist: '{work.Implement}'.";
                case WorkStep work when Vehicles.All(m => m.Implement != work.Implement): return $"'cycle' uses '{work.Implement}', but no vehicle has it.";
                case GrowStep grow when !IsPositive(grow.Hours): return $"'cycle' has a step with 'hours' {grow.Hours}; it must be positive.";
                case GrowStep { Becomes: GroundCover.Unfarmed }: return "'cycle' can't turn a field 'unfarmed'.";
            }
        }
        return null;
    }

    private static bool IsPositive(double value) => value > 0 && double.IsFinite(value);
}
