using System.Globalization;
using System.Text.Json;
using FarmGame.Core.Collections;
using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>Once a whole field has a cover, it turns into another one after a while. Stands in for the crop model.</summary>
public sealed record GrowthRule(GroundCover From, double Hours, GroundCover Becomes);

/// <summary>What the prototype farm has and how its fields and vehicles behave.</summary>
/// <param name="StartDate">The calendar date the simulation starts on, at midnight. Only shown; nothing depends on the season yet.</param>
/// <param name="ForecastDays">How far ahead the forecast looks. It doesn't change what happens.</param>
/// <param name="ImplementTypes">Every type of implement there is.</param>
/// <param name="VehicleTypes">Every type of vehicle there is.</param>
/// <param name="Start">What the farm has at the start.</param>
/// <param name="BlockedAlertMinutes">How long something may stand in a vehicle's way before the player is alerted.</param>
/// <param name="LongWaitMinutes">How long a vehicle has to wait for copied work before the player is told. It doesn't change what happens.</param>
/// <param name="Support">How combines and trailers meet.</param>
/// <param name="BinSite">How vehicles take turns to unload.</param>
/// <param name="StartCovers">What the fields start with, taken in turn by field number.</param>
public sealed record PrototypeConfig(
    DateOnly StartDate, int ForecastDays, DrivingRules Driving, GrainConfig Grain, ValueList<ImplementType> ImplementTypes, ValueList<VehicleType> VehicleTypes, FarmStart Start, ValueList<GroundCover> StartCovers, ValueList<GrowthRule> Growth, double BlockedAlertMinutes, double LongWaitMinutes, SupportConfig Support, BinSiteConfig BinSite)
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

    private double WidestCutMetres => ImplementTypes.Where(i => i.Kind == ImplementKind.Harvesting).Select(i => i.Work?.WorkingWidthMetres ?? 0).DefaultIfEmpty().Max();

    private string? Validate()
    {
        if (ForecastDays is < 1 or > 3650) return $"'forecastDays' must be from 1 to 3650, got {ForecastDays.ToString(Inv)}.";
        foreach (var (name, weight) in new[] { ("fieldWeight", Driving.FieldWeight), ("awayFromHeadlandWeight", Driving.AwayFromHeadlandWeight), ("supportStandingCropWeight", Driving.SupportStandingCropWeight) })
            if (!(weight >= 1) || !double.IsFinite(weight)) return $"'driving' must have a '{name}' of at least 1, got {weight.ToString(Inv)}.";
        foreach (var cover in Enum.GetValues<GroundCover>())
            if (cover != GroundCover.Unfarmed && Driving.GroundWeights.Of(cover) is var weight && (!(weight >= 1) || !double.IsFinite(weight)))
                return $"'groundWeights' must have a '{JsonNamingPolicy.CamelCase.ConvertName(cover.ToString())}' of at least 1, got {weight.ToString(Inv)}.";
        if (!IsPositive(Driving.HeadlandMetres)) return $"'driving' must have a positive 'headlandMetres', got {Driving.HeadlandMetres.ToString(Inv)}.";
        if (!IsPositive(Grain.YieldKgPerHa)) return $"'grain' must have a positive 'yieldKgPerHa', got {Grain.YieldKgPerHa.ToString(Inv)}.";
        if (!IsPositive(Grain.KgPerCubicMetre)) return $"'grain' must have a positive 'kgPerCubicMetre', got {Grain.KgPerCubicMetre.ToString(Inv)}.";
        foreach (var implement in ImplementTypes)
        {
            if (string.IsNullOrWhiteSpace(implement.Name)) return $"'{implement.Id}' has no 'name'.";
            if (ImplementTypes.Count(i => i.Id == implement.Id) > 1) return $"there are two implement types with the ID '{implement.Id}'.";
            if (ImplementTypes.Count(i => i.Name == implement.Name) > 1) return $"there are two implement types called '{implement.Name}'.";
            if ((implement.Work is null) != (implement.Kind == ImplementKind.Trailer)) return $"'{implement.Id}' must have 'work', unless it is a 'trailer'.";
            if ((implement.Tank is not null) != (implement.Kind == ImplementKind.Trailer)) return $"'{implement.Id}' must have a 'tank' if it is a 'trailer', and only then.";
            if ((implement.Shape == ImplementShape.Trailer) != (implement.Kind == ImplementKind.Trailer)) return $"'{implement.Id}' must have the 'shape' of a 'trailer' if it is one, and only then.";
            if (implement.Tank is { } load && ProblemWith(load, implement.Id.Value) is { } problem) return problem;
            if (implement.Work is { } work)
            {
                if (!IsPositive(work.WorkingWidthMetres)) return $"'{implement.Id}' must have a positive 'workingWidthMetres', got {work.WorkingWidthMetres.ToString(Inv)}.";
                if (!IsPositive(work.SpeedKmPerHour)) return $"'{implement.Id}' must have a positive 'speedKmPerHour', got {work.SpeedKmPerHour.ToString(Inv)}.";
                if (!IsPositive(work.MinSpeedKmPerHour) || work.MinSpeedKmPerHour > work.SpeedKmPerHour)
                    return $"'{implement.Id}' must have a positive 'minSpeedKmPerHour' no higher than its speed, got {work.MinSpeedKmPerHour.ToString(Inv)}.";
                if (!IsPositive(work.TurnSeconds)) return $"'{implement.Id}' must have a positive 'turnSeconds', got {work.TurnSeconds.ToString(Inv)}.";
                if (work.Leaves == GroundCover.Unfarmed) return $"'{implement.Id}' can't leave a field 'unfarmed'.";
                if (work.WorksOn.Count == 0) return $"'{implement.Id}' has nothing in 'worksOn'.";
                if (work.WorksOn.Contains(GroundCover.Unfarmed)) return $"'{implement.Id}' can't work 'unfarmed' ground.";
                if (work.PassesOver?.Contains(GroundCover.Unfarmed) == true) return $"'{implement.Id}' can't pass over 'unfarmed' ground.";
                if (work.PassesOver?.Any(work.WorksOn.Contains) == true) return $"'{implement.Id}' has the same ground in 'worksOn' and 'passesOver'.";
            }
            if (!(implement.ChangeSeconds >= 0) || !double.IsFinite(implement.ChangeSeconds)) return $"'{implement.Id}' can't have a negative 'changeSeconds', got {implement.ChangeSeconds.ToString(Inv)}.";
            if (implement.Fits.Count == 0) return $"'{implement.Id}' has nothing in 'fits'.";
            if (implement.Kind == ImplementKind.Harvesting && implement.Fits.Any(p => p != MountPoint.Header)) return $"'{implement.Id}' harvests, so it can only fit a 'header' mounting point.";
            if (implement.Offers?.Contains(MountPoint.Header) == true) return $"'{implement.Id}' can't have 'header' in 'offers'.";
            if (implement.Offers is { } offers && offers.Distinct().Count() < offers.Count) return $"'{implement.Id}' has the same mounting point twice in 'offers'.";
        }
        foreach (var vehicle in VehicleTypes)
        {
            if (string.IsNullOrWhiteSpace(vehicle.Name)) return $"'{vehicle.Id}' has no 'name'.";
            if (VehicleTypes.Count(v => v.Id == vehicle.Id) > 1) return $"there are two vehicle types with the ID '{vehicle.Id}'.";
            if (VehicleTypes.Count(v => v.Name == vehicle.Name) > 1) return $"there are two vehicle types called '{vehicle.Name}'.";
            if (!IsPositive(vehicle.FieldSpeedKmPerHour)) return $"'{vehicle.Id}' must have a positive 'fieldSpeedKmPerHour', got {vehicle.FieldSpeedKmPerHour.ToString(Inv)}.";
            if (!(vehicle.RoadSpeedKmPerHour >= vehicle.FieldSpeedKmPerHour) || !double.IsFinite(vehicle.RoadSpeedKmPerHour))
                return $"'{vehicle.Id}' must have a 'roadSpeedKmPerHour' no lower than its field speed, got {vehicle.RoadSpeedKmPerHour.ToString(Inv)}.";
            if (vehicle.MountPoints.Distinct().Count() < vehicle.MountPoints.Count) return $"'{vehicle.Id}' has the same mounting point twice in 'mountPoints'.";
            if (vehicle.Tank is null && vehicle.MountPoints.Contains(MountPoint.Header)) return $"'{vehicle.Id}' has a header mounting point and needs a 'tank'.";
            if (vehicle.Tank is { } tank && ProblemWith(tank, vehicle.Id.Value) is { } tankProblem) return tankProblem;
        }
        if (ProblemWith(Start) is { } startProblem) return startProblem;
        if (!IsPositive(Support.BesideMetres) || Support.BesideMetres <= WidestCutMetres / 2) return $"'support' must have 'besideMetres' of more than half the widest header, got {Support.BesideMetres.ToString(Inv)}.";
        if (!IsPositive(Support.BehindMetres)) return $"'support' must have a positive 'behindMetres', got {Support.BehindMetres.ToString(Inv)}.";
        if (Support.GapPasses < 1) return $"'support' must have 'gapPasses' of at least 1, got {Support.GapPasses.ToString(Inv)}.";
        if (!(Support.FullShare > 0.5) || Support.FullShare > 1) return $"'support' must have a 'fullShare' above 0.5 and up to 1, got {Support.FullShare.ToString(Inv)}.";
        if (BinSite.VehiclesAtOnce < 1) return $"'binSite' must have 'vehiclesAtOnce' of at least 1, got {BinSite.VehiclesAtOnce.ToString(Inv)}.";
        if (!IsPositive(BinSite.MetresPerVehicle)) return $"'binSite' must have a positive 'metresPerVehicle', got {BinSite.MetresPerVehicle.ToString(Inv)}.";
        if (!(BlockedAlertMinutes >= 0) || !double.IsFinite(BlockedAlertMinutes)) return $"'blockedAlertMinutes' can't be negative, got {BlockedAlertMinutes.ToString(Inv)}.";
        if (!(LongWaitMinutes >= 0) || !double.IsFinite(LongWaitMinutes)) return $"'longWaitMinutes' can't be negative, got {LongWaitMinutes.ToString(Inv)}.";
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

    private string? ProblemWith(FarmStart start)
    {
        foreach (var id in start.Implements.Concat(start.Vehicles.SelectMany(v => v.Attached ?? []).Select(a => a.Implement)))
            if (ImplementTypes.All(t => t.Id != id)) return $"'start' has an implement of a type that doesn't exist: '{id}'.";
        foreach (var vehicle in start.Vehicles)
        {
            if (VehicleTypes.FirstOrDefault(t => t.Id == vehicle.Type) is not { } type) return $"'start' has a vehicle of a type that doesn't exist: '{vehicle.Type}'.";
            foreach (var (id, point) in vehicle.Attached ?? [])
            {
                if (!type.MountPoints.Contains(point) || !ImplementTypes.First(t => t.Id == id).Fits.Contains(point)) return $"a '{type.Id}' in 'start' can't have a '{id}' at that mounting point.";
                if (vehicle.Attached!.Count(a => a.Point == point) > 1) return $"a '{type.Id}' in 'start' has two implements at the same mounting point.";
            }
        }
        return null;
    }

    private string? ProblemWith(TankConfig tank, string owner)
    {
        if (!IsPositive(tank.CapacityLitres)) return $"'{owner}' must have a tank with a positive 'capacityLitres', got {tank.CapacityLitres.ToString(Inv)}.";
        if (!IsPositive(tank.CapacityKg)) return $"'{owner}' must have a tank with a positive 'capacityKg', got {tank.CapacityKg.ToString(Inv)}.";
        if (!(tank.UnloadKgPerSecond >= 0.001) || !double.IsFinite(tank.UnloadKgPerSecond)) return $"'{owner}' must have a tank with an 'unloadKgPerSecond' of at least 0.001, got {tank.UnloadKgPerSecond.ToString(Inv)}.";
        if (tank.CapacityGrams(Grain) < WidestCutMetres * SmallestTankMetres * Grain.GramsPerPixel(1)) return $"'{owner}' has a tank that is too small for {SmallestTankMetres.ToString(Inv)} m of harvest.";
        return null;
    }

    private static bool IsPositive(double value) => value > 0 && double.IsFinite(value);
}
