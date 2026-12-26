using Godot;

namespace FarmGame.Client.Terrain;

/// <summary>Repeating noise for the ground shaders, made once at startup. Only for looks.</summary>
public static class NoiseTextures
{
    private const int SidePx = 512;

    /// <summary>Soft patches at several sizes.</summary>
    public static ImageTexture Patches() => Create(seed: 3, frequency: 0.008f, octaves: 4);

    /// <summary>Small lumps, for soil and straw.</summary>
    public static ImageTexture Grain() => Create(seed: 11, frequency: 0.07f, octaves: 3);

    private static ImageTexture Create(int seed, float frequency, int octaves)
    {
        using var noise = new FastNoiseLite
        {
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Seed = seed,
            Frequency = frequency,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = octaves,
        };
        var image = noise.GetSeamlessImage(SidePx, SidePx);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
