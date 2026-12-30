using FarmGame.Core.Collections;
using FarmGame.Core.Grain;
using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>A vehicle in line, and how much road there is between its place and the bin site.</summary>
internal sealed record LinePlaceState(VehicleId Vehicle, double PlaceMetres);

/// <summary>All there is to know about the bin site.</summary>
internal sealed record BinSiteState(long StoredGrams, ValueList<LinePlaceState> Line);

/// <summary>
/// The farmyard's bin site: the grain stored there, and the line of vehicles that unload or wait for their turn
/// (07, Unloading in turn). Turns go by the order in which they joined.
/// </summary>
public sealed class BinSite
{
    /// <summary>A vehicle in line.</summary>
    /// <param name="PlaceMetres">How much road there is between its place and the bin site. 0 when it is its turn.</param>
    private readonly record struct Member(VehicleId Vehicle, Approach Approach, double PlaceMetres);

    private readonly FarmSimulation _farm;
    private readonly BinSiteConfig _config;
    private readonly List<Member> _line = [];

    internal BinSite(FarmSimulation farm, BinSiteConfig config, long storedGrams = 0) => (_farm, _config, Grain) = (farm, config, new GrainContainer(capacityGrams: null, storedGrams));

    /// <summary>More than a farm ever has. A billion tonnes.</summary>
    internal const long MostGrams = 1_000_000_000_000_000;

    internal BinSiteState ToState() => new(Grain.Grams, _line.Select(m => new LinePlaceState(m.Vehicle, m.PlaceMetres)).ToValueList());

    /// <summary>Puts the vehicles back in line. They have to be there already.</summary>
    /// <exception cref="InvalidDataException">One of them can't be in line.</exception>
    internal void RestoreLine(ValueList<LinePlaceState> line)
    {
        foreach (var (id, placeMetres) in line)
        {
            if (IsInLine(id) || _farm.Vehicles.FirstOrDefault(v => v.Id == id)?.Unloading.Approach is not { } approach || !(placeMetres >= 0) || !double.IsFinite(placeMetres))
                throw new InvalidDataException($"The place of {id} in line isn't possible.");
            _line.Add(new Member(id, approach, placeMetres));
        }
    }

    /// <summary>The grain stored here.</summary>
    public GrainContainer Grain { get; }

    /// <summary>The vehicles that unload or have a place in line, in order. The last ones may still be driving there.</summary>
    public IEnumerable<VehicleId> Line => _line.Select(m => m.Vehicle);

    internal bool IsInLine(VehicleId vehicle) => _line.Exists(m => m.Vehicle == vehicle);

    /// <summary>How much road is between a vehicle's place and the bin site. It may be further back than its road goes.</summary>
    internal double PlaceOf(VehicleId vehicle) => _line.Find(m => m.Vehicle == vehicle).PlaceMetres;

    /// <summary>
    /// How much road a vehicle has left when it joins the line. There is a place for everybody who is still on the way
    /// between there and the end of the line, so that nobody has come too far already when others join first.
    /// </summary>
    internal double JoinsAtMetres(Approach approach) =>
        PlaceBehind(_line.Count, approach) + (_farm.Vehicles.Count(v => v.Unloading.IsUnderWay) - _line.Count) * _config.MetresPerVehicle;

    /// <summary>Somebody is on the way now, so others may have to join earlier.</summary>
    internal void Expect() => TellVehicles();

    internal void Join(VehicleId vehicle, Approach approach)
    {
        if (IsInLine(vehicle)) throw new InvalidOperationException($"{vehicle} is in line already.");
        _line.Add(new Member(vehicle, approach, PlaceBehind(_line.Count, approach)));
        TellVehicles();
    }

    /// <summary>A vehicle isn't in line or on the way any more. Those behind it move up.</summary>
    internal void Leave(VehicleId vehicle)
    {
        var index = _line.FindIndex(m => m.Vehicle == vehicle);
        if (index >= 0)
        {
            _line.RemoveAt(index);
            for (var i = index; i < _line.Count; i++) _line[i] = _line[i] with { PlaceMetres = PlaceBehind(i, _line[i].Approach) };
        }
        TellVehicles();
    }

    internal IEnumerable<long> StateToHash() => _line.Select(m => (long)m.Vehicle.Value).Prepend(_line.Count).Prepend(Grain.Grams);

    /// <summary>
    /// The place of a vehicle with so many ahead of it. It stands behind each of them that is on the road they share.
    /// One that is still further back has to come past, so it leaves room for that one where their roads meet.
    /// </summary>
    private double PlaceBehind(int ahead, Approach approach)
    {
        if (ahead < _config.VehiclesAtOnce) return 0;
        var place = 0.0;
        for (var i = 0; i < ahead; i++)
            place = Math.Max(place, Math.Min(_line[i].PlaceMetres, approach.SharedMetres(_line[i].Approach)) + _config.MetresPerVehicle);
        return place;
    }

    private void TellVehicles()
    {
        foreach (var vehicle in _farm.Vehicles) vehicle.Unloading.LineChanged(_farm.NowMs);
    }
}
