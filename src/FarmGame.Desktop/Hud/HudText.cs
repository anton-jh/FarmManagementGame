using System.Globalization;
using System.Text;
using FarmGame.Core.Maps;
using FarmGame.Core.World;
using FarmGame.Desktop.Camera;
using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Hud;

/// <summary>
/// HUD text, written into caller-owned builders. Runs every frame, so nothing here allocates once
/// the builders have grown to size.
/// </summary>
public static class HudText
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static void WriteInfo(StringBuilder text, Camera2D camera, WorldMap world, FieldLayer fields, Vector2? cursorScreen, double framesPerSecond)
    {
        text.Clear();
        text.Append(Inv, $"{world.Name}   {world.WidthPx}×{world.HeightPx} px   {world.WidthMetres / 1000:F1}×{world.HeightMetres / 1000:F1} km   {world.AreaHectares:N0} ha");
        text.AppendLine();
        text.Append(Inv, $"Zoom {camera.Zoom:0.###}× ({world.MetresPerPixel / camera.Zoom:0.###} m per screen px)   {framesPerSecond:0} FPS");

        if (cursorScreen is not { } cursor) return;

        text.AppendLine();
        var cursorWorld = camera.ScreenToWorld(cursor);
        var xPx = (int)MathF.Floor(cursorWorld.X);
        var yPx = (int)MathF.Floor(cursorWorld.Y);
        if (!world.Contains(xPx, yPx))
        {
            text.Append("Cursor off map");
            return;
        }
        text.Append(Inv, $"Cursor pixel ({xPx}, {yPx})   {world.ToMetres(cursorWorld.X):F1} m E, {world.ToMetres(cursorWorld.Y):F1} m S");
        if (fields.FieldAt(xPx, yPx) is { } field)
        {
            text.AppendLine();
            text.Append(Inv, $"{field.Field.Name}   {field.AreaHectares(world.MetresPerPixel):0.00} ha");
        }
    }

    public static void WriteDistance(StringBuilder text, double metres)
    {
        text.Clear();
        if (metres >= 1000)
            text.Append(Inv, $"{metres / 1000:0.##} km");
        else
            text.Append(Inv, $"{metres:0.##} m");
    }

    /// <summary>A round distance near <paramref name="approxMetres"/>: 1, 2 or 5 × 10ⁿ.</summary>
    public static double NiceDistance(double approxMetres)
    {
        if (approxMetres <= 0) return 1;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(approxMetres)));
        var normalised = approxMetres / magnitude;
        var nice = normalised < 1.5 ? 1 : normalised < 3.5 ? 2 : normalised < 7.5 ? 5 : 10;
        return nice * magnitude;
    }
}
