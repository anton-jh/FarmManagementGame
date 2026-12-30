using FarmGame.Client.Vehicles;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A button with a picture of a machine, its name and a line about it.</summary>
public sealed partial class MachineCard : Button
{
    private static readonly Vector2I PictureSizePx = new(148, 92);
    private const float TextHeightPx = 68;

    private readonly Label _about = new()
    {
        ThemeTypeVariation = HudTheme.Muted,
        HorizontalAlignment = HorizontalAlignment.Center,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        MaxLinesVisible = 2,
        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
    };

    public MachineCard(MachineModels models, string name)
    {
        ThemeTypeVariation = HudTheme.Card;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(PictureSizePx.X + 2 * HudTheme.Gap, PictureSizePx.Y + TextHeightPx + 2 * HudTheme.Gap);
        Picture = new MachinePreview(models, PictureSizePx);

        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        lines.AddThemeConstantOverride("separation", 0);
        lines.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, HudTheme.Gap);
        lines.AddChild(Picture);
        lines.AddChild(new Label { Text = name, ThemeTypeVariation = HudTheme.Heading, HorizontalAlignment = HorizontalAlignment.Center });
        lines.AddChild(_about);
        AddChild(lines);
    }

    /// <summary>Raised with where on the screen.</summary>
    public event Action<Vector2>? RightClicked;

    /// <summary>Raised when the left button goes down on it, with where on the screen.</summary>
    public event Action<Vector2>? Grabbed;

    /// <summary>Whether the last click was the second of a double click.</summary>
    public bool IsDoubleClick { get; private set; }

    public MachinePreview Picture { get; }

    public string About
    {
        set => _about.Text = value;
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press:
                IsDoubleClick = press.DoubleClick;
                Grabbed?.Invoke(press.GlobalPosition);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false } click:
                RightClicked?.Invoke(click.GlobalPosition);
                AcceptEvent();
                break;
        }
    }
}
