using FarmGame.Desktop.Editor.Model;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>K: sets the map's scale from two points a known distance apart.</summary>
public sealed class ScaleTool : PolylineTool
{
    public override string Name => "Scale";
    public override Keys Key => Keys.K;
    protected override bool Closed => false;
    protected override int? MaxPoints => 2;
    protected override SnapTargets Targets => SnapTargets.All;
    protected override string StartHint => "Click two points whose distance apart you know, such as the ends of a field edge you have measured.";

    protected override void Finish(IReadOnlyList<Snap> points, IToolHost host)
    {
        var dx = (double)points[1].Point.X - points[0].Point.X;
        var dy = (double)points[1].Point.Y - points[0].Point.Y;
        var distancePx = Math.Sqrt(dx * dx + dy * dy);
        var current = host.Document.Map.MetresPerPixel is { } mpp ? NumberText.Format(distancePx * mpp) : "";
        host.ShowDialog(Dialog.Prompt(
            "Set the scale",
            $"The points are {NumberText.Format(distancePx, 1)} pixels apart. How far apart are they on the ground, in metres?",
            current,
            "Set scale",
            text => NumberText.TryParsePositive(text, out _) ? null : "Type a distance in metres, such as 125 or 87.5.",
            text =>
            {
                NumberText.TryParsePositive(text, out var metres);
                host.Apply(MapEdits.SetScale(host.Document.Map, distancePx, metres));
            }));
    }
}
