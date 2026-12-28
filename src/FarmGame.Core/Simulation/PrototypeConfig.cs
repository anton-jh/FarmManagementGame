using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>Once a whole field has a cover, it turns into another one after a while. Stands in for the crop model.</summary>
public sealed record GrowthRule(GroundCover From, double Hours, GroundCover Becomes);

/// <summary>What a vehicle looks like. What it can do depends on its mounting points alone.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<VehicleKind>))]
public enum VehicleKind
{
    [JsonStringEnumMemberName("tractor")] Tractor,
    [JsonStringEnumMemberName("combine")] Combine,
}

/// <param name="MountPoints">From front to back.</param>
/// <param name="Attached">What it starts with, each at the vehicle's mounting point.</param>
/// <param name="Tank">Where it puts the grain it cuts. Every vehicle that can have a header needs one.</param>
public sealed record VehicleConfig(
    string Name, VehicleKind Kind, double RoadSpeedKmPerHour, double FieldSpeedKmPerHour, ValueList<MountPoint> MountPoints, ValueList<AttachedConfig>? Attached = null, TankConfig? Tank = null);

public sealed record AttachedConfig(ImplementId Implement, MountPoint Point);

/// <summary>What the prototype farm has and how its fields and vehicles behave.</summary>
/// <param name="StartDate">The calendar date the simulation starts on, at midnight. Only shown; nothing depends on the season yet.</param>
/// <param name="ForecastDays">How far ahead the forecast looks. It doesn't change what happens.</param>
/// <param name="Implements">Every implement the farm has. Those no vehicle starts with are in the farmyard.</param>
/// <param name="StartCovers">What the fields start with, taken in turn by field number.</param>
public sealed record PrototypeConfig(
    DateOnly StartDate, int ForecastDays, DrivingRules Driving, GrainConfig Grain, ValueList<Implement> Implements, ValueList<VehicleConfig> Vehicles, ValueList<GroundCover> StartCovers, ValueList<GrowthRule> Growth)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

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

    /// <summary>A tank has to hold the grain of this many metres of travel, so that a combine always gets on.</summary>
    private const double SmallestTankMetres = 10;

    private double WidestCutMetres => Implements.Where(i => i.Kind == ImplementKind.Harvesting).Select(i => i.WorkingWidthMetres).DefaultIfEmpty().Max();

    private string? Validate()
    {
        if (ForecastDays is < 1 or > 3650) return $"'forecastDays' must be from 1 to 3650, got {ForecastDays.ToString(Inv)}.";
        foreach (var (name, weight) in new[] { ("fieldWeight", Driving.FieldWeight), ("awayFromHeadlandWeight", Driving.AwayFromHeadlandWeight), ("standingCropWeight", Driving.StandingCropWeight) })
            if (!(weight >= 1) || !double.IsFinite(weight)) return $"'driving' must have a '{name}' of at least 1, got {weight.ToString(Inv)}.";
        if (!IsPositive(Driving.HeadlandMetres)) return $"'driving' must have a positive 'headlandMetres', got {Driving.HeadlandMetres.ToString(Inv)}.";
        if (!IsPositive(Grain.YieldKgPerHa)) return $"'grain' must have a positive 'yieldKgPerHa', got {Grain.YieldKgPerHa.ToString(Inv)}.";
        if (!IsPositive(Grain.KgPerCubicMetre)) return $"'grain' must have a positive 'kgPerCubicMetre', got {Grain.KgPerCubicMetre.ToString(Inv)}.";
        foreach (var implement in Implements)
        {
            if (Implements.Count(i => i.Id == implement.Id) > 1) return $"there are two implements called '{implement.Id}'.";
            if (!IsPositive(implement.WorkingWidthMetres)) return $"'{implement.Id}' must have a positive 'workingWidthMetres', got {implement.WorkingWidthMetres.ToString(Inv)}.";
            if (!IsPositive(implement.SpeedKmPerHour)) return $"'{implement.Id}' must have a positive 'speedKmPerHour', got {implement.SpeedKmPerHour.ToString(Inv)}.";
            if (!IsPositive(implement.MinSpeedKmPerHour) || implement.MinSpeedKmPerHour > implement.SpeedKmPerHour)
                return $"'{implement.Id}' must have a positive 'minSpeedKmPerHour' no higher than its speed, got {implement.MinSpeedKmPerHour.ToString(Inv)}.";
            if (!IsPositive(implement.TurnSeconds)) return $"'{implement.Id}' must have a positive 'turnSeconds', got {implement.TurnSeconds.ToString(Inv)}.";
            if (implement.Leaves == GroundCover.Unfarmed) return $"'{implement.Id}' can't leave a field 'unfarmed'.";
            if (implement.WorksOn.Count == 0) return $"'{implement.Id}' has nothing in 'worksOn'.";
            if (implement.WorksOn.Contains(GroundCover.Unfarmed)) return $"'{implement.Id}' can't work 'unfarmed' ground.";
            if (implement.PassesOver?.Contains(GroundCover.Unfarmed) == true) return $"'{implement.Id}' can't pass over 'unfarmed' ground.";
            if (implement.PassesOver?.Any(implement.WorksOn.Contains) == true) return $"'{implement.Id}' has the same ground in 'worksOn' and 'passesOver'.";
            if (implement.Fits.Count == 0) return $"'{implement.Id}' has nothing in 'fits'.";
            if (implement.Kind == ImplementKind.Harvesting && implement.Fits.Any(p => p != MountPoint.Header)) return $"'{implement.Id}' harvests, so it can only fit a 'header' mounting point.";
            if (implement.Offers?.Contains(MountPoint.Header) == true) return $"'{implement.Id}' can't have 'header' in 'offers'.";
            if (implement.Offers is { } offers && offers.Distinct().Count() < offers.Count) return $"'{implement.Id}' has the same mounting point twice in 'offers'.";
        }
        foreach (var vehicle in Vehicles)
        {
            if (string.IsNullOrWhiteSpace(vehicle.Name)) return "'vehicles' has a vehicle without a 'name'.";
            if (Vehicles.Count(m => m.Name == vehicle.Name) > 1) return $"there are two vehicles called '{vehicle.Name}'.";
            if (!IsPositive(vehicle.FieldSpeedKmPerHour)) return $"'{vehicle.Name}' must have a positive 'fieldSpeedKmPerHour', got {vehicle.FieldSpeedKmPerHour.ToString(Inv)}.";
            if (!(vehicle.RoadSpeedKmPerHour >= vehicle.FieldSpeedKmPerHour) || !double.IsFinite(vehicle.RoadSpeedKmPerHour))
                return $"'{vehicle.Name}' must have a 'roadSpeedKmPerHour' no lower than its field speed, got {vehicle.RoadSpeedKmPerHour.ToString(Inv)}.";
            if (vehicle.MountPoints.Distinct().Count() < vehicle.MountPoints.Count) return $"'{vehicle.Name}' has the same mounting point twice in 'mountPoints'.";
            if (vehicle.Tank is null && vehicle.MountPoints.Contains(MountPoint.Header)) return $"'{vehicle.Name}' has a header mounting point and needs a 'tank'.";
            if (vehicle.Tank is { } tank)
            {
                if (!IsPositive(tank.CapacityLitres)) return $"'{vehicle.Name}' must have a tank with a positive 'capacityLitres', got {tank.CapacityLitres.ToString(Inv)}.";
                if (!IsPositive(tank.CapacityKg)) return $"'{vehicle.Name}' must have a tank with a positive 'capacityKg', got {tank.CapacityKg.ToString(Inv)}.";
                if (!(tank.UnloadKgPerSecond >= 0.001) || !double.IsFinite(tank.UnloadKgPerSecond)) return $"'{vehicle.Name}' must have a tank with an 'unloadKgPerSecond' of at least 0.001, got {tank.UnloadKgPerSecond.ToString(Inv)}.";
                if (tank.CapacityGrams(Grain) < WidestCutMetres * SmallestTankMetres * Grain.GramsPerPixel(1)) return $"'{vehicle.Name}' has a tank that is too small for {SmallestTankMetres.ToString(Inv)} m of harvest.";
            }
            foreach (var (id, point) in vehicle.Attached ?? [])
            {
                if (Implements.FirstOrDefault(i => i.Id == id) is not { } implement) return $"'{vehicle.Name}' starts with an implement that doesn't exist: '{id}'.";
                if (!vehicle.MountPoints.Contains(point) || !implement.Fits.Contains(point)) return $"'{vehicle.Name}' can't start with '{id}' at that mounting point.";
                if (Vehicles.SelectMany(v => v.Attached ?? []).Count(a => a.Implement == id) > 1) return $"'{id}' is attached twice.";
                if (vehicle.Attached!.Count(a => a.Point == point) > 1) return $"'{vehicle.Name}' starts with two implements at the same mounting point.";
            }
        }
        if (StartCovers.Count == 0) return "'startCovers' is empty.";
        if (StartCovers.Contains(GroundCover.Unfarmed)) return "'startCovers' can't have a field start 'unfarmed'.";
        foreach (var rule in Growth)
        {
            if (Growth.Count(r => r.From == rule.From) > 1) return $"'growth' has two rules from '{rule.From}'.";
            if (!IsPositive(rule.Hours)) return $"'growth' has a rule with 'hours' {rule.Hours.ToString(Inv)}; it must be positive.";
            if (rule.From == GroundCover.RipeCrop) return "'growth' can't have a rule from 'ripeCrop', which is ready to harvest.";
            if (rule.From == GroundCover.Unfarmed || rule.Becomes == GroundCover.Unfarmed) return "'growth' can't use 'unfarmed'.";
        }
        return null;
    }

    private static bool IsPositive(double value) => value > 0 && double.IsFinite(value);
}
