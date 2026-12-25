using System.Text;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Editor;

/// <summary>The editor's keys, shown with F1.</summary>
public sealed class EditorHelp(UiStyle ui)
{
    private readonly StringBuilder _text = new(
        "V Select   F Field   I Island   C Split   R Road\n" +
        "N Entrance   B Boundary   M Farmyard   K Scale\n" +
        "J   join the selected fields\n" +
        "Del   delete the selection\n" +
        "Shift+click   add to or take from the selection\n" +
        "Alt   place freely; drag one corner on its own\n" +
        "Enter / double-click   finish drawing\n" +
        "Backspace   take back the last point\n" +
        "Esc   cancel, clear the selection, close\n" +
        "Ctrl+Z / Ctrl+Y   undo / redo\n" +
        "Ctrl+S / Ctrl+Shift+S   save / save as\n" +
        "Tab   show / hide map content\n" +
        "O   dim the image\n" +
        "WASD, right drag, wheel   move the view\n" +
        "F1   hide this help");

    public bool Visible { get; set; } = true;

    public void Draw(SpriteBatch spriteBatch, Vector2 topLeft) => ui.DrawTextPanel(spriteBatch, _text, topLeft);
}
