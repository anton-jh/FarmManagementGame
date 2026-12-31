namespace FarmGame.Client.Hud;

/// <summary>What a menu of orders offers: options around the pointer, and those about the jobs of a field in a grid.</summary>
/// <param name="Timing">When orders given there take effect.</param>
public sealed record OrderChoices(OrderTiming? Timing, IReadOnlyList<RingOption> Ring, JobGrid? Jobs = null)
{
    public static OrderChoices None { get; } = new(null, []);

    /// <summary>What the options are about, if a menu asks even when there is only one.</summary>
    public string? Asks { get; init; }

    /// <summary>All options that can be chosen.</summary>
    public IReadOnlyList<OrderOption> Possible { get; } = Ring.Select(r => r.Option).Concat(Jobs?.Rows.SelectMany(r => r.Cells) ?? []).Where(o => o.Problem is null).ToList();

    /// <summary>A single thing to do, which needs no menu.</summary>
    public static OrderChoices Just(OrderOption only) => new(only.Timing, [new RingOption(RingPlace.Right, MenuIcon.Continue, only.Text, only)]);
}

/// <summary>An option around the pointer.</summary>
/// <param name="Place">The same for the same option in every menu, so that the player learns the direction.</param>
/// <param name="Name">Short, for its button.</param>
/// <param name="LosesWork">Whether it takes something away, which its colour shows.</param>
public sealed record RingOption(RingPlace Place, MenuIcon Icon, string Name, OrderOption Option, bool LosesWork = false);

public enum RingSide { Left, Middle, Right }

/// <summary>Where an option is around the pointer.</summary>
/// <param name="Row">Counted downwards. 0 is level with the pointer.</param>
public readonly record struct RingPlace(RingSide Side, int Row)
{
    /// <summary>How far up and down the places in the middle are.</summary>
    private const int MiddleRow = 2;

    public static RingPlace Left => new(RingSide.Left, 0);
    public static RingPlace UpLeft => new(RingSide.Left, -1);
    public static RingPlace DownLeft => new(RingSide.Left, 1);
    public static RingPlace Right => new(RingSide.Right, 0);
    public static RingPlace UpRight => new(RingSide.Right, -1);
    public static RingPlace DownRight => new(RingSide.Right, 1);
    public static RingPlace Up => new(RingSide.Middle, -MiddleRow);
    public static RingPlace Down => new(RingSide.Middle, MiddleRow);

    /// <summary>The places on one side for any number of options, the nearest first. They keep clear of those in the middle.</summary>
    public static RingPlace InTurn(RingSide side, int index)
    {
        var distance = (index + 1) / 2;
        if (distance >= MiddleRow) distance++;
        return new RingPlace(side, index % 2 == 0 ? distance : -distance);
    }
}
