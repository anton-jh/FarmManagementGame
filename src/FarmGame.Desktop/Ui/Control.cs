using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <summary>A UI element with screen-space bounds, placed by its screen and run by a <see cref="UiRoot"/>.</summary>
public abstract class Control
{
    private Rectangle _bounds;

    public Rectangle Bounds
    {
        get => _bounds;
        set
        {
            if (_bounds == value) return;
            _bounds = value;
            OnBoundsChanged();
        }
    }

    public bool Enabled { get; set; } = true;

    public bool Visible { get; set; } = true;

    /// <summary>Called once per frame while the control can take input.</summary>
    public virtual void Update(UiFrame frame)
    {
    }

    public abstract void Draw(SpriteBatch spriteBatch, UiStyle ui);

    /// <summary>Recompute anything that depends on the size, such as cut-short text.</summary>
    protected virtual void OnBoundsChanged()
    {
    }
}
