using FarmGame.Core.Maps;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>One editor tool: what the left mouse button does on the map.</summary>
public interface IEditorTool
{
    string Name { get; }

    Keys Key { get; }

    /// <summary>The tool measures in metres, so it can't be used until the map's scale is set.</summary>
    bool NeedsScale => false;

    /// <summary>What to do next, for the status bar.</summary>
    string Hint(IToolHost host);

    void Update(ToolInput input, IToolHost host);

    /// <summary>The map to show while the tool is part way through an edit, such as a corner being dragged.</summary>
    MapDefinition? Preview => null;

    /// <summary>Drops what is being drawn or dragged. False if there was nothing to drop.</summary>
    bool Cancel();

    void Draw(ToolCanvas canvas);
}
