using Godot;

namespace FarmGame.Client.Plants;

/// <summary>Tufts of crops and grass seen from the side, drawn once at startup.</summary>
public static class GroundPlantPictures
{
    public const int PerKind = 4;

    /// <summary>First the young crop, then the ripe one, then grass.</summary>
    public static Texture2DArray Create()
    {
        var random = new Random(1);
        return PlantPicture.Layers(((Func<Random, PlantPicture>[])[Young, Ripe, Grass]).SelectMany(draw => Enumerable.Range(0, PerKind).Select(_ => draw(random))));
    }

    /// <summary>Leaves that bend outwards.</summary>
    private static PlantPicture Young(Random random) => Blades(random, count: 60, bend: 0.16f, lowest: 0.45f, width: 0.03f, rootLight: 0.6f);

    /// <summary>Finer and more uneven than a crop, with a few stalks above the rest.</summary>
    private static PlantPicture Grass(Random random)
    {
        var picture = Blades(random, count: 42, bend: 0.3f, lowest: 0.25f, width: 0.026f, rootLight: 0.9f);
        for (var i = 0; i < 5; i++)
        {
            var root = Between(random, 0.15f, 0.85f);
            var tip = new Vector2(root + Between(random, -0.1f, 0.1f), Between(random, 0.8f, 0.95f));
            picture.Stem(new Vector2(root, 0.3f), new Vector2(root, 0.6f), tip, 0.01f, 0.018f, PlantPicture.Plain, PlantPicture.Plain * 1.4f);
        }
        return picture;
    }

    private static PlantPicture Blades(Random random, int count, float bend, float lowest, float width, float rootLight)
    {
        var picture = new PlantPicture();
        for (var i = 0; i < count; i++)
        {
            var root = Between(random, 0.12f, 0.88f);
            var aside = Between(random, -bend, bend);
            var tip = new Vector2(Mathf.Clamp(root + aside, 0.03f, 0.97f), Between(random, lowest, 0.97f));
            var light = PlantPicture.Plain * Between(random, 0.85f, 1.25f) * Depth(i, count);
            picture.Stem(new Vector2(root, 0), new Vector2(root + aside * 0.15f, tip.Y * 0.7f), tip, width, width / 5, light * rootLight, light * AtHeight(tip.Y));
        }
        return picture;
    }

    /// <summary>Straight stems with a few dry leaves, and ears that nod.</summary>
    private static PlantPicture Ripe(Random random)
    {
        var picture = new PlantPicture();
        const int stems = 48;
        for (var i = 0; i < stems; i++)
        {
            var root = Between(random, 0.08f, 0.92f);
            var neck = new Vector2(Mathf.Clamp(root + Between(random, -0.05f, 0.05f), 0.05f, 0.95f), Between(random, 0.66f, 0.88f));
            var light = PlantPicture.Plain * Depth(i, stems) * Between(random, 0.85f, 1.1f);
            picture.Stem(new Vector2(root, 0), new Vector2(root, neck.Y * 0.6f), neck, 0.014f, 0.01f, light * AtHeight(0), light * AtHeight(neck.Y));

            if (i % 2 == 0)
            {
                var from = new Vector2(root, Between(random, 0.15f, 0.5f));
                var side = Between(random, -0.09f, 0.09f);
                var leafLight = light * 0.95f * AtHeight(from.Y);
                picture.Stem(from, from + new Vector2(side * 0.5f, 0.14f), from + new Vector2(side, 0.08f), 0.016f, 0.005f, leafLight, leafLight);
            }

            var nod = Between(random, -0.05f, 0.05f);
            var earLight = PlantPicture.Plain * Depth(i, stems) * Between(random, 1.1f, 1.4f);
            picture.Stem(neck, neck + new Vector2(nod * 0.3f, 0.07f), neck + new Vector2(nod, 0.11f), 0.028f, 0.014f, earLight, earLight);
        }
        return picture;
    }

    /// <summary>What is drawn first stands further back, and is darker.</summary>
    private static float Depth(int i, int count) => Mathf.Lerp(0.85f, 1.05f, (float)i / count);

    /// <summary>Less light gets down between the plants of a dense crop.</summary>
    private static float AtHeight(float height) => Mathf.Lerp(0.6f, 1.1f, height);

    private static float Between(Random random, float from, float to) => Mathf.Lerp(from, to, random.NextSingle());
}
