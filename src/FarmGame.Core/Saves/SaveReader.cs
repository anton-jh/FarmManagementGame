using System.IO.Compression;
using System.Text;
using System.Text.Json;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Core.Saves;

/// <summary>
/// Reads saves. They can come from anyone, so nothing in one is trusted: everything is read into memory up to a limit,
/// and checked before it is used.
/// </summary>
public static class SaveReader
{
    private const int MaxInfoBytes = 1 << 16;
    private const int MaxMapBytes = 1 << 26;
    private const int MaxStateBytes = 1 << 28;

    private const string Damaged = "The save is damaged.";

    /// <summary>Reads what the save tells about itself. The rest can still turn out to be damaged.</summary>
    /// <exception cref="SaveLoadException">The file isn't a save this version of the game can open.</exception>
    public static SaveInfo ReadInfo(string path) => Read(path, zip => ReadInfo(path, zip));

    /// <summary>Opens the farm in a save, by the rules there are now.</summary>
    /// <exception cref="SaveLoadException">The file isn't a save this version of the game can open.</exception>
    public static OpenFarm Open(string path, PrototypeConfig config) => Read(path, zip => Open(path, zip, config));

    private static T Read<T>(string path, Func<ZipArchive, T> read)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);
            return read(zip);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new SaveLoadException(path, "The file doesn't exist.", ex);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            throw new SaveLoadException(path, Damaged, ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SaveLoadException(path, "The file couldn't be read.", ex);
        }
    }

    private static SaveInfo ReadInfo(string path, ZipArchive zip)
    {
        var data = ReadEntry(zip, SaveEntries.Info, MaxInfoBytes);
        // The version comes first: a save in another format may not fit this one's shape at all.
        using (var probe = JsonDocument.Parse(data))
            if (probe.RootElement.ValueKind != JsonValueKind.Object || !probe.RootElement.TryGetProperty("formatVersion", out var version) || !version.TryGetInt32(out var number))
                throw new InvalidDataException("The save has no format version.");
            else if (number != SaveInfo.CurrentFormatVersion)
                throw new SaveLoadException(path, $"The save is in format version {number}; this version of the game reads version {SaveInfo.CurrentFormatVersion}.");

        var info = Parse<SaveInfo>(data);
        if (info.MapWidthPx <= 0 || info.MapHeightPx <= 0 || (long)info.MapWidthPx * info.MapHeightPx > RasterImage.MaxPixelCount) throw new InvalidDataException("The map's size isn't possible.");
        return info;
    }

    private static OpenFarm Open(string path, ZipArchive zip, PrototypeConfig config)
    {
        var info = ReadInfo(path, zip);
        var mapData = ReadEntry(zip, SaveEntries.Map, MaxMapBytes);
        var definition = ReadMap(path, mapData, info);
        var parts = new List<(string Name, ReadOnlyMemory<byte> Data)> { (SaveEntries.Map, mapData) };
        var heights = HeightField.Flat(info.MapWidthPx, info.MapHeightPx);
        if (definition.Heights is { } source)
        {
            var data = ReadEntry(zip, SaveEntries.Heights, (long)source.Columns(info.MapWidthPx) * source.Rows(info.MapHeightPx) * sizeof(ushort));
            parts.Add((SaveEntries.Heights, data));
            heights = HeightField.Decode(source, info.MapWidthPx, info.MapHeightPx, data);
        }
        var stateData = ReadEntry(zip, SaveEntries.State, MaxStateBytes);
        parts.Add((SaveEntries.State, stateData));
        var groundData = ReadEntry(zip, SaveEntries.Ground, (long)info.MapWidthPx * info.MapHeightPx);
        parts.Add((SaveEntries.Ground, groundData));
        if (zip.Entries.Count != parts.Count + 1) throw new InvalidDataException("The save has parts that don't belong in it.");
        if (SaveEntries.Checksum(info, parts) != info.Checksum) throw new InvalidDataException("The checksum doesn't match.");

        var map = CheckedMap.Check(new MapHeader(definition, info.MapWidthPx, info.MapHeightPx));
        if (map.Problems is [var problem, ..]) throw new SaveLoadException(path, $"The map in the save can't be played. {problem.Message}");
        var ground = new GroundLayer(info.MapWidthPx, info.MapHeightPx, groundData);
        CheckFields(map, ground);
        // The file is as it was written, so what goes wrong from here is because the game has changed since.
        try
        {
            return new OpenFarm(map, heights, new FarmSimulation(map, config, new FarmSnapshot(ground, Parse<FarmState>(stateData))));
        }
        catch (JsonException ex)
        {
            throw new SaveLoadException(path, "The save was made by another version of the game and can't be opened.", ex);
        }
        catch (InvalidDataException ex)
        {
            throw new SaveLoadException(path, $"The farm in the save doesn't work in this version of the game. {ex.Message}", ex);
        }
    }

    private static MapDefinition ReadMap(string path, byte[] data, SaveInfo info)
    {
        try
        {
            var definition = MapDefinition.Parse(Encoding.UTF8.GetString(data), path);
            return definition.ValidateAgainstImage(info.MapWidthPx, info.MapHeightPx) is { } problem ? throw new MapLoadException(path, problem) : definition;
        }
        catch (MapLoadException ex)
        {
            throw new SaveLoadException(path, $"The map in the save can't be used. {ex.Reason}", ex);
        }
    }

    /// <summary>Whether what is farmed is exactly the fields.</summary>
    private static void CheckFields(CheckedMap map, GroundLayer ground)
    {
        Span<int> counts = stackalloc int[Enum.GetValues<GroundCover>().Length];
        var farmed = 0;
        foreach (var field in map.Fields.Fields)
        {
            ground.CountCovers(field.Pixels, counts);
            if (counts[(int)GroundCover.Unfarmed] > 0) throw new InvalidDataException($"The ground of {field.Field.Id} isn't all farmed.");
            foreach (var count in counts) farmed += count;
        }
        if (ground.Cells.Length - ground.Cells.Count(GroundCover.Unfarmed) != farmed) throw new InvalidDataException("There is farmed ground outside the fields.");
    }

    private static T Parse<T>(byte[] json) => JsonSerializer.Deserialize<T>(json, SaveEntries.JsonOptions) ?? throw new InvalidDataException("A part of the save is empty.");

    /// <summary>Reads an entry that says it is small enough, and no more of it than it says.</summary>
    private static byte[] ReadEntry(ZipArchive zip, string name, long maxBytes)
    {
        if (zip.Entries.Where(e => e.FullName == name).ToList() is not [var entry]) throw new InvalidDataException($"The save doesn't have one '{name}'.");
        if (entry.Length > maxBytes) throw new InvalidDataException($"'{name}' is {entry.Length} bytes; it can be at most {maxBytes}.");
        var data = new byte[entry.Length];
        using var stream = entry.Open();
        if (stream.ReadAtLeast(data, data.Length, throwOnEndOfStream: false) != data.Length || stream.ReadByte() >= 0) throw new InvalidDataException($"'{name}' isn't as long as it says.");
        return data;
    }
}
