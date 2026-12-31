using FarmGame.Client.Vehicles;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The label of a vehicle or an implement: small, with its picture and for a vehicle its number and what it does as a
/// picture. While it stands out, it says all that in words.
/// </summary>
public sealed partial class MachineTag : PanelContainer, IMapLabel
{
    private static readonly Vector2I VehiclePicturePx = new(56, 36), ImplementPicturePx = new(42, 27);

    private readonly string _name;
    private readonly string _shortName;
    private readonly MachinePreview _picture;
    private readonly Label _nameLabel = new() { ThemeTypeVariation = HudTheme.Heading };
    private readonly HBoxContainer _stateRow = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly TextureRect _icon = new() { StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label _state = new();
    private LabelLook _look;
    private ActivityMark? _mark;

    public MachineTag(MachineModels models, Vehicle vehicle) : this(models, vehicle.Name, vehicle.Number.ToString(), VehiclePicturePx) => ShowMounted(vehicle);

    public MachineTag(MachineModels models, FarmImplement implement) : this(models, implement.Implement.Name, "", ImplementPicturePx) => _picture.Show(implement.Implement);

    private MachineTag(MachineModels models, string name, string shortName, Vector2I picturePx)
    {
        (_name, _shortName) = (name, shortName);
        MouseFilter = MouseFilterEnum.Ignore;
        _picture = new MachinePreview(models, picturePx) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _stateRow.AddThemeConstantOverride("separation", HudTheme.Gap / 2);
        _stateRow.AddChild(_icon);
        _stateRow.AddChild(_state);
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(_nameLabel);
        lines.AddChild(_stateRow);
        var parts = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        parts.AddThemeConstantOverride("separation", HudTheme.Gap / 2);
        parts.AddChild(_picture);
        parts.AddChild(lines);
        AddChild(parts);
        ShowLook();
    }

    public LabelLook Look
    {
        set
        {
            if (value == _look) return;
            _look = value;
            ShowLook();
        }
    }

    public float PictureWidthPx => _picture.CustomMinimumSize.X;

    /// <summary>Whether it has the picture. An implement's label then has its name instead.</summary>
    public bool HasPicture
    {
        get => _picture.Visible;
        set
        {
            if (value == _picture.Visible) return;
            _picture.Visible = value;
            ShowLook();
        }
    }

    public void ShowMounted(Vehicle vehicle) => _picture.Show(vehicle);

    public void ShowState(ActivityMark mark, string state)
    {
        (_mark, _state.Text) = (mark, state);
        _icon.Texture = MenuIcons.SmallOf(mark.Icon, this);
        ShowLook();
    }

    private void ShowLook()
    {
        var isLong = _look != LabelLook.Normal;
        ThemeTypeVariation = _look.TagStyle();
        _nameLabel.Text = isLong || _shortName.Length == 0 && !HasPicture ? _name : _shortName;
        _nameLabel.Visible = _nameLabel.Text.Length > 0;
        _stateRow.Visible = _mark is not null;
        _state.Visible = isLong;
        _nameLabel.AddThemeColorOverride("font_color", _look.TextColour());
        _state.AddThemeColorOverride("font_color", _look.TextColour());
        if (_mark is { } mark) _icon.SelfModulate = _look == LabelLook.Front ? _look.TextColour() : mark.Colour;
    }
}
