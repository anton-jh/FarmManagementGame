namespace FarmGame.Core.World;

/// <summary>A map as loaded from disk: the world description plus its source imagery.</summary>
/// <param name="Imagery">4 bytes per pixel: drop the reference once it has been uploaded.</param>
public sealed record LoadedMap(WorldMap World, RasterImage Imagery);

public static class MapLoader
{
    /// <summary>Loads a <c>map.json</c> and the image it points to.</summary>
    /// <exception cref="MapLoadException">Any problem with the files; names the definition file.</exception>
    public static LoadedMap Load(string definitionPath)
    {
        var fullPath = Path.GetFullPath(definitionPath);
        if (!File.Exists(fullPath))
            throw new MapLoadException(fullPath, "The file doesn't exist.");

        var definition = MapDefinition.LoadFile(fullPath);
        var imagePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(fullPath)!, definition.Image));
        if (!File.Exists(imagePath))
            throw new MapLoadException(fullPath, $"The image '{definition.Image}' doesn't exist.");

        RasterImage imagery;
        try
        {
            imagery = RasterImage.LoadFile(imagePath);
        }
        catch (InvalidDataException ex)
        {
            throw new MapLoadException(fullPath, $"The image '{definition.Image}' can't be used. {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new MapLoadException(fullPath, $"The image '{definition.Image}' couldn't be read.", ex);
        }

        var world = new WorldMap(definition.Name, imagery.Width, imagery.Height, definition.MetresPerPixel);
        return new LoadedMap(world, imagery);
    }
}
