namespace FarmGame.Core.Grain;

/// <summary>Holds grain up to a volume or a mass, whichever is reached first.</summary>
public sealed record TankConfig(double CapacityLitres, double CapacityKg, double UnloadKgPerSecond)
{
    internal long CapacityGrams(GrainConfig grain) => (long)Math.Min(CapacityKg * 1000, CapacityLitres * grain.KgPerCubicMetre);

    internal long UnloadGramsPerSecond => (long)Math.Round(UnloadKgPerSecond * 1000);
}
