using Godot;

namespace FarmGame.Client.Hud;

/// <summary>How far a job in progress is, from 0 to 1.</summary>
public readonly record struct JobRing(float Share, bool IsAbandoned);

/// <summary>
/// The label of a field, drawn right on the map: its number, a ring around it for each job in progress that fills
/// clockwise from the bottom, the first job innermost, and beside them how many jobs are queued.
/// </summary>
public sealed partial class FieldMark : Control, IMapLabel
{
    private const float RingPx = 4;
    private const float RingGapPx = 3;
    private const int ArcPoints = 48;

    private readonly string _number;
    private IReadOnlyList<JobRing> _rings = [];
    private int _queued;
    private LabelLook _look;

    public FieldMark(int number)
    {
        _number = number.ToString();
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public LabelLook Look
    {
        set
        {
            if (value == _look) return;
            _look = value;
            QueueRedraw();
        }
    }

    private Font Font => GetThemeFont("font", HudTheme.OnMap);

    private int FontSize => GetThemeFontSize("font_size", HudTheme.OnMap);

    private string QueuedText => _queued > 0 ? $"+{_queued}" : "";

    /// <param name="queued">How many jobs haven't started.</param>
    public void Show(IReadOnlyList<JobRing> rings, int queued)
    {
        if (queued == _queued && (ReferenceEquals(rings, _rings) || rings.SequenceEqual(_rings))) return;
        (_rings, _queued) = (rings, queued);
        FitContent();
    }

    public override void _Ready() => FitContent();

    /// <summary>The number is in the middle, so there is as much room to its left as the queued jobs need to its right.</summary>
    private void FitContent()
    {
        var side = QueuedText.Length > 0 ? HudTheme.OnMapEdgePx + WidthOf(QueuedText) : 0;
        Size = new Vector2(2 * (RadiusOf(_rings.Count) + side), 2 * RadiusOf(_rings.Count));
        QueueRedraw();
    }

    private float WidthOf(string text) => Font.GetStringSize(text, fontSize: FontSize).X;

    /// <summary>How far everything reaches from the middle with this many rings.</summary>
    private float RadiusOf(int rings) => Math.Max(WidthOf(_number), FontSize) / 2 + HudTheme.OnMapEdgePx + rings * (RingPx + RingGapPx);

    public override void _Draw()
    {
        var middle = Size / 2;
        for (var i = 0; i < _rings.Count; i++)
        {
            var (share, isAbandoned) = _rings[i];
            var radius = RadiusOf(i) + RingGapPx + RingPx / 2;
            DrawArc(middle, radius, 0, Mathf.Tau, ArcPoints, HudTheme.DarkText, RingPx + HudTheme.OnMapEdgePx, true);
            DrawArc(middle, radius, 0, Mathf.Tau, ArcPoints, isAbandoned ? HudTheme.StrongLine : HudTheme.JobLeft, RingPx, true);
            if (share > 0) DrawArc(middle, radius, Mathf.Pi / 2, Mathf.Pi / 2 + Mathf.Tau * share, ArcPoints, isAbandoned ? HudTheme.Alert : HudTheme.JobDone, RingPx, true);
        }

        var isInverse = _look is LabelLook.Hovered or LabelLook.Front;
        var colour = _look.DropTiming() is { } timing ? OrderMark.Colour(timing) : isInverse ? HudTheme.DarkText : _rings.Any(r => r.IsAbandoned) ? HudTheme.Alert : HudTheme.Text;
        Write(_number, middle.X - WidthOf(_number) / 2, colour, isInverse ? HudTheme.Light : HudTheme.DarkText);
        if (QueuedText.Length > 0) Write(QueuedText, middle.X + RadiusOf(_rings.Count) + HudTheme.OnMapEdgePx, HudTheme.Later, HudTheme.DarkText);
    }

    private void Write(string text, float x, Color colour, Color edge)
    {
        var at = new Vector2(x, (Size.Y + Font.GetAscent(FontSize) - Font.GetDescent(FontSize)) / 2);
        DrawStringOutline(Font, at, text, fontSize: FontSize, size: 2 * HudTheme.OnMapEdgePx, modulate: edge);
        DrawString(Font, at, text, fontSize: FontSize, modulate: colour);
    }
}
