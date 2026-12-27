using System.Text.Json;
using FarmGame.Core.Collections;
using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>Once a whole field has a cover, it turns into another one after a while. Stands in for the crop model.</summary>
public sealed record GrowthRule(GroundCover From, double Hours, GroundCover Becomes);

/// <param name="BuiltIn">What it works with if it can't attach implements, like a combine; null for a tractor.</param>
public sealed record VehicleConfig(string Name, double RoadSpeedKmPerHour, double FieldSpeedKmPerHour, Implement? BuiltIn = null);

/// <summary>What the prototype farm has and how its fields and vehicles behave.</summary>
/// <param name="StartDate">The calendar date the simulation starts on, at midnight. Only shown; nothing depends on the season yet.</param>
/// <param name="ForecastDays">How far ahead the forecast looks. It doesn't change what happens.</param>
/// <param name="Implements">Every implement the farm has for its tractors. They start in the farmyard.</param>
/// <param name="StartCovers">What the fields start with, taken in turn by field number.</param>
public sealed record PrototypeConfig(
    DateOnly StartDate, int ForecastDays, DrivingRules Driving, ValueList<Implement> Implements, ValueList<VehicleConfig> Vehicles, ValueList<GroundCover> StartCovers, ValueList<GrowthRule> Growth)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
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

    private string? Validate()
    {
        if (ForecastDays is < 1 or > 3650) return $"'forecastDays' must be from 1 to 3650, got {ForecastDays}.";
        foreach (var (name, weight) in new[] { ("fieldWeight", Driving.FieldWeight), ("awayFromHeadlandWeight", Driving.AwayFromHeadlandWeight), ("standingCropWeight", Driving.StandingCropWeight) })
            if (!(weight >= 1) || !double.IsFinite(weight)) return $"'driving' must have a '{name}' of at least 1, got {weight}.";
        if (!IsPositive(Driving.HeadlandMetres)) return $"'driving' must have a positive 'headlandMetres', got {Driving.HeadlandMetres}.";
        var implements = Implements.Concat(Vehicles.Select(v => v.BuiltIn).OfType<Implement>()).ToList();
        foreach (var implement in implements)
        {
            if (implements.Count(i => i.Id == implement.Id) > 1) return $"there are two implements called '{implement.Id}'.";
            if (!IsPositive(implement.WorkingWidthMetres)) return $"'{implement.Id}' must have a positive 'workingWidthMetres', got {implement.WorkingWidthMetres}.";
            if (!IsPositive(implement.SpeedKmPerHour)) return $"'{implement.Id}' must have a positive 'speedKmPerHour', got {implement.SpeedKmPerHour}.";
            if (!IsPositive(implement.TurnSeconds)) return $"'{implement.Id}' must have a positive 'turnSeconds', got {implement.TurnSeconds}.";
            if (implement.Leaves == GroundCover.Unfarmed) return $"'{implement.Id}' can't leave a field 'unfarmed'.";
            if (implement.WorksOn.Count == 0) return $"'{implement.Id}' has nothing in 'worksOn'.";
            if (implement.WorksOn.Contains(GroundCover.Unfarmed)) return $"'{implement.Id}' can't work 'unfarmed' ground.";
            if (implement.WorksOn.Contains(implement.Leaves)) return $"'{implement.Id}' can't work the ground it leaves, or it would never be done.";
        }
        foreach (var vehicle in Vehicles)
        {
            if (string.IsNullOrWhiteSpace(vehicle.Name)) return "'vehicles' has a vehicle without a 'name'.";
            if (Vehicles.Count(m => m.Name == vehicle.Name) > 1) return $"there are two vehicles called '{vehicle.Name}'.";
            if (!IsPositive(vehicle.FieldSpeedKmPerHour)) return $"'{vehicle.Name}' must have a positive 'fieldSpeedKmPerHour', got {vehicle.FieldSpeedKmPerHour}.";
            if (!(vehicle.RoadSpeedKmPerHour >= vehicle.FieldSpeedKmPerHour) || !double.IsFinite(vehicle.RoadSpeedKmPerHour))
                return $"'{vehicle.Name}' must have a 'roadSpeedKmPerHour' no lower than its field speed, got {vehicle.RoadSpeedKmPerHour}.";
        }
        if (StartCovers.Count == 0) return "'startCovers' is empty.";
        if (StartCovers.Contains(GroundCover.Unfarmed)) return "'startCovers' can't have a field start 'unfarmed'.";
        foreach (var rule in Growth)
        {
            if (Growth.Count(r => r.From == rule.From) > 1) return $"'growth' has two rules from '{rule.From}'.";
            if (!IsPositive(rule.Hours)) return $"'growth' has a rule with 'hours' {rule.Hours}; it must be positive.";
            if (rule.From == GroundCover.Unfarmed || rule.Becomes == GroundCover.Unfarmed) return "'growth' can't use 'unfarmed'.";
        }
        return null;
    }

    private static bool IsPositive(double value) => value > 0 && double.IsFinite(value);
}
