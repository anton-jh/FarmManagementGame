using System.Diagnostics;
using FarmGame.Core.World;
using FarmGame.MapGen;
using StbImageWriteSharp;

// Generates a procedural, satellite-style placeholder map (map.png + map.json).
//
//   dotnet run --project tools/FarmGame.MapGen -- [--size 4096] [--seed 20261223] [--out maps/placeholder]

var size = 4096;
var seed = 20261223;
var outDir = Path.Combine("maps", "placeholder");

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
var rgb = new PlaceholderMapGenerator(size, seed).Generate();

Directory.CreateDirectory(outDir);
var imagePath = Path.Combine(outDir, "map.png");
using (var stream = File.Create(imagePath))
    new ImageWriter().WritePng(rgb, size, size, ColorComponents.RedGreenBlue, stream);

var definition = new MapDefinition { Name = "Placeholder Farm", Image = "map.png", MetresPerPixel = 1.0 };
File.WriteAllText(Path.Combine(outDir, "map.json"), definition.ToJson() + Environment.NewLine);

Console.WriteLine($"Wrote {Path.GetFullPath(imagePath)} ({new FileInfo(imagePath).Length / 1_048_576.0:F1} MB) in {stopwatch.Elapsed.TotalSeconds:F1} s.");
return 0;
