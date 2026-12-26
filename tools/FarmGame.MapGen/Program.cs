using System.Diagnostics;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.MapGen;
using StbImageWriteSharp;

// Generates a procedural, satellite-style placeholder map (map.png + heights.r16 + map.json) for development.
// By default it writes into the player's map folder, where the game lists it.
//
//   dotnet run --project tools/FarmGame.MapGen -c Release -- [--size 4096] [--seed 20261223] [--out <dir>]

var size = 4096;
var seed = 20261223;
var outDir = Path.Combine(MapLibrary.DefaultRootPath, MapLibrary.PlaceholderFolderName);

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--size": size = int.Parse(args[++i]); break;
        case "--seed": seed = int.Parse(args[++i]); break;
        case "--out": outDir = args[++i]; break;
        default:
            Console.Error.WriteLine($"Unknown argument '{args[i]}'. Options: --size <px> --seed <int> --out <dir>");
            return 1;
    }
}

var stopwatch = Stopwatch.StartNew();
Console.WriteLine($"Generating {size}×{size} placeholder map (seed {seed})…");
var generator = new PlaceholderMapGenerator(size, seed);
var rgb = generator.Generate();
var definition = PlaceholderMapContent.Build(generator, "Placeholder Farm", "map.png", Console.Out);

Directory.CreateDirectory(outDir);
var imagePath = Path.Combine(outDir, "map.png");
using (var stream = File.Create(imagePath))
    new ImageWriter().WritePng(rgb, size, size, ColorComponents.RedGreenBlue, stream);

var heights = new HeightSource(MapLibrary.HeightsFileName, SpacingPx: 8, BaseMetres: 0, MetresPerUnit: 0.01);
var metres = new float[heights.Columns(size) * heights.Rows(size)];
for (var i = 0; i < metres.Length; i++)
    metres[i] = generator.HeightMetres(i % heights.Columns(size) * heights.SpacingPx, i / heights.Columns(size) * heights.SpacingPx);
File.WriteAllBytes(Path.Combine(outDir, heights.File), HeightField.Encode(heights, metres));
definition = definition with { Heights = heights };

File.WriteAllText(Path.Combine(outDir, MapLibrary.DefinitionFileName), definition.ToJson() + Environment.NewLine);

Console.WriteLine($"{definition.Fields.Count} fields, {definition.RoadSegments.Count} road segments, {definition.Entrances.Count} entrances, {definition.Boundaries.Count} hedges.");
Console.WriteLine($"Wrote {Path.GetFullPath(imagePath)} ({new FileInfo(imagePath).Length / 1_048_576.0:F1} MB) in {stopwatch.Elapsed.TotalSeconds:F1} s.");
return 0;
