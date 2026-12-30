namespace FarmGame.Core.Grain;

/// <summary>Somewhere grain is kept. Never holds more than it can or less than nothing.</summary>
public sealed class GrainContainer
{
    /// <param name="capacityGrams">Null if there is no limit.</param>
    internal GrainContainer(long? capacityGrams) => CapacityGrams = capacityGrams;

    /// <exception cref="InvalidDataException">There is more in it than it holds, or less than nothing.</exception>
    internal GrainContainer(long? capacityGrams, long grams)
        : this(capacityGrams)
    {
        if (grams < 0 || grams > (capacityGrams ?? long.MaxValue)) throw new InvalidDataException($"A tank or trailer holds {grams} g, but has room for {capacityGrams} g.");
        Grams = grams;
    }

    public long? CapacityGrams { get; }

    public long Grams { get; private set; }

    internal long RoomGrams => (CapacityGrams ?? long.MaxValue) - Grams;

    internal void Add(long grams)
    {
        if (grams < 0 || grams > RoomGrams) throw new InvalidOperationException($"{grams} g don't fit into {RoomGrams} g of room.");
        Grams += grams;
    }

    internal void Take(long grams)
    {
        if (grams < 0 || grams > Grams) throw new InvalidOperationException($"{grams} g can't be taken from {Grams} g.");
        Grams -= grams;
    }
}
