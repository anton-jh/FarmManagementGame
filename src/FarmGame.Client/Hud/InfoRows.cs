using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Label and value pairs whose number can change. Rows are kept and reused.</summary>
public sealed partial class InfoRows : VBoxContainer
{
    private sealed record Row(HBoxContainer Box, ColorRect Swatch, TextureRect Icon, Label Name, Label Value);

    private readonly List<Row> _rows = [];
    private int _used;

    public InfoRows() => AddThemeConstantOverride("separation", HudTheme.Gap / 2);

    /// <summary>Call before adding the rows to show now.</summary>
    public void Begin() => _used = 0;

    public void Add(string name, string value, Color? swatch = null, bool isAlert = false, OrderTiming? timing = null)
    {
        if (_used == _rows.Count) _rows.Add(NewRow());
        var row = _rows[_used++];
        row.Box.Visible = true;
        row.Swatch.Visible = swatch is not null;
        if (swatch is { } colour) row.Swatch.Color = colour;
        row.Icon.Visible = timing is not null;
        if (timing is { } shown) row.Icon.Texture = OrderMark.Icon(shown, this);
        row.Name.Text = name;
        row.Value.Text = value;
        if (isAlert) row.Value.AddThemeColorOverride("font_color", HudTheme.Alert);
        else row.Value.RemoveThemeColorOverride("font_color");
    }

    /// <summary>Call after adding the rows; hides those left over.</summary>
    public void End()
    {
        for (var i = _used; i < _rows.Count; i++) _rows[i].Box.Visible = false;
    }

    private Row NewRow()
    {
        var row = new Row(new HBoxContainer(), NewSwatch(), new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered },
            new Label { ThemeTypeVariation = HudTheme.Muted, SizeFlagsHorizontal = SizeFlags.ExpandFill },
            new Label { HorizontalAlignment = HorizontalAlignment.Right });
        foreach (var part in (ReadOnlySpan<Control>)[row.Swatch, row.Icon, row.Name, row.Value]) row.Box.AddChild(part);
        AddChild(row.Box);
        return row;
    }

    private static ColorRect NewSwatch() => new() { CustomMinimumSize = new Vector2(14, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
}
