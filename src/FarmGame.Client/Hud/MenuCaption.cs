using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Two lines that say what the option under the pointer does and when, or why it can't be chosen.</summary>
public sealed partial class MenuCaption : VBoxContainer
{
    private const float WidthPx = 340;

    private readonly Label _text = new() { TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private readonly Label _note = new() { TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };

    public MenuCaption()
    {
        CustomMinimumSize = new Vector2(WidthPx, 0);
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", 0);
        AddChild(_text);
        AddChild(_note);
    }

    public void Show(OrderOption option)
    {
        _text.Text = option.Text;
        ShowNote(option.Problem ?? (option.Timing is { } timing ? OrderMark.Describe(timing) : ""), option.Problem is not null);
    }

    /// <summary>For when the pointer is on no option.</summary>
    public void Show(OrderChoices choices)
    {
        var isAnyPossible = choices.Possible.Count > 0;
        _text.Text = isAnyPossible ? choices.Title : "Nothing to do then";
        ShowNote(choices.Timing switch
        {
            OrderTiming.Replace => "Ctrl: at once, then the rest. Shift: after everything else",
            { } timing => OrderMark.Describe(timing),
            null => "",
        }, isProblem: false);
    }

    private void ShowNote(string text, bool isProblem)
    {
        _note.Text = text;
        _note.ThemeTypeVariation = isProblem ? HudTheme.Problem : HudTheme.Muted;
    }
}
