using System.Globalization;
using FarmGame.Core.FieldWork;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What a picture in a menu of orders or a label on the map stands for.</summary>
public enum MenuIcon { Spot, Farmyard, Empty, Attach, Detach, Swap, Leave, Wait, Park, Clear, Remove, Copy, Continue, Tillage, Seeding, Harvesting, Drive, Idle, Problem }

/// <summary>The pictures in menus of orders and labels. They are white, so that whatever shows one gives it its colour.</summary>
public static class MenuIcons
{
    public const int SmallSizePx = 14;

    private const int SizePx = 20;

    private static readonly StringName Type = "MenuIcon", SmallType = "SmallMenuIcon";

    /// <summary>SVG in a square of 16 by 16, drawn with lines unless a shape says otherwise.</summary>
    private static readonly (MenuIcon Icon, string Shape)[] Shapes =
    [
        (MenuIcon.Spot, "<path d='M8 14.8 C5 11 3.2 8.6 3.2 6 C3.2 3.2 5.3 1.2 8 1.2 C10.7 1.2 12.8 3.2 12.8 6 C12.8 8.6 11 11 8 14.8 Z'/><circle cx='8' cy='6' r='1.7'/>"),
        (MenuIcon.Farmyard, "<path d='M1.2 8 L8 2 L14.8 8 M3.4 6.6 V14 H12.6 V6.6 M6.4 14 V9.6 H9.6 V14'/>"),
        (MenuIcon.Empty, "<path d='M1.5 3.5 L10.5 1.5 L11.5 6.5 L3.5 8.3 Z'/><path d='M4 14.5 L9.5 9 L15 14.5 Z' fill='white'/>"),
        (MenuIcon.Attach, "<rect x='1' y='5' width='8.4' height='6' rx='3'/><rect x='6.6' y='5' width='8.4' height='6' rx='3'/>"),
        (MenuIcon.Detach, "<path d='M5.6 5 H4 C2.3 5 1 6.3 1 8 C1 9.7 2.3 11 4 11 H5.6 M10.4 5 H12 C13.7 5 15 6.3 15 8 C15 9.7 13.7 11 12 11 H10.4 M8 1.5 V4 M8 12 V14.5'/>"),
        (MenuIcon.Swap, "<path d='M2 5 H13.5 M10.5 2 L13.5 5 L10.5 8 M14 11 H2.5 M5.5 8 L2.5 11 L5.5 14'/>"),
        (MenuIcon.Leave, "<path d='M8 1.5 V10 M4.5 6.5 L8 10 L11.5 6.5 M2 14 H14'/>"),
        (MenuIcon.Wait, "<path d='M3.5 1.5 H12.5 M3.5 14.5 H12.5 M4.8 1.5 V4 L8 8 L11.2 4 V1.5 M4.8 14.5 V12 L8 8 L11.2 12 V14.5'/>"),
        (MenuIcon.Park, "<rect x='1.5' y='1.5' width='13' height='13' rx='2'/><path d='M6 12 V4.2 H8.6 C10 4.2 11 5.1 11 6.4 C11 7.7 10 8.6 8.6 8.6 H6'/>"),
        (MenuIcon.Clear, "<path d='M1.5 3.5 H14.5 M1.5 8 H8 M1.5 12.5 H8 M10.3 8.8 L14.7 13.2 M14.7 8.8 L10.3 13.2'/>"),
        (MenuIcon.Remove, "<path d='M3.5 3.5 L12.5 12.5 M12.5 3.5 L3.5 12.5'/>"),
        (MenuIcon.Copy, "<rect x='5.5' y='5.5' width='9' height='9' rx='1.5'/><path d='M10.5 5.5 V3 C10.5 2.2 9.8 1.5 9 1.5 H3 C2.2 1.5 1.5 2.2 1.5 3 V9 C1.5 9.8 2.2 10.5 3 10.5 H5.5'/>"),
        (MenuIcon.Continue, "<path d='M1.5 8 H13.5 M9 3.5 L13.5 8 L9 12.5'/>"),
        (MenuIcon.Tillage, "<path d='M1 3.5 H15 M3.5 3.5 V9.5 L1.8 13 M8 3.5 V9.5 L6.3 13 M12.5 3.5 V9.5 L10.8 13'/>"),
        (MenuIcon.Seeding, "<path d='M2 2 H14 L11 7 H5 Z'/><g fill='white' stroke='none'><circle cx='8' cy='10' r='1.3'/><circle cx='4.5' cy='13.4' r='1.3'/><circle cx='11.5' cy='13.4' r='1.3'/></g>"),
        (MenuIcon.Harvesting, "<path d='M8 15.2 V1.5 M8 6 L4.6 2.9 M8 6 L11.4 2.9 M8 9.6 L4.6 6.5 M8 9.6 L11.4 6.5 M8 13.2 L4.6 10.1 M8 13.2 L11.4 10.1'/>"),
        (MenuIcon.Drive, "<circle cx='8' cy='8' r='6.6'/><path d='M1.6 7.6 H14.4 M8 7.6 V14.4'/>"),
        (MenuIcon.Idle, "<path d='M5 3 V13 M11 3 V13'/>"),
        (MenuIcon.Problem, "<path d='M8 1.8 L15 14 H1 Z M8 6.4 V9.6 M8 11.8 V11.9'/>"),
    ];

    public static void AddTo(Theme theme)
    {
        foreach (var (icon, shape) in Shapes)
            foreach (var (type, sizePx) in new[] { (Type, SizePx), (SmallType, SmallSizePx) })
                theme.SetIcon(icon.ToString(), type, Draw($"<g fill='none' stroke='white' stroke-width='1.6' stroke-linejoin='round' stroke-linecap='round'>{shape}</g>", sizePx));
    }

    /// <param name="shownIn">What shows it, which must be in the interface already.</param>
    public static Texture2D Of(MenuIcon icon, Control shownIn) => shownIn.GetThemeIcon(icon.ToString(), Type);

    /// <param name="shownIn">What shows it, which must be in the interface already.</param>
    public static Texture2D SmallOf(MenuIcon icon, Control shownIn) => shownIn.GetThemeIcon(icon.ToString(), SmallType);

    /// <summary>The picture for field work with such an implement.</summary>
    public static MenuIcon For(ImplementKind kind) => kind switch
    {
        ImplementKind.Tillage => MenuIcon.Tillage,
        ImplementKind.Seeding => MenuIcon.Seeding,
        ImplementKind.Harvesting => MenuIcon.Harvesting,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No field work is done with it."),
    };

    /// <param name="shape">SVG in a square of 16 by 16.</param>
    public static ImageTexture Draw(string shape, int sizePx)
    {
        var image = new Image();
        var error = image.LoadSvgFromString(string.Create(CultureInfo.InvariantCulture, $"<svg xmlns='http://www.w3.org/2000/svg' width='{sizePx}' height='{sizePx}' viewBox='0 0 16 16'>{shape}</svg>"));
        if (error != Error.Ok) throw new InvalidOperationException($"An icon can't be drawn: {error}.");
        return ImageTexture.CreateFromImage(image);
    }
}
