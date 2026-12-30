namespace FarmGame.Core.Saves;

/// <summary>What a save tells about itself without being opened.</summary>
/// <param name="SavedAt">In UTC.</param>
/// <param name="Checksum">Of everything in the save, in hexadecimal. Empty while it is worked out.</param>
public sealed record SaveInfo(int FormatVersion, string MapName, int MapWidthPx, int MapHeightPx, DateTime FarmDate, DateTime SavedAt, string Checksum)
{
    public const int CurrentFormatVersion = 1;
}
