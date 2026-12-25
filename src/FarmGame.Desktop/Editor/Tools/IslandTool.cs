using FarmGame.Core.Maps.Content;
using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>I: cuts an island out of the selected field.</summary>
public sealed class IslandTool : PolylineTool
{
    public override string Name => "Island";
    public override Keys Key => Keys.I;
    protected override bool Closed => true;
    protected override SnapTargets Targets => SnapTargets.All;
    protected override string StartHint => "Click the island's first corner. Drawing over the field's edge cuts the edge back.";

    protected override string? Unavailable(IToolHost host) => SelectedField(host) is null ? "Select one field first (Select tool, V)." : null;

    protected override void Finish(IReadOnlyList<Snap> points, IToolHost host)
    {
        if (SelectedField(host) is not { } field) return;
        host.Apply(FieldEdits.AddIsland(host.Document.Map, host.Document.Fields, field, points.Select(p => p.Point).ToList()));
    }

    internal static FieldId? SelectedField(IToolHost host) =>
        host.Document.Selection is [FieldItem only] ? only.Field : null;
}
