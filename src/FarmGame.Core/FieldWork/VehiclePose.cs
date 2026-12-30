namespace FarmGame.Core.FieldWork;

/// <summary>Where a vehicle is: a map position in pixels and the unit direction it faces.</summary>
public readonly record struct VehiclePose(double XPx, double YPx, double DirectionX, double DirectionY, bool IsWorking)
{
    /// <summary>Whether all of it are real numbers.</summary>
    internal bool IsPossible => double.IsFinite(XPx) && double.IsFinite(YPx) && double.IsFinite(DirectionX) && double.IsFinite(DirectionY);
}
