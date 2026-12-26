using FarmGame.Core.Ground;
using Godot;

namespace FarmGame.Client.Style;

/// <summary>The game's colours. Ground colours are what the player sees; layer colours are the map layers' key.</summary>
public static class Palette
{
    public static readonly Color Background = new("c9d4d8");
    public static readonly Color Grass = new("8fae6b");
    public static readonly Color Road = new("8b8a86");
    public static readonly Color Yard = new("b5ab97");
    public static readonly Color Water = new("6fa3b5");
    public static readonly Color Bark = new("7a624c");
    public static readonly Color Broadleaf = new("6b9152");
    public static readonly Color Conifer = new("4d7755");
    public static readonly Color Hedge = new("5f8450");
    public static readonly Color BarnWall = new("a5493f");
    public static readonly Color BarnRoof = new("5b6068");
    public static readonly Color Silo = new("cfd3d4");
    public static readonly Color MachineBody = new("d8502f");
    public static readonly Color MachineDark = new("33383d");
    public static readonly Color MachineGlass = new("a9cfdb");
    public static readonly Color MachineMetal = new("c2c6c8");
    public static readonly Color ImplementBody = new("2f6f9f");

    /// <summary>The cut edge of the map, top to bottom, each down to a depth in metres. Decoration: the depths are exaggerated and don't show the soil's state.</summary>
    public static readonly (Color Colour, float ToDepthMetres)[] CutEdge =
    [
        (new Color("6b4c34"), 5f),
        (new Color("94693f"), 14f),
        (new Color("b08a5e"), 30f),
        (new Color("8d8379"), float.PositiveInfinity),
    ];

    public static Color Ground(GroundCover cover) => cover switch
    {
        GroundCover.Unfarmed => Grass,
        GroundCover.Stubble => new Color("d3bd84"),
        GroundCover.Cultivated => new Color("8a6547"),
        GroundCover.Drilled => new Color("a07c58"),
        GroundCover.YoungCrop => new Color("7fa84f"),
        GroundCover.RipeCrop => new Color("dcb653"),
        _ => throw new ArgumentOutOfRangeException(nameof(cover), cover, null),
    };

    public static Color Layer(GroundCover cover) => cover switch
    {
        GroundCover.Unfarmed => new Color("00000000"),
        GroundCover.Stubble => new Color("f2d16b"),
        GroundCover.Cultivated => new Color("b5533c"),
        GroundCover.Drilled => new Color("8e63ce"),
        GroundCover.YoungCrop => new Color("4fc26b"),
        GroundCover.RipeCrop => new Color("f08c2e"),
        _ => throw new ArgumentOutOfRangeException(nameof(cover), cover, null),
    };

    public static readonly Color LayerLow = new("2b6cb0");
    public static readonly Color LayerHigh = new("f6e05e");

    public static string Name(GroundCover cover) => cover switch
    {
        GroundCover.Unfarmed => "Not a field",
        GroundCover.Stubble => "Stubble",
        GroundCover.Cultivated => "Cultivated",
        GroundCover.Drilled => "Drilled",
        GroundCover.YoungCrop => "Young crop",
        GroundCover.RipeCrop => "Ripe crop",
        _ => throw new ArgumentOutOfRangeException(nameof(cover), cover, null),
    };
}
