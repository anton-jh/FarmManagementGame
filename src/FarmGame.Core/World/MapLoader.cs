namespace FarmGame.Core.World;

/// <summary>A map as loaded from disk: the world description plus its source imagery.</summary>
/// <param name="World">The world raster description used by the simulation.</param>
/// <param name="Imagery">
/// The decoded source image. Large maps make this big (4 bytes per pixel), so a caller that has
/// finished with it (e.g. after uploading to the GPU) should drop its reference.
/// </param>
public sealed record LoadedMap(WorldMap World, RasterImage Imagery);

public static class MapLoader
{
    /// <summary>Loads a <c>map.json</c> and the image it points to.</summary>
    public static LoadedMap Load(string definitionPath)
    {
        var fullPath = Path.GetFullPath(definitionPath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Map definition not found: {fullPath}", fullPath);

        var definition = MapDefinition.LoadFile(fullPath);
        var imagePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(fullPath)!, definition.Image));
        if (!File.Exists(imagePath))
            throw new FileNotFoundException($"Map image '{definition.Image}' not found next to {fullPath}", imagePath);

        var imagery = RasterImage.LoadFile(imagePath);
        var world = new WorldMap(definition.Name, imagery.Width, imagery.Height, definition.MetresPerPixel);
        return new LoadedMap(world, imagery);
    }
}
