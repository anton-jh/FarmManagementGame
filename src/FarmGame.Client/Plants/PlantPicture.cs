using Godot;

namespace FarmGame.Client.Plants;

/// <summary>
/// A picture of leaves or stems to put on flat faces. Red is brightness, green opacity. Positions, lengths and widths
/// are shares of the picture's side, counted from the bottom left.
/// </summary>
public sealed class PlantPicture
{
    /// <summary>The brightness that shows the plant's own colour.</summary>
    public const float Plain = 0.5f;

    private const int SidePx = 128;

    private readonly float[] _light = new float[SidePx * SidePx];
    private readonly float[] _opacity = new float[SidePx * SidePx];

    public PlantPicture() => Array.Fill(_light, Plain * 0.8f);

    /// <summary>Makes layers the shaders can choose from.</summary>
    public static Texture2DArray Layers(IEnumerable<PlantPicture> pictures)
    {
        var layers = new Texture2DArray();
        var error = layers.CreateFromImages([.. pictures.Select(p => p.ToImage())]);
        if (error != Error.Ok) throw new InvalidOperationException($"The plant pictures could not be made: {error}.");
        return layers;
    }

    /// <summary>A curved stroke over what is there.</summary>
    public void Stem(Vector2 from, Vector2 through, Vector2 to, float startWidth, float endWidth, float startLight, float endLight)
    {
        var steps = StepsFor(from.DistanceTo(through) + through.DistanceTo(to));
        for (var i = 0; i <= steps; i++)
        {
            var share = (float)i / steps;
            var at = from.Lerp(through, share).Lerp(through.Lerp(to, share), share);
            Dot(at, Mathf.Lerp(startWidth, endWidth, share), Mathf.Lerp(startLight, endLight, share));
        }
    }

    /// <summary>A leaf that is widest in the middle, with one half lighter than the other.</summary>
    public void Leaf(Vector2 from, Vector2 to, float width, float light)
    {
        var steps = StepsFor(from.DistanceTo(to));
        var side = (to - from).Orthogonal().Normalized() * width * 0.2f;
        for (var i = 0; i <= steps; i++)
        {
            var share = (float)i / steps;
            var wide = width * MathF.Sqrt(MathF.Sin(MathF.PI * Mathf.Lerp(0.04f, 0.96f, share)));
            var at = from.Lerp(to, share);
            Dot(at - side, wide * 0.7f, light * 0.88f);
            Dot(at + side, wide * 0.7f, light * 1.08f);
        }
    }

    private static int StepsFor(float length) => Math.Max(2, (int)(length * SidePx * 1.5f));

    private void Dot(Vector2 at, float width, float light)
    {
        var radiusPx = width * SidePx / 2;
        float xPx = at.X * SidePx, yPx = (1 - at.Y) * SidePx;
        for (var y = Math.Max((int)(yPx - radiusPx - 1), 0); y <= Math.Min((int)(yPx + radiusPx + 1), SidePx - 1); y++)
        for (var x = Math.Max((int)(xPx - radiusPx - 1), 0); x <= Math.Min((int)(xPx + radiusPx + 1), SidePx - 1); x++)
        {
            float dx = x + 0.5f - xPx, dy = y + 0.5f - yPx;
            var covered = Mathf.Clamp(radiusPx + 0.5f - MathF.Sqrt(dx * dx + dy * dy), 0, 1);
            var p = y * SidePx + x;
            _light[p] = Mathf.Lerp(_light[p], light, covered);
            _opacity[p] = Math.Max(_opacity[p], covered);
        }
    }

    private Image ToImage()
    {
        var bytes = new byte[SidePx * SidePx * 2];
        for (var p = 0; p < _light.Length; p++)
        {
            bytes[2 * p] = (byte)(Mathf.Clamp(_light[p], 0, 1) * 255);
            bytes[2 * p + 1] = (byte)(_opacity[p] * 255);
        }
        var image = Image.CreateFromData(SidePx, SidePx, false, Image.Format.Rg8, bytes);
        image.GenerateMipmaps();
        return image;
    }
}
