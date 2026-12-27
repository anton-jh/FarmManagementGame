using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>An implement the farm has, and its own place in the farmyard. A vehicle that has attached it knows so itself.</summary>
public sealed record FarmImplement(Implement Implement, VehiclePose Parking);
