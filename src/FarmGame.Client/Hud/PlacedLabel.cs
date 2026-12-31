using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A label on the map and its place around what it is about. It glides when it gets another place.</summary>
public sealed class PlacedLabel
{
    /// <summary>The place right on top of what a label is about, only for fields.</summary>
    public const int Middle = 0;

    private const float StepPx = 60;
    private const int DistanceSteps = 6;
    private const float SparePx = 12;
    private const float GlideSeconds = 0.08f;

    /// <summary>Where a label may go, tried in order: the direction from what it is about, with (0, 0) for its middle.</summary>
    private static readonly (Vector2 Direction, float FurtherPx)[] Places =
    [
        (Vector2.Zero, -StepPx),
        .. from step in Enumerable.Range(0, DistanceSteps)
           from side in new Vector2[] { new(1, -1), new(-1, -1), new(1, 1), new(-1, 1) }
           select (side, step * StepPx),
    ];

    /// <summary>Between two places while it glides.</summary>
    private Vector2 _direction;
    private float _furtherPx;

    /// <summary>The size it is given room for.</summary>
    private Vector2 _roomPx;
    private bool _isPlaced;

    /// <summary>What it is about.</summary>
    public required object Subject { get; init; }

    /// <summary>An <see cref="IMapLabel"/>.</summary>
    public required Control Control { get; init; }

    /// <summary>Whether it can be in the middle.</summary>
    public bool CanBeInMiddle { get; init; }

    /// <summary>What it is placed around on the screen.</summary>
    public Vector2 Anchor { get; set; }
    public float DistancePx { get; set; }
    public int Place { get; set; } = Middle + 1;

    /// <summary>Where it is once it has stopped gliding.</summary>
    public Rect2 Room => RectAt(Place);

    /// <summary>Hides it. When it is shown again, it is at its place at once.</summary>
    public void Hide() => (Control.Visible, _isPlaced) = (false, false);

    /// <summary>Gives it the size of what it shows, which is only known some time after that changes.</summary>
    /// <param name="keepsRoom">It has got larger only for a moment, so it covers other labels instead of pushing them away.</param>
    public void Fit(bool keepsRoom)
    {
        if (Control.Size != Control.GetCombinedMinimumSize()) Control.ResetSize();
        if (!keepsRoom || _roomPx == Vector2.Zero) _roomPx = Control.Size;
    }

    public bool FitsInMiddle(IReadOnlyList<PlacedLabel> others) => IsFree(RectAt(Middle), others);

    /// <summary>
    /// Shows it at a free place. It keeps the one it has while that is free, so labels don't flicker between places,
    /// unless there is room to spare closer by.
    /// </summary>
    public void Show(IReadOnlyList<PlacedLabel> others, float realSeconds)
    {
        var isFree = IsFree(Room, others);
        for (var place = CanBeInMiddle ? Middle : Middle + 1; place < Places.Length; place++)
        {
            if (isFree && Places[place].FurtherPx >= Places[Place].FurtherPx) break;
            if (!IsFree(RectAt(place).Grow(isFree ? SparePx : 0), others)) continue;
            Place = place;
            break;
        }

        var (direction, further) = Places[Place];
        var share = _isPlaced ? CalmPosition.Share(realSeconds, GlideSeconds) : 1;
        (_direction, _furtherPx) = (_direction.Lerp(direction, share), Mathf.Lerp(_furtherPx, further, share));
        Control.Position = RectAt(_direction, _furtherPx, Control.Size).Position;
        (Control.Visible, _isPlaced) = (true, true);
    }

    private static bool IsFree(Rect2 rect, IReadOnlyList<PlacedLabel> others)
    {
        for (var i = 0; i < others.Count; i++)
            if (others[i].Room.Intersects(rect)) return false;
        return true;
    }

    private Rect2 RectAt(int place) => RectAt(Places[place].Direction, Places[place].FurtherPx, _roomPx);

    /// <summary>The corner closest to the anchor stays in place whatever the size.</summary>
    private Rect2 RectAt(Vector2 direction, float furtherPx, Vector2 size) =>
        new(Anchor + direction * (DistancePx + furtherPx) - size * (Vector2.One - direction) / 2, size);
}
