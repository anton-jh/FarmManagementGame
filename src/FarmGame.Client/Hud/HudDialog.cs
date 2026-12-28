using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Asks the player before something is lost.</summary>
public static class HudDialog
{
    private const int MostListed = 12;

    /// <param name="question">Names what is about to happen.</param>
    /// <param name="lost">What will be lost, a line each.</param>
    public static void Confirm(Node owner, string question, IReadOnlyList<string> lost, string confirm, Action confirmed)
    {
        var lines = lost.Count > MostListed ? lost.Take(MostListed - 1).Append($"and {lost.Count - MostListed + 1} more") : lost;
        var dialog = new ConfirmationDialog { Borderless = true, DialogText = $"{question}\n\n{string.Join('\n', lines)}", OkButtonText = confirm };
        dialog.Confirmed += confirmed;
        dialog.VisibilityChanged += () =>
        {
            if (!dialog.Visible) dialog.QueueFree();
        };
        owner.AddChild(dialog);
        dialog.PopupCentered();
    }
}
