using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A small picture of what an option about a job does: the job there is in grey, and what the option adds in the colour of the order. Time runs to the right.</summary>
public sealed partial class JobGlyph : Control
{
    public static readonly Vector2 SizePx = new(44, 22);

    private const float BarPx = 7;

    /// <summary>The bars are on two lanes, or between them if there is only one.</summary>
    private const float Upper = 3, Lower = 12, Between = 7.5f;

    private readonly JobAction _action;
    private readonly Color _colour;

    public JobGlyph(JobAction action, Color colour)
    {
        (_action, _colour) = (action, colour);
        CustomMinimumSize = SizePx;
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        switch (_action)
        {
            case JobAction.New:
                Bar(6, 38, Between, _colour);
                break;
            case JobAction.Join:
                Bar(2, 42, Upper, HudTheme.Drive);
                Bar(2, 42, Lower, _colour);
                break;
            case JobAction.Follow:
                Bar(2, 29, Upper, HudTheme.Drive);
                Bar(14, 42, Lower, _colour);
                break;
            case JobAction.After:
                Bar(2, 19, Between, HudTheme.Drive);
                DrawRect(new Rect2(21, Upper, 2, Lower + BarPx - Upper), HudTheme.Drive);
                Bar(25, 42, Between, _colour);
                break;
            case JobAction.Support:
                Bar(2, 42, Upper, HudTheme.Drive);
                DrawRect(new Rect2(9, Lower + 1, 22, BarPx), _colour, filled: false, 2);
                DrawRect(new Rect2(32, Lower + BarPx - 1, 6, 2), _colour);
                break;
            case JobAction.WaitFor:
                Bar(2, 27, Between, HudTheme.Drive);
                DrawColoredPolygon([new(31, Upper), new(41, Upper), new(36, 11)], _colour);
                DrawColoredPolygon([new(31, Lower + BarPx), new(36, 11), new(41, Lower + BarPx)], _colour);
                break;
            default:
                throw new InvalidOperationException($"{_action} has no picture.");
        }
    }

    private void Bar(float from, float to, float top, Color colour) => DrawRect(new Rect2(from, top, to - from, BarPx), colour);
}
