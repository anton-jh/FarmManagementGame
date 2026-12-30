namespace FarmGame.Core.Files;

/// <summary>Which names a file or folder can have on every computer. The rule is the same wherever the game runs.</summary>
public static class PortableFileName
{
    /// <summary>Leaves room for an extension within the 255 bytes a name can have on common file systems.</summary>
    public const int MaxLength = 60;

    private const string Forbidden = "<>:\"/\\|?*";

    private static readonly string[] Reserved = ["CON", "PRN", "AUX", "NUL", .. "123456789¹²³".SelectMany(n => new[] { $"COM{n}", $"LPT{n}" })];

    /// <summary>What is wrong with a name, in plain words. Null if nothing is.</summary>
    public static string? ProblemWith(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "The name is empty.";
        if (name.Length > MaxLength) return $"The name is longer than {MaxLength} characters.";
        if (name.FirstOrDefault(Forbidden.Contains) is var c and not '\0') return $"The name can't have {c} in it.";
        if (name.Any(char.IsControl) || !IsWhole(name)) return "The name has a character that can't be used.";
        if (char.IsWhiteSpace(name[0]) || char.IsWhiteSpace(name[^1])) return "The name can't start or end with a space.";
        if (name[0] == '.' || name[^1] == '.') return "The name can't start or end with a full stop.";
        if (Reserved.Contains(name.Split('.')[0].TrimEnd(), StringComparer.OrdinalIgnoreCase)) return $"Windows doesn't allow the name {name}.";
        return null;
    }

    /// <summary>Whether no character is cut in half.</summary>
    private static bool IsWhole(string name)
    {
        for (var i = 0; i < name.Length; i++)
        {
            if (!char.IsSurrogate(name[i])) continue;
            if (!char.IsSurrogatePair(name, i)) return false;
            i++;
        }
        return true;
    }
}
