namespace FarmGame.Core.Grain;

/// <summary>What ripe crop gives when it is cut. Stands in for the crop model.</summary>
/// <param name="KgPerCubicMetre">Its density, which gives the volume. Grain itself is counted by mass.</param>
public sealed record GrainConfig(double YieldKgPerHa, double KgPerCubicMetre)
{
    private const double GramsPerSquareMetrePerKgPerHa = 0.1;

    /// <summary>Whole grams, so that nothing is lost to rounding when it is moved.</summary>
    internal long GramsPerPixel(double metresPerPixel) => (long)Math.Round(YieldKgPerHa * GramsPerSquareMetrePerKgPerHa * metresPerPixel * metresPerPixel);

    public double Litres(long grams) => grams / KgPerCubicMetre;
}
