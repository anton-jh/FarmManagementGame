using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using FarmGame.Core.Files;
using FarmGame.Core.Maps;

namespace FarmGame.Core.Saves;

/// <summary>Writes a farm to a file that has everything needed to go on with it on another computer.</summary>
public static class SaveWriter
{
    private const int ChunkBytes = 1 << 20;

    /// <summary>The same in every save. Zip files hold local times, which would tell where the player is.</summary>
    private static readonly DateTimeOffset EntryTime = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Writes the whole file or leaves what was there.</summary>
    /// <param name="progress">Gets how much is written, from 0 to 1.</param>
    /// <exception cref="IOException">The file couldn't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file couldn't be written.</exception>
    public static void Write(string path, CapturedFarm farm, DateTime savedAtUtc, IProgress<double>? progress = null, CancellationToken cancellation = default)
    {
        var parts = PartsOf(farm).ToList();
        var info = new SaveInfo(SaveInfo.CurrentFormatVersion, farm.Map.Definition.Name, farm.Map.WidthPx, farm.Map.HeightPx, farm.FarmDate, savedAtUtc, "");
        info = info with { Checksum = SaveEntries.Checksum(info, parts) };
        parts.Insert(0, (SaveEntries.Info, JsonSerializer.SerializeToUtf8Bytes(info, SaveEntries.JsonOptions)));

        var total = parts.Sum(p => (long)p.Data.Length);
        var written = 0L;
        AtomicFile.Write(path, temp =>
        {
            using var file = new FileStream(temp, FileMode.CreateNew);
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                foreach (var (name, data) in parts)
                {
                    var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
                    entry.LastWriteTime = EntryTime;
                    using var stream = entry.Open();
                    for (var at = 0; at < data.Length; at += ChunkBytes)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        var chunk = data.Span[at..Math.Min(data.Length, at + ChunkBytes)];
                        stream.Write(chunk);
                        written += chunk.Length;
                        progress?.Report((double)written / total);
                    }
                }
            file.Flush(flushToDisk: true);
        });
    }

    private static IEnumerable<(string Name, ReadOnlyMemory<byte> Data)> PartsOf(CapturedFarm farm)
    {
        var definition = farm.Map.Definition;
        // Where the map's own files were says something about the computer, and they aren't needed.
        var map = definition with { Image = FileNameOf(definition.Image), Heights = definition.Heights is { } source ? source with { File = SaveEntries.Heights } : null };
        yield return (SaveEntries.Map, Encoding.UTF8.GetBytes(map.ToJson()));
        if (map.Heights is { } heights) yield return (SaveEntries.Heights, HeightField.Encode(heights, farm.Heights.Metres));
        yield return (SaveEntries.State, JsonSerializer.SerializeToUtf8Bytes(farm.Snapshot.State, SaveEntries.JsonOptions));
        yield return (SaveEntries.Ground, MemoryMarshal.AsBytes(farm.Snapshot.Ground.Cells).ToArray());
    }

    /// <summary>The last part of a path written on any system.</summary>
    private static string FileNameOf(string path) => path[(path.LastIndexOfAny(['/', '\\']) + 1)..];
}
