using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What something will cost, a line each.</summary>
public sealed record DialogList(string Heading, IReadOnlyList<string> Lines);

/// <summary>Something the player can choose, with a button or with Enter and the modifier keys for it.</summary>
public sealed record DialogChoice(string Text, KeyModifierMask Keys, Action Chosen, bool IsPossible = true);

/// <summary>Asks the player before something is lost.</summary>
public static class HudDialog
{
    private const int MostListed = 12;

    private const KeyModifierMask ChoiceKeys = KeyModifierMask.MaskCtrl | KeyModifierMask.MaskShift | KeyModifierMask.MaskAlt | KeyModifierMask.MaskMeta;

    /// <param name="question">Names what is about to happen.</param>
    /// <param name="lost">What will be lost, a line each.</param>
    public static void Confirm(Node owner, string question, IReadOnlyList<string> lost, string confirm, Action confirmed) =>
        Ask(owner, question, [new DialogList("Will be lost:", lost)], [new DialogChoice(confirm, default, confirmed)]);

    /// <param name="choices">The first one is for Enter alone. The player can also choose none.</param>
    public static void Ask(Node owner, string question, IReadOnlyList<DialogList> costs, IReadOnlyList<DialogChoice> choices)
    {
        var dialog = new ConfirmationDialog { Borderless = true, DialogText = string.Join("\n\n", costs.Select(Describe).Prepend(question)), OkButtonText = TextOf(choices[0]), CancelButtonText = "Cancel (Esc)" };
        var isAnswered = false;
        dialog.Confirmed += () => Answer(choices[0]);
        foreach (var choice in choices.Skip(1))
        {
            var button = dialog.AddButton(TextOf(choice));
            button.Disabled = !choice.IsPossible;
            button.Pressed += () => Answer(choice);
        }
        // Before the button with the focus, which takes Enter whatever else is held.
        dialog.WindowInput += @event =>
        {
            if (@event is not InputEventKey { Pressed: true, Keycode: Key.Enter or Key.KpEnter } key) return;
            dialog.SetInputAsHandled();
            if (!key.Echo && choices.FirstOrDefault(c => c.Keys == (key.GetModifiersMask() & ChoiceKeys)) is { IsPossible: true } choice) Answer(choice);
        };
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible) dialog.QueueFree();
        };
        owner.AddChild(dialog);
        dialog.PopupCentered();

        void Answer(DialogChoice choice)
        {
            if (isAnswered) return;
            isAnswered = true;
            dialog.Hide();
            choice.Chosen();
        }
    }

    private static string Describe(DialogList list)
    {
        var lines = list.Lines.Count > MostListed ? list.Lines.Take(MostListed - 1).Append($"and {list.Lines.Count - MostListed + 1} more") : list.Lines;
        return string.Join('\n', lines.Prepend(list.Heading));
    }

    private static string TextOf(DialogChoice choice) => $"{choice.Text} ({choice.Keys switch
    {
        KeyModifierMask.MaskCtrl => "Ctrl+Enter",
        KeyModifierMask.MaskShift => "Shift+Enter",
        _ => "Enter",
    }})";
}
