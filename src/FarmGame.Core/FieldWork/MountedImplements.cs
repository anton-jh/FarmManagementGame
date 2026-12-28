using FarmGame.Core.Collections;

namespace FarmGame.Core.FieldWork;

/// <summary>A mounting point of the vehicle, or of an implement attached to it.</summary>
/// <param name="Carrier">The implement that has the point, or null if the vehicle does.</param>
public readonly record struct MountPlace(MountPoint Point, ImplementId? Carrier = null);

public sealed record MountedImplement(Implement Implement, MountPlace Place);

/// <summary>
/// What is attached to a vehicle, and where. Every place holds at most one implement. Never changes: attaching and
/// detaching give a new one, so the state after steps still to come can be worked out too. Two are equal if they have
/// the same mounting points with the same implements on them.
/// </summary>
public sealed class MountedImplements : IEquatable<MountedImplements>
{
    private readonly ValueList<MountPoint> _points;

    /// <param name="points">The vehicle's own mounting points, from front to back.</param>
    public MountedImplements(ValueList<MountPoint> points)
        : this(points, [])
    {
    }

    private MountedImplements(ValueList<MountPoint> points, IReadOnlyCollection<MountedImplement> items)
    {
        _points = points;
        var ordered = new List<MountedImplement>();
        foreach (var point in points) AddFrom(new MountPlace(point));
        Items = ordered;

        // An implement on another one is right behind it. What no longer has a place falls away.
        void AddFrom(MountPlace place)
        {
            if (items.FirstOrDefault(i => i.Place == place) is not { } item) return;
            ordered.Add(item);
            foreach (var point in item.Implement.Offers ?? []) AddFrom(new MountPlace(point, item.Implement.Id));
        }
    }

    /// <summary>From the front of the vehicle to the back, which is the order in which the ground meets them.</summary>
    public IReadOnlyList<MountedImplement> Items { get; }

    /// <summary>Every place there is now, taken or not, from front to back.</summary>
    public IEnumerable<MountPlace> Places => _points.Select(p => new MountPlace(p))
        .Concat(Items.SelectMany(i => (i.Implement.Offers ?? []).Select(p => new MountPlace(p, i.Implement.Id))));

    public bool Equals(MountedImplements? other) => other is not null && _points.Equals(other._points) && Items.SequenceEqual(other.Items);

    public override bool Equals(object? obj) => Equals(obj as MountedImplements);

    public override int GetHashCode() => Items.Aggregate(_points.GetHashCode(), HashCode.Combine);

    public bool Has(ImplementId implement) => Items.Any(i => i.Implement.Id == implement);

    public MountedImplement? At(MountPlace place) => Items.FirstOrDefault(i => i.Place == place);

    /// <summary>Where the implement could go. An implement in the way would be taken off.</summary>
    public IEnumerable<MountPlace> PlacesFor(Implement implement) => Without(implement.Id).Places.Where(p => implement.Fits.Contains(p.Point));

    /// <summary>Attaches an implement at one of <see cref="PlacesFor"/>, after taking it off where it was, and whatever was there.</summary>
    public MountedImplements With(Implement implement, MountPlace place)
    {
        if (!PlacesFor(implement).Contains(place)) throw new InvalidOperationException($"'{implement.Id}' can't be attached at {place}.");
        return new MountedImplements(_points, [.. Without(implement.Id).Items.Where(i => i.Place != place), new MountedImplement(implement, place)]);
    }

    /// <summary>Takes an implement off, with everything attached to it.</summary>
    public MountedImplements Without(ImplementId implement) =>
        Has(implement) ? new MountedImplements(_points, [.. Items.Where(i => i.Implement.Id != implement)]) : this;
}
