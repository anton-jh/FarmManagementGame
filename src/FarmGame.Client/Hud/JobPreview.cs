namespace FarmGame.Client.Hud;

/// <summary>What an option would do to the jobs of a field.</summary>
/// <param name="Who">What it does that with, such as a vehicle.</param>
public abstract record JobPreview(string Who)
{
    /// <summary>New jobs one after the other.</summary>
    /// <param name="Place">How many jobs come before them.</param>
    /// <param name="Follows">For each of them, whether it follows the one before instead of waiting for it.</param>
    /// <param name="ReplacesAll">Whether the jobs there are now go away.</param>
    public sealed record Added(string Who, int Place, IReadOnlyList<bool> Follows, bool ReplacesAll = false) : JobPreview(Who);

    /// <summary>Something about a job there is already.</summary>
    /// <param name="Column">The job's place in its field's order, counted from 0.</param>
    public sealed record About(string Who, int Column, JobRole Role) : JobPreview(Who);
}
