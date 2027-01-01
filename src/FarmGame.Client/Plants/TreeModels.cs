using FarmGame.Client.Style;
using Godot;

namespace FarmGame.Client.Plants;

public enum TreeKind { Oak, Ash, Conifer, Hedge }

/// <param name="Core">The trunk and the inside of the crown.</param>
public sealed record TreeModel(ArrayMesh Core, ArrayMesh Leaves);

/// <summary>The shapes of trees and hedge bushes, made once at startup.</summary>
public sealed class TreeModels
{
    /// <summary>So that neighbours don't look the same.</summary>
    public const int Variants = 3;

    private readonly Dictionary<(TreeKind, int), TreeModel> _models = [];
    private readonly Dictionary<TreeKind, ArrayMesh> _distant = [];

    public TreeModels()
    {
        foreach (var kind in Enum.GetValues<TreeKind>())
        {
            var random = new Random(2 + (int)kind);
            for (var variant = 0; variant < Variants; variant++) _models[(kind, variant)] = kind == TreeKind.Conifer ? Conifer(random) : Leafy(kind, random);
            _distant[kind] = Distant(kind);
        }
    }

    public TreeModel Model(TreeKind kind, int variant) => _models[(kind, variant)];

    /// <summary>A single simple shape, for trees that are only a few pixels tall.</summary>
    public ArrayMesh DistantModel(TreeKind kind) => _distant[kind];

