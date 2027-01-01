using Godot;

namespace FarmGame.Client.Plants;

/// <summary>Twigs with leaves for the crowns of trees and hedges, drawn once at startup.</summary>
public static class TreePictures
{
    public const int PerKind = 2;

    /// <summary>In the order of <see cref="TreeKind"/>, <see cref="PerKind"/> of each.</summary>
    public static Texture2DArray Create()
    {
        var random = new Random(4);
        return PlantPicture.Layers(Enum.GetValues<TreeKind>().SelectMany(kind => Enumerable.Range(0, PerKind).Select(_ => Draw(kind, random))));
    }

    private static PlantPicture Draw(TreeKind kind, Random random) => kind switch
    {
        TreeKind.Oak => Leafy(random, leaves: 42, length: 0.19f, width: 0.1f),
        TreeKind.Ash => Leafy(random, leaves: 62, length: 0.2f, width: 0.06f),
        TreeKind.Conifer => Needles(random),
        TreeKind.Hedge => Leafy(random, leaves: 75, length: 0.14f, width: 0.08f),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>Single leaves all over a round patch with a ragged edge.</summary>
    private static PlantPicture Leafy(Random random, int leaves, float length, float width)
    {
        var picture = new PlantPicture();
        for (var i = 0; i < leaves; i++)
        {
            var at = InDisc(random, 0.4f);
            var along = Vector2.FromAngle(random.NextSingle() * Mathf.Tau) * length * Between(random, 0.35f, 0.55f);
            picture.Leaf(at - along, at + along, width * Between(random, 0.8f, 1.15f), LightOf(i, leaves, random));
        }
        return picture;
    }

    /// <summary>A bough from the bottom to the top of the picture, with twigs that hang back from it.</summary>
    private static PlantPicture Needles(Random random)
    {
        var picture = new PlantPicture();
        const int twigs = 46;
        for (var i = 0; i < twigs; i++)
        {
            var share = (float)i / twigs;
            var from = new Vector2(0.5f, Mathf.Lerp(0.02f, 0.9f, share));
            var reach = Mathf.Lerp(0.44f, 0.08f, share) * Between(random, 0.75f, 1.05f) * (i % 2 == 0 ? 1 : -1);
            var to = from + new Vector2(reach, Math.Abs(reach) * Between(random, 0.1f, 0.5f));
            var light = PlantPicture.Plain * Between(random, 0.75f, 1.25f);
            picture.Stem(from, from.Lerp(to, 0.5f) + Vector2.Down * -0.03f, to, 0.05f, 0.022f, light * 0.8f, light * 1.15f);
        }
        return picture;
    }

    private static Vector2 InDisc(Random random, float radius) =>
        new Vector2(0.5f, 0.5f) + Vector2.FromAngle(random.NextSingle() * Mathf.Tau) * radius * MathF.Sqrt(random.NextSingle());

    /// <summary>What is drawn first lies deeper, and is darker.</summary>
    private static float LightOf(int i, int count, Random random) => PlantPicture.Plain * Mathf.Lerp(0.45f, 1.35f, (float)i / count) * Between(random, 0.88f, 1.15f);

    private static float Between(Random random, float from, float to) => Mathf.Lerp(from, to, random.NextSingle());
}
