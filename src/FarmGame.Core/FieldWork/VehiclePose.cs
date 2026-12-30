namespace FarmGame.Core.FieldWork;

/// <summary>Where a vehicle is: a map position in pixels and the unit direction it faces.</summary>
public readonly record struct VehiclePose(double XPx, double YPx, double DirectionX, double DirectionY, bool IsWorking)
{
    /// <summary>Further out than any map reaches.</summary>
    private const double FarthestPx = 1e9;

    /// <summary>Whether it is a place that can be driven from.</summary>
    internal bool IsPossible => Math.Abs(XPx) <= FarthestPx && Math.Abs(YPx) <= FarthestPx && Math.Abs(DirectionX) <= 1 && Math.Abs(DirectionY) <= 1;
}