    private static Crown CrownOf(TreeKind kind, Random random)
    {
        Lobe At(float x, float y, float z, float wide, float tall) =>
            new(new Vector3(x + Wobble(0.4f), y + Wobble(0.3f), z + Wobble(0.4f)), new Vector3(wide, tall, wide) * (1 + Wobble(0.1f)));
        float Wobble(float most) => (random.NextSingle() * 2 - 1) * most;

        return kind switch
        {
            TreeKind.Oak => new Crown(new Lobe(new Vector3(0, 5.4f, 0), new Vector3(4.3f, 3.6f, 4.3f)),
                [At(0, 6.3f, 0, 2.9f, 2.5f), At(2, 4.9f, 0.9f, 2.3f, 1.9f), At(-1.8f, 5.1f, -1.4f, 2.4f, 2), At(-0.6f, 4.6f, 2, 2.1f, 1.7f), At(0.9f, 5.2f, -2, 2.1f, 1.8f)],
                Palette.Broadleaf.Darkened(0.35f), Palette.Broadleaf.Lightened(0.1f)),
            TreeKind.Ash => new Crown(new Lobe(new Vector3(0, 6.6f, 0), new Vector3(3, 4.1f, 3)),
                [At(0, 5.4f, 0, 2.5f, 2.2f), At(0.7f, 8.2f, -0.4f, 1.9f, 2.2f), At(-1, 6.9f, 0.8f, 1.9f, 2)],
                Palette.Ash.Darkened(0.35f), Palette.Ash.Lightened(0.12f)),
            // Longer than the space between two bushes, so they grow into each other.
            TreeKind.Hedge => new Crown(new Lobe(new Vector3(0, 0.9f, 0), new Vector3(3, 1.3f, 1.2f)),
                [new Lobe(new Vector3(-0.7f, 0.85f + Wobble(0.1f), Wobble(0.15f)), new Vector3(1.3f, 1.15f + Wobble(0.15f), 1)), new Lobe(new Vector3(0.8f, 0.9f + Wobble(0.15f), Wobble(0.15f)), new Vector3(1.3f, 1.2f + Wobble(0.2f), 1))],
                Palette.Hedge.Darkened(0.35f), Palette.Hedge.Lightened(0.08f)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }

    private static TreeModel Leafy(TreeKind kind, Random random)
    {
        var crown = CrownOf(kind, random);
        var (twigMetres, metresBetween) = kind switch
        {
            TreeKind.Oak => (1.15f, 1.15f),
            TreeKind.Ash => (1.05f, 1.05f),
            _ => (0.55f, 0.62f),
        };

        var core = new TreeMesh();
        if (kind == TreeKind.Oak) core.Trunk(5, 0.5f, 0.3f, Palette.Bark);
        if (kind == TreeKind.Ash) core.Trunk(5.5f, 0.4f, 0.25f, Palette.Bark);
        var leaves = new TreeMesh();
        foreach (var lobe in crown.Lobes)
        {
            core.Core(lobe, crown, sides: 7, rings: 4, nearShare: 0.84f, random);
            var size = lobe.Radius;
            var count = (int)(4 * MathF.PI * MathF.Pow(size.X * size.Y * size.Z, 2 / 3f) / (metresBetween * metresBetween));
            for (var i = 0; i < count; i++)
            {
                // Evenly spread over a ball, winding from its top to its bottom.
                var height = 1 - 2 * (i + 0.5f) / count;
                var outward = Vector3.Right.Rotated(Vector3.Up, i * 2.39996f + random.NextSingle() * 0.5f) * MathF.Sqrt(1 - height * height) + Vector3.Up * height;
                var at = lobe.Centre + outward * size * (0.85f + random.NextSingle() * 0.15f);
                if (at.Y < 0.2f || crown.Lobes.Any(other => other != lobe && other.DepthOf(at) < 0.8f)) continue;
                AddTwigs(leaves, at, outward, twigMetres * (0.85f + random.NextSingle() * 0.3f), crossed: i % 2 == 0, crown, PictureOf(kind, random), random);
            }
        }
        return new TreeModel(core.Build(), leaves.Build());
    }

    /// <summary>A face that mostly looks outwards and, for some twigs, one across it that stands out from the crown.</summary>
    private static void AddTwigs(TreeMesh leaves, Vector3 at, Vector3 outward, float halfSize, bool crossed, Crown crown, int picture, Random random)
    {
        Vector3 Any() => new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);
        var facing = (outward.Normalized() + Any()).Normalized();
        var across = facing.Cross(Any().Normalized()).Normalized();
        var up = facing.Cross(across);
        var into = at - outward * 0.3f * halfSize;
        leaves.Twig(at, across * halfSize, up * halfSize, into, crown, picture);
        if (crossed) leaves.Twig(at, facing * halfSize, up * halfSize, into, crown, picture);
    }

    /// <summary>A cone of boughs that hang down a little, in whorls around the trunk.</summary>
    private static TreeModel Conifer(Random random)
    {
        const float lowest = 1.2f, top = 11, widest = 3;
        var crown = new Crown(new Lobe(new Vector3(0, 5.5f, 0), new Vector3(3, 6, 3)), [], Palette.Conifer.Darkened(0.3f), Palette.Conifer.Lightened(0.12f));
        var core = new TreeMesh();
        core.Trunk(4, 0.4f, 0.3f, Palette.Bark);
        foreach (var (y, wide, tall) in (ReadOnlySpan<(float, float, float)>)[(3.4f, 2.4f, 2.3f), (6, 1.7f, 2.4f), (8.5f, 0.95f, 2.3f)])
            core.Core(new Lobe(new Vector3(0, y, 0), new Vector3(wide, tall, wide)), crown, sides: 7, rings: 4, nearShare: 0.58f, random);

        var leaves = new TreeMesh();
        const int whorls = 13;
        for (var whorl = 0; whorl < whorls; whorl++)
        {
            var share = (float)whorl / whorls;
            var y = Mathf.Lerp(lowest, top - 1, share);
            var length = Mathf.Lerp(widest, 0.9f, share) * (0.9f + random.NextSingle() * 0.2f);
            var boughs = whorl < 8 ? 8 : 6;
            for (var i = 0; i < boughs; i++)
            {
                var side = Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * (i + whorl * 0.5f + random.NextSingle() * 0.3f) / boughs);
                var along = (side + Vector3.Down * (0.3f + random.NextSingle() * 0.2f)).Normalized() * length / 2;
                var from = Vector3.Up * (y + 0.6f);
                var across = side.Cross(Vector3.Up) * length * 0.5f;
                var picture = PictureOf(TreeKind.Conifer, random);
                leaves.Twig(from + along, across, along, from + along * 0.8f, crown, picture);
                leaves.Twig(from + along, Vector3.Up * length * 0.25f, along, from + along * 0.8f, crown, picture);
            }
        }
        foreach (var across in (ReadOnlySpan<Vector3>)[Vector3.Right, Vector3.Back])
            leaves.Twig(Vector3.Up * (top - 0.6f), across * 0.6f, Vector3.Up * 1.1f, Vector3.Up * (top - 1.2f), crown, PictureOf(TreeKind.Conifer, random));
        return new TreeModel(core.Build(), leaves.Build());
    }

    private static ArrayMesh Distant(TreeKind kind)
    {
        var random = new Random(2);
        var crown = kind == TreeKind.Conifer
            ? new Crown(new Lobe(new Vector3(0, 5.5f, 0), new Vector3(2.2f, 5.2f, 2.2f)), [], Palette.Conifer.Darkened(0.3f), Palette.Conifer.Lightened(0.12f))
            : CrownOf(kind, random);
        var shape = new TreeMesh();
        shape.Core(crown.Around with { Radius = crown.Around.Radius * (kind == TreeKind.Hedge ? new Vector3(0.7f, 1, 0.9f) : Vector3.One) }, crown, sides: 6, rings: 3, nearShare: 1, random);
        return shape.Build();
    }

    private static int PictureOf(TreeKind kind, Random random) => (int)kind * TreePictures.PerKind + random.Next(TreePictures.PerKind);
}
