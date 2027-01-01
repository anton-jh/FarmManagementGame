using Godot;

namespace FarmGame.Client.Crops;

/// <summary>Pictures of a tuft of plants seen from the side, drawn once at startup. Red is brightness, green opacity.</summary>
public static class PlantPictures
{
    public const int PerCrop = 4;

    private const int SidePx = 128;

    /// <summary>The brightness that shows the crop's own colour.</summary>
    private const float Plain = 0.5f;

    /// <summary>First the young plants, then the ripe ones.</summary>
    public static Texture2DArray Create()
    {
        var random = new Random(1);
        var images = new Godot.Collections.Array<Image>();
        for (var i = 0; i < PerCrop; i++) images.Add(Young(random));
        for (var i = 0; i < PerCrop; i++) images.Add(Ripe(random));
        var pictures = new Texture2DArray();
        var error = pictures.CreateFromImages(images);
        if (error != Error.Ok) throw new InvalidOperationException($"The crop pictures could not be made: {error}.");
        return pictures;
    }

    /// <summary>Leaves that bend outwards.</summary>
    private static Image Young(Random random)
    {
        var picture = new Picture();
        const int leaves = 60;
        for (var i = 0; i < leaves; i++)
        {
            var root = Between(random, 0.12f, 0.88f);
            var bend = Between(random, -0.16f, 0.16f);
            var tip = new Vector2(Mathf.Clamp(root + bend, 0.03f, 0.97f), Between(random, 0.45f, 0.97f));
            var light = Plain * Between(random, 0.85f, 1.25f) * Mathf.Lerp(0.85f, 1.05f, (float)i / leaves);
            picture.Draw(new Vector2(root, 0), new Vector2(root + bend * 0.15f, tip.Y * 0.7f), tip, 0.03f, 0.006f, light);
        }
        return picture.ToImage();
    }

    /// <summary>Straight stems with a few dry leaves, and ears that nod.</summary>
    private static Image Ripe(Random random)
    {
        var picture = new Picture();
        const int stems = 48;
        for (var i = 0; i < stems; i++)
        {
            var depth = Mathf.Lerp(0.85f, 1.05f, (float)i / stems);
            var root = Between(random, 0.08f, 0.92f);
            var neck = new Vector2(Mathf.Clamp(root + Between(random, -0.05f, 0.05f), 0.05f, 0.95f), Between(random, 0.66f, 0.88f));
            var light = Plain * depth * Between(random, 0.85f, 1.1f);
            picture.Draw(new Vector2(root, 0), new Vector2(root, neck.Y * 0.6f), neck, 0.014f, 0.01f, light);

            if (i % 2 == 0)
            {
                var from = new Vector2(root, Between(random, 0.15f, 0.5f));
                var side = Between(random, -0.09f, 0.09f);
                picture.Draw(from, from + new Vector2(side * 0.5f, 0.14f), from + new Vector2(side, 0.08f), 0.016f, 0.005f, light * 0.95f);
            }

            var nod = Between(random, -0.05f, 0.05f);
            picture.Draw(neck, neck + new Vector2(nod * 0.3f, 0.07f), neck + new Vector2(nod, 0.11f), 0.028f, 0.014f, Plain * depth * Between(random, 1.1f, 1.4f));
        }
        return picture.ToImage();
    }

    private static float Between(Random random, float from, float to) => Mathf.Lerp(from, to, random.NextSingle());

    /// <summary>Positions and widths are shares of the picture's side, counted from the bottom left.</summary>
    private sealed class Picture
    {
        private readonly float[] _light = new float[SidePx * SidePx];
        private readonly float[] _opacity = new float[SidePx * SidePx];

        public Picture() => Array.Fill(_light, Plain * 0.8f);

        /// <summary>A curved stroke over what is there, darker towards the bottom of the picture.</summary>
        public void Draw(Vector2 from, Vector2 through, Vector2 to, float startWidth, float endWidth, float light)
        {
            const int steps = 2 * SidePx;
            for (var i = 0; i <= steps; i++)
            {
                var share = (float)i / steps;
                var at = from.Lerp(through, share).Lerp(through.Lerp(to, share), share);
                var halfWidthPx = Mathf.Lerp(startWidth, endWidth, share) * SidePx / 2;
                var xPx = at.X * SidePx;
                var row = SidePx - 1 - Math.Clamp((int)(at.Y * SidePx), 0, SidePx - 1);
                var shaded = light * Mathf.Lerp(0.6f, 1.1f, Math.Min(at.Y, 1));
                for (var x = Math.Max((int)(xPx - halfWidthPx - 1), 0); x <= Math.Min((int)(xPx + halfWidthPx + 1), SidePx - 1); x++)
                {
                    var covered = Mathf.Clamp(halfWidthPx + 0.5f - Math.Abs(x + 0.5f - xPx), 0, 1);
                    var p = row * SidePx + x;
                    _light[p] = Mathf.Lerp(_light[p], shaded, covered);
                    _opacity[p] = Math.Max(_opacity[p], covered);
                }
            }
        }

        public Image ToImage()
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
}
