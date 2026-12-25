using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>R: draws a road. Points on a junction join it; points on a road make a junction there.</summary>
public sealed class RoadTool : PolylineTool
{
    public const double DefaultWidthMetres = 4;

    public override string Name => "Road";
    public override Keys Key => Keys.R;
    public override bool NeedsScale => true;
    protected override bool Closed => false;
    protected override SnapTargets Targets => SnapTargets.All;
    protected override string StartHint => "Click the road's first point. Clicking on a road or junction joins the new road to it.";

    /// <summary>Width of the roads drawn next.</summary>
    public double WidthMetres { get; set; } = DefaultWidthMetres;

    protected override void Finish(IReadOnlyList<Snap> points, IToolHost host) =>
        host.Apply(RoadEdits.AddRoad(host.Document.Map, points.Select(p => p.ToRoadAnchor()).ToList(), WidthMetres));
}
