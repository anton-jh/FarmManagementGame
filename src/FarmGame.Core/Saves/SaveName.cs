using FarmGame.Core.Files;

namespace FarmGame.Core.Saves;

/// <summary>What the player calls a save. It is also its file's name, so it works on every computer. Upper and lower case are the same.</summary>
public readonly record struct SaveName
{
    public string Text { get; }

    /// <exception cref="ArgumentException">The name can't be used; see <see cref="ProblemWith"/>.</exception>
    public SaveName(string text)
    {
        if (ProblemWith(text) is { } problem) throw new ArgumentException($"'{text}' can't be the name of a save. {problem}", nameof(text));
        // The same letters can be written in several ways, and some systems change them.
        Text = text.Normalize();
    }

    /// <summary>What is wrong with a name, in plain words. Null if nothing is.</summary>
    public static string? ProblemWith(string text) => PortableFileName.ProblemWith(text);

    public bool Equals(SaveName other) => string.Equals(Text, other.Text, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Text);

    public override string ToString() => Text;
}
