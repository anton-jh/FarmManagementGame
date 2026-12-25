using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>F: draws a new field's outline.</summary>
public sealed class FieldTool : PolylineTool
{
    public override string Name => "Field";
    public override Keys Key => Keys.F;
    protected override bool Closed => true;
    protected override SnapTargets Targets => SnapTargets.All;
    protected override string StartHint => "Click the new field's first corner. Corners snap to what is already there; hold Alt to place them freely.";

    protected override void Finish(IReadOnlyList<Snap> points, IToolHost host) =>
        host.Apply(FieldEdits.Add(host.Document.Map, host.Document.Fields, points.Select(p => p.Point).ToList(), points));
}
