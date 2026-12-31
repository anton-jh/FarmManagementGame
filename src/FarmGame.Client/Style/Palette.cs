using FarmGame.Core.Ground;
using Godot;

namespace FarmGame.Client.Style;

/// <summary>The game's colours. Ground colours are what the player sees; overlay colours are the overlays' legend.</summary>
public static class Palette
{
    public static readonly Color Background = new("646c6d");
    public static readonly Color BackdropLine = new("7f8685");
    public static readonly Color Grass = new("79894f");
    public static readonly Color Verge = new("6d7a45");
    public static readonly Color RoadShoulder = new("827a62");
    public static readonly Color Road = new("9b968c");
    public static readonly Color Yard = new("a89e8b");
    public static readonly Color Water = new("5d7f86");
    public static readonly Color Bark = new("5e4c3b");
    public static readonly Color Broadleaf = new("5c7339");
    public static readonly Color Ash = new("738442");
    public static readonly Color Conifer = new("46603d");
    public static readonly Color Hedge = new("4f6735");
    public static readonly Color BarnWall = new("9a4238");
    public static readonly Color BarnRoof = new("6a6f74");
    public static readonly Color Silo = new("c4c8c8");
    public static readonly Color VehicleBody = new("8f2f26");
    public static readonly Color ImplementBody = new("2f6489");
    public static readonly Color MachineDark = new("2c3033");
    public static readonly Color MachineFrame = new("3d4246");
    public static readonly Color MachineSteel = new("8f9598");
    public static readonly Color MachineGlass = new("35454d");
    public static readonly Color WheelRim = new("c9cbc8");
    public static readonly Color Tyre = new("1f2123");
    public static readonly Color TyreTread = new("2b2d2f");
    public static readonly Color Headlight = new("e8e6da");
    public static readonly Color TailLight = new("a02a22");
    public static readonly Color Beacon = new("d98a1f");
    public static readonly Color DarkWindow = new("3a4247");
    public static readonly Color LampLight = new("ffdca6");

    public static Color Ground(GroundCover cover) => cover switch
    {
        GroundCover.Unfarmed => Grass,
        GroundCover.Stubble => new Color("c9ae76"),
        GroundCover.Cultivated => new Color("755a47"),
        GroundCover.Drilled => new Color("8f7058"),
        GroundCover.YoungCrop => new Color("62823f"),
        GroundCover.RipeCrop => new Color("c99c50"),
        _ => throw new ArgumentOutOfRangeException(nameof(cover), cover, null),
    };

    public static Color Overlay(GroundCover cover) => cover switch
    {
        GroundCover.Unfarmed => new Color("00000000"),
        GroundCover.Stubble => new Color("e6cf8a"),
        GroundCover.Cultivated => new Color("9a5b43"),
        GroundCover.Drilled => new Color("6f6aa8"),
        GroundCover.YoungCrop => new Color("6aa886"),
        GroundCover.RipeCrop => new Color("d98f45"),
        _ => throw new ArgumentOutOfRangeException(nameof(cover), cover, null),
    };

    private static readonly Color[] HeightRamp =
        [new("3b6b75"), new("4f8a85"), new("7aa488"), new("a9b98a"), new("cfc893"), new("d3b683"), new("c99d72"), new("e3cdb8")];

    /// <summary>The height overlay's colour for a step, 0 being the lowest.</summary>
    public static Color HeightStep(int step, int steps)
    {
        var at = steps > 1 ? (float)step / (steps - 1) * (HeightRamp.Length - 1) : 0;
        var low = Math.Min((int)at, HeightRamp.Length - 2);
        return HeightRamp[low].Lerp(HeightRamp[low + 1], at - low);
    }

    public static readonly Color OverlayFieldEdge = new("2b3032");
    public static readonly Color FieldOutline = new("ffffff");
    public static readonly Color HoverOutline = new("ffffff");
    public static readonly Color PathAhead = new("ffd54a");
}
