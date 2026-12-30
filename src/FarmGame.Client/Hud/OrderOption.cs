namespace FarmGame.Client.Hud;

/// <summary>Something the player can choose in a menu of orders. It always does what it said when it was shown.</summary>
/// <param name="Text">Says all of it.</param>
/// <param name="Timing">When it takes effect. Null for something that adds nothing to a queue.</param>
public sealed record OrderOption(string Text, Action Chosen, OrderTiming? Timing = null)
{
    /// <summary>Why it can't be chosen, or null if it can.</summary>
    public string? Problem { get; init; }

    /// <summary>What it does to the jobs of the field the menu is about, if anything.</summary>
    public JobPreview? Preview { get; init; }

    /// <summary>Finds, once it was chosen, the job it was about, for other vehicles to be given too. Null for something that isn't about a job.</summary>
    public Func<GrabbedJob?>? Job { get; init; }
}
