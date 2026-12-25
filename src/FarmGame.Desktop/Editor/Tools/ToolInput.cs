using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>This frame's mouse and keys, as a tool sees them. One instance is reused every frame.</summary>
public sealed class ToolInput
{
    /// <summary>The cursor in map pixels.</summary>
    public Vector2 World { get; set; }

    /// <summary>The cursor is over the map view, not over a panel, and the window has focus.</summary>
    public bool OverMap { get; set; }

    public bool Pressed { get; set; }
    public bool Down { get; set; }
    public bool Released { get; set; }
    public bool Shift { get; set; }

    /// <summary>Snapping is off, and a dragged corner leaves the corners that share its place.</summary>
    public bool Alt { get; set; }

    public bool Enter { get; set; }
    public bool Backspace { get; set; }
}
