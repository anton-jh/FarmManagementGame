using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>M: puts a farmyard on a road junction, making the junction if the click is on a road or open ground.</summary>
public sealed class FarmyardTool : IEditorTool
{
    private Snap? _cursor;

    public string Name => "Farmyard";

    public Keys Key => Keys.M;

    public string Hint(IToolHost host) => "Click a road junction or a road to put a farmyard there. Vehicles start from farmyards.";

    public void Update(ToolInput input, IToolHost host)
    {
        _cursor = input.OverMap ? host.Snap(input.World, SnapTargets.Roads) : null;
        if (!input.Pressed || _cursor is not { } at) return;
        var (map, node) = RoadEdits.Place(host.Document.Map, at.ToRoadAnchor());
        host.Apply(FarmyardEdits.Add(map, node));
    }

    public bool Cancel() => false;

    public void Draw(ToolCanvas canvas)
    {
        if (_cursor is { } snap) canvas.SnapMarker(snap);
    }
}
