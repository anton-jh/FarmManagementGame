using System.Runtime.InteropServices;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.World;
using Godot;

namespace FarmGame.Client.Terrain;

/// <summary>Turns map positions into 3D ones: X is east, Z is south (down the map), Y is up, all in metres.</summary>
public sealed class MapSurface(WorldMap world, HeightField heights)
{
    public WorldMap World { get; } = world;

    public HeightField Heights { get; } = heights;

    /// <summary>The height grid for shaders: one texel per grid point.</summary>
    public ImageTexture HeightTexture { get; } = ImageTexture.CreateFromImage(
        Image.CreateFromData(heights.Columns, heights.Rows, false, Image.Format.Rf, MemoryMarshal.AsBytes(heights.Metres).ToArray()));

    public float MetresPerPixel { get; } = (float)world.MetresPerPixel;

    public Vector3 At(double xPx, double yPx, float above = 0) =>
        new((float)xPx * MetresPerPixel, Heights.HeightAt(xPx, yPx) + above, (float)yPx * MetresPerPixel);

    public Vector3 At(PixelPoint point, float above = 0) => At(point.X, point.Y, above);

    /// <summary>The map pixel under a 3D position, or null if there is none.</summary>
    public (int X, int Y)? PixelAt(Vector3? position)
    {
        if (position is not { } at) return null;
        int x = (int)MathF.Floor(at.X / MetresPerPixel), y = (int)MathF.Floor(at.Z / MetresPerPixel);
        return World.Contains(x, y) ? (x, y) : null;
    }

    /// <summary>The ground's height under a 3D position.</summary>
    public float HeightAt(float x, float z) => Heights.HeightAt(x / MetresPerPixel, z / MetresPerPixel);
}
