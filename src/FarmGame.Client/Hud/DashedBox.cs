using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A panel with a dashed edge, which Godot's own style boxes don't have.</summary>
public sealed partial class DashedBox : StyleBox
{
    private const float DashPx = 7, GapPx = 5;

    public Color Fill { get; init; }

    public Color Edge { get; init; }

    public float EdgePx { get; init; }

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        RenderingServer.CanvasItemAddRect(toCanvasItem, rect, Fill);
        for (var x = 0f; x < rect.Size.X; x += DashPx + GapPx)
        {
            var dash = new Vector2(Math.Min(DashPx, rect.Size.X - x), EdgePx);
            RenderingServer.CanvasItemAddRect(toCanvasItem, new Rect2(rect.Position + new Vector2(x, 0), dash), Edge);
            RenderingServer.CanvasItemAddRect(toCanvasItem, new Rect2(rect.Position + new Vector2(x, rect.Size.Y - EdgePx), dash), Edge);
        }
        for (var y = 0f; y < rect.Size.Y; y += DashPx + GapPx)
        {
            var dash = new Vector2(EdgePx, Math.Min(DashPx, rect.Size.Y - y));
            RenderingServer.CanvasItemAddRect(toCanvasItem, new Rect2(rect.Position + new Vector2(0, y), dash), Edge);
            RenderingServer.CanvasItemAddRect(toCanvasItem, new Rect2(rect.Position + new Vector2(rect.Size.X - EdgePx, y), dash), Edge);
        }
    }
}
