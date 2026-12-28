using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>What the farm has at the start, all of it in the first farmyard.</summary>
/// <param name="Implements">Those that aren't attached to anything.</param>
public sealed record FarmStart(ValueList<StartVehicle> Vehicles, ValueList<ImplementTypeId> Implements);

/// <param name="Attached">Implements it starts with, each at one of its own mounting points.</param>
public sealed record StartVehicle(VehicleTypeId Type, ValueList<StartAttached>? Attached = null);

public sealed record StartAttached(ImplementTypeId Implement, MountPoint Point);
