using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Steps are numbered in the order they are added, across all vehicles.</summary>
public readonly record struct StepId(int Value);

/// <summary>Something a vehicle is to do. Its queue of steps is what the player plans.</summary>
public abstract record VehicleStep(StepId Id);

/// <summary>Work all the ground on a field that the vehicle's implement can work. It must be of the kind asked for.</summary>
public sealed record WorkField(StepId Id, FieldId Field, ImplementKind Kind) : VehicleStep(Id);

/// <summary>Drive to the farmyard and park there.</summary>
public sealed record DriveToFarmyard(StepId Id) : VehicleStep(Id);

/// <summary>Drive to an implement in the farmyard and attach it. One that is attached already is put back in its place.</summary>
public sealed record AttachImplement(StepId Id, ImplementId Implement) : VehicleStep(Id);

/// <summary>Drive to the farmyard and put the attached implement back in its place.</summary>
public sealed record DetachImplement(StepId Id) : VehicleStep(Id);
