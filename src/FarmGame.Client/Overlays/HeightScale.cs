using FarmGame.Core.Maps;

namespace FarmGame.Client.Overlays;

/// <summary>The height overlay's steps: whole metres that suit the map, so each colour runs from one contour line to the next.</summary>
public sealed class HeightScale
{
    private const int MostSteps = 14;

    public HeightScale(HeightField heights)
    {
        StepMetres = new[] { 1, 2, 5, 10, 20, 50, 100, 200, 500 }.First(s => s == 500 || StepsFor(heights, s) <= MostSteps);
        FromMetres = (int)MathF.Floor(heights.MinMetres / StepMetres) * StepMetres;
        Steps = StepsFor(heights, StepMetres);
    }

    public int StepMetres { get; }

    /// <summary>Where the lowest step starts.</summary>
    public int FromMetres { get; }

    public int Steps { get; }

    public int ToMetres => FromMetres + Steps * StepMetres;

    private static int StepsFor(HeightField heights, int step) =>
        Math.Max(1, (int)MathF.Ceiling(heights.MaxMetres / step) - (int)MathF.Floor(heights.MinMetres / step));
}
