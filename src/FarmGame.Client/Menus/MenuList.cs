using FarmGame.Client.Hud;
using Godot;

namespace FarmGame.Client.Menus;

/// <summary>Something that can be done with a row of a <see cref="MenuList"/>.</summary>
public sealed record RowAction(string Text, Action Chosen, bool IsPossible = true);

/// <summary>A list that scrolls: a name, details below it, and buttons for each row.</summary>
public sealed partial class MenuList : ScrollContainer
{
    private static readonly Vector2 SizePx = new(720, 420);

    private readonly VBoxContainer _rows = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };

    public MenuList()
    {
        HorizontalScrollMode = ScrollMode.Disabled;
        CustomMinimumSize = SizePx;
        AddChild(_rows);
    }

    public void Clear()
    {
        foreach (var row in _rows.GetChildren()) row.QueueFree();
    }

    /// <summary>Says something in place of rows.</summary>
    public void Say(string text)
    {
        Clear();
        _rows.AddChild(Wrapped(text));
    }

    public void Add(string name, string details, params ReadOnlySpan<RowAction> actions)
    {
        var texts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        texts.AddThemeConstantOverride("separation", 0);
        texts.AddChild(new Label { Text = name, ThemeTypeVariation = HudTheme.Heading, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
        texts.AddChild(Wrapped(details));
        var row = new HBoxContainer();
        row.AddChild(texts);
        foreach (var action in actions)
        {
            var button = new Button { Text = action.Text, Disabled = !action.IsPossible, FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            button.Pressed += action.Chosen;
            row.AddChild(button);
        }
        _rows.AddChild(row);
        _rows.AddChild(new HSeparator());
    }

    private static Label Wrapped(string text) => new() { Text = text, ThemeTypeVariation = HudTheme.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart };
}
