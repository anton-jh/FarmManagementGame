using System.Globalization;

namespace FarmGame.Desktop.Editor;

/// <summary>Numbers typed by the player. A comma works as the decimal mark as well as a point.</summary>
public static class NumberText
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static bool TryParsePositive(string text, out double value) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out value) && value > 0 && double.IsFinite(value);

    /// <summary>Up to <paramref name="decimals"/> decimals, without trailing zeros.</summary>
    public static string Format(double value, int decimals = 2) => Math.Round(value, decimals).ToString("0.######", Inv);
}
