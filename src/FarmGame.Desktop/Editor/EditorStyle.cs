using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Editor;

/// <summary>Colours and sizes of the editor's own marks over the map (selection, drawing, snapping, problems).</summary>
public static class EditorStyle
{
    public static readonly Color SelectionColour = new(80, 170, 255);
    public static readonly Color HoverColour = new(180, 220, 255, 200);
    public static readonly Color DrawingColour = new(255, 240, 120);

    /// <summary>The line from the last point drawn to the cursor.</summary>
    public static readonly Color RubberBandColour = DrawingColour * 0.7f;

    /// <summary>The line from the cursor back to the first point, for shapes that close.</summary>
    public static readonly Color ClosingLineColour = DrawingColour * 0.5f;
    public static readonly Color SnapColour = new(120, 255, 200);
    public static readonly Color ProblemColour = new(255, 90, 60);
    public static readonly Color UnreachableColour = new Color(255, 40, 40) * 0.35f;
    public static readonly Color NodeColour = new(235, 225, 200);
    public static readonly Color ImageryDimColour = new(0, 0, 0, 140);

    public const float SelectionThicknessPx = 3f;
    public const float DrawingThicknessPx = 2f;
    public const float ClosingLineThicknessPx = 1f;

    /// <summary>An entrance section is drawn this much thicker than other lines of its kind.</summary>
    public const float EntranceExtraThicknessPx = 2f;

    public const float HandleOutlineThicknessPx = 1.5f;

    /// <summary>A selected or hovered corner, boundary point or junction.</summary>
    public const float PointMarkSizePx = 12f;

    public const float EntranceMarkSizePx = 14f;
    public const float FarmyardMarkSizePx = 18f;

    /// <summary>The corners of the one selected field, and the points of a shape being drawn.</summary>
    public const float CornerMarkSizePx = 6f;

    public const float NodeSizePx = 6f;
    public const float SnapMarkerSizePx = 10f;
    public const float CursorMarkerSizePx = 4f;
    public const float ProblemMarkerSizePx = 12f;

    /// <summary>How near the cursor something must be to hit or snap to it.</summary>
    public const float PickToleranceScreenPx = 8f;

    /// <summary>A press that moves less than this is a click, not a drag.</summary>
    public const float DragThresholdScreenPx = 4f;
}
