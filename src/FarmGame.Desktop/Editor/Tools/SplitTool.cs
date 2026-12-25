using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>C: cuts the selected field in two along a line.</summary>
public sealed class SplitTool : PolylineTool
{
    public override string Name => "Split";
    public override Keys Key => Keys.C;
    protected override bool Closed => false;
    protected override SnapTargets Targets => SnapTargets.All;
    protected override string StartHint => "Draw a line across the field, starting outside it. The line carries on straight past its ends.";

    protected override string? Unavailable(IToolHost host) => IslandTool.SelectedField(host) is null ? "Select one field first (Select tool, V)." : null;

    protected override void Finish(IReadOnlyList<Snap> points, IToolHost host)
    {
        if (IslandTool.SelectedField(host) is not { } field) return;
        host.Apply(FieldEdits.Split(host.Document.Map, host.Document.Fields, field, points.Select(p => p.Point).ToList()));
    }
}
