namespace FarmGame.Core.Maps;

/// <summary>A map as loaded from disk: the checked map plus its source imagery.</summary>
/// <param name="Imagery">4 bytes per pixel: drop the reference once it has been uploaded.</param>
public sealed record LoadedMap(CheckedMap Map, RasterImage Imagery);

/// <summary>A map's definition and its image size, read without decoding the image.</summary>
public sealed record MapHeader(MapDefinition Definition, string DefinitionPath, string ImagePath, int WidthPx, int HeightPx);

public static class MapLoader
{
    /// <summary>Reads a <c>map.json</c> and the header of the image it points to.</summary>
    /// <exception cref="MapLoadException">Any problem with the files; names the definition file.</exception>
    public static MapHeader ReadHeader(string definitionPath)
    {
        var fullPath = Path.GetFullPath(definitionPath);
        if (!File.Exists(fullPath))
            throw new MapLoadException(fullPath, "The file doesn't exist.");

        var definition = MapDefinition.LoadFile(fullPath);
        var imagePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(fullPath)!, definition.Image));
        if (!File.Exists(imagePath))
            throw new MapLoadException(fullPath, $"The image '{definition.Image}' doesn't exist.");

        var (width, height) = ReadImage(fullPath, definition, () => RasterImage.ReadSize(imagePath));
        if (definition.ValidateAgainstImage(width, height) is { } error)
            throw new MapLoadException(fullPath, error);
        return new MapHeader(definition, fullPath, imagePath, width, height);
    }

    /// <summary>Loads a <c>map.json</c>, decodes the image it points to and checks the map.</summary>
    /// <exception cref="MapLoadException">Any problem with the files; names the definition file.</exception>
    public static LoadedMap Load(string definitionPath)
    {
        var header = ReadHeader(definitionPath);
        var imagery = ReadImage(header.DefinitionPath, header.Definition, () => RasterImage.LoadFile(header.ImagePath));
        if (imagery.Width != header.WidthPx || imagery.Height != header.HeightPx)
            throw new MapLoadException(header.DefinitionPath, $"The image '{header.Definition.Image}' changed while it was being read.");
        return new LoadedMap(CheckedMap.Check(header), imagery);
    }

    /// <summary>Reads the map's ground heights; flat when the map has none.</summary>
    /// <exception cref="MapLoadException">The file is missing, unreadable or the wrong size; names the definition file.</exception>
    public static HeightField LoadHeights(MapHeader header)
    {
        if (header.Definition.Heights is not { } source) return HeightField.Flat(header.WidthPx, header.HeightPx);
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(header.DefinitionPath)!, source.File));
        try
        {
            return HeightField.Decode(source, header.WidthPx, header.HeightPx, File.ReadAllBytes(path));
        }
        catch (InvalidDataException ex)
        {
            throw new MapLoadException(header.DefinitionPath, $"The heights '{source.File}' can't be used. {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new MapLoadException(header.DefinitionPath, $"The heights '{source.File}' couldn't be read.", ex);
        }
    }

    private static T ReadImage<T>(string definitionPath, MapDefinition definition, Func<T> read)
    {
        try
        {
            return read();
        }
        catch (InvalidDataException ex)
        {
            throw new MapLoadException(definitionPath, $"The image '{definition.Image}' can't be used. {ex.Message}", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new MapLoadException(definitionPath, $"The image '{definition.Image}' couldn't be read.", ex);
        }
    }
}
