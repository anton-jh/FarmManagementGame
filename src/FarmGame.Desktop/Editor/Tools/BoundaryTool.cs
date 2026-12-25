using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>B: draws a boundary, which blocks access between fields and from roads inside fields.</summary>
public sealed class BoundaryTool : PolylineTool
{
    public override string Name => "Boundary";
    public override Keys Key => Keys.B;
    protected override bool Closed => false;
    protected override SnapTargets Targets => SnapTargets.All;
    protected override string StartHint => "Click the boundary's first point. Boundaries block the way between fields and from roads inside fields; entrances still let through.";

    protected override void Finish(IReadOnlyList<Snap> points, IToolHost host) =>
        host.Apply(BoundaryEdits.Add(host.Document.Map, points.Select(p => p.Point).ToList()));
}
