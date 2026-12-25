using FarmGame.Core.Maps.Content;
using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Map.Overlays;

/// <summary>Colours and sizes of everything drawn over the map imagery, shared by the game view and the map editor.</summary>
public static class OverlayStyle
{
    /// <summary>Field fills, picked by field ID so a field keeps its colour while the map is edited. Translucent so the imagery shows through.</summary>
    private static readonly Color[] FieldFillColours =
    [
        new Color(240, 200, 60) * 0.28f,
        new Color(90, 200, 230) * 0.28f,
        new Color(230, 110, 170) * 0.28f,
        new Color(140, 220, 100) * 0.28f,
        new Color(250, 140, 70) * 0.28f,
        new Color(170, 140, 240) * 0.28f,
    ];

    public static Color FieldFillColour(FieldId id) => FieldFillColours[id.Value % FieldFillColours.Length];

    public static readonly Color FieldOutlineColour = new(255, 255, 255, 200);
    public static readonly Color RoadColour = new(235, 225, 200, 220);
    public static readonly Color BoundaryColour = new(245, 135, 30);
    public static readonly Color EntranceColour = new(80, 230, 120);
    public static readonly Color FarmyardColour = new(230, 70, 60);
    public static readonly Color LabelColour = Color.White;
    public static readonly Color LabelShadowColour = new(0, 0, 0, 200);

    public const float FieldOutlineThicknessPx = 1.5f;
    public const float BoundaryThicknessPx = 3f;
    public const float EntranceSectionThicknessPx = 4f;

    /// <summary>Roads are drawn at their real width, but never thinner than this on screen.</summary>
    public const float MinRoadThicknessPx = 2f;

    public const float EntranceMarkerSizePx = 9f;
    public const float FarmyardMarkerSizePx = 14f;
}
