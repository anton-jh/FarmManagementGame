namespace FarmGame.Client.Overlays;

/// <summary>Information painted over the ground. The values are the shaders' <c>overlay</c>.</summary>
public enum Overlay
{
    None = 0,
    GroundCover = 1,
    Height = 2,
}

/// <summary>The overlay the player has chosen.</summary>
public sealed class OverlayChoice(Overlay shown)
{
    public event Action? Changed;

    public Overlay Shown
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            Changed?.Invoke();
        }
    } = shown;
}
