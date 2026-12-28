using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.FieldWork;

/// <summary>The direction a field is worked in, as whole numbers so everything derived from it is exact.</summary>
public readonly record struct WorkDirection(int X, int Y)
{
    /// <summary>Directions tried are the lines from the middle of a square to this many steps along its sides.</summary>
    private const int Steps = 16;

    /// <summary>The direction in which the field is narrowest across, so it takes the fewest strips. The first found wins a tie.</summary>
    public static WorkDirection For(Field field)
    {
        var best = new WorkDirection(1, 0);
        var narrowest = double.PositiveInfinity;
        for (var i = 0; i < 4 * Steps; i++)
        {
            var direction = i < 2 * Steps ? new WorkDirection(Steps, i - Steps) : new WorkDirection(3 * Steps - i, Steps);
            long min = long.MaxValue, max = long.MinValue;
            foreach (var part in field.Parts)
            foreach (var p in part.Outer)
            {
                var across = (long)p.Y * direction.X - (long)p.X * direction.Y;
                min = Math.Min(min, across);
                max = Math.Max(max, across);
            }
            var width = (max - min) / Math.Sqrt((double)direction.X * direction.X + direction.Y * direction.Y);
            if (width >= narrowest) continue;
            narrowest = width;
            best = direction;
        }
        return best;
    }
}
