using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FarmGame.Core.Serialization;

namespace FarmGame.Core.Saves;

/// <summary>The parts of a save file and how they are written, for both reading and writing.</summary>
internal static class SaveEntries
{
    public const string Info = "save.json";
    public const string Map = "map.json";
    public const string Heights = "heights.r16";
    public const string State = "state.json";
    public const string Ground = "ground.bin";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new FiniteDoubleJsonConverter(), new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <param name="parts">Everything but the info, in the file's order.</param>
    public static string Checksum(SaveInfo info, IEnumerable<(string Name, ReadOnlyMemory<byte> Data)> parts)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length = stackalloc byte[sizeof(long)];
        foreach (var (name, data) in parts.Prepend((Info, JsonSerializer.SerializeToUtf8Bytes(info with { Checksum = "" }, JsonOptions))))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(name));
            BinaryPrimitives.WriteInt64LittleEndian(length, data.Length);
            hash.AppendData(length);
            hash.AppendData(data.Span);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
