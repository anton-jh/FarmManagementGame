using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Desktop.Editor.Model;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>What the editor screen offers its tools.</summary>
public interface IToolHost
{
    EditorDocument Document { get; }

    MapRules Rules { get; }

    /// <summary>How near the cursor something must be to hit or snap to it, in map pixels at the current zoom.</summary>
    double TolerancePx { get; }

    /// <summary>A press that moves less than this, in map pixels at the current zoom, is a click, not a drag.</summary>
    double DragThresholdPx { get; }

    /// <summary>The snapped point under the cursor; the cursor rounded to a pixel corner while Alt is held.</summary>
    Snap Snap(Vector2 world, SnapTargets targets, PixelPoint? ignore = null);

    /// <summary>Makes the edit as one undo step, or shows why it was refused.</summary>
    void Apply(EditResult result);

    void ShowMessage(string message);

    void ShowDialog(Dialog dialog);
}
