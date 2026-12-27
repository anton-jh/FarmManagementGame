using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Something the player tells the simulation to do. The only way anything outside it changes its state.</summary>
public abstract record Command(VehicleId Vehicle);

/// <summary>Adds work on a field to the end of a vehicle's queue.</summary>
public sealed record AddFieldWork(VehicleId Vehicle, FieldId Field, ImplementKind Kind) : Command(Vehicle);

/// <summary>Adds a drive to the farmyard to the end of a vehicle's queue.</summary>
public sealed record AddDriveToFarmyard(VehicleId Vehicle) : Command(Vehicle);

/// <summary>Adds attaching an implement to the end of a vehicle's queue.</summary>
public sealed record AddAttachImplement(VehicleId Vehicle, ImplementId Implement) : Command(Vehicle);

/// <summary>Adds detaching whatever implement is attached to the end of a vehicle's queue.</summary>
public sealed record AddDetachImplement(VehicleId Vehicle) : Command(Vehicle);

/// <summary>Takes a step out of a vehicle's queue. If it is under way, the vehicle breaks it off where it is.</summary>
public sealed record RemoveStep(VehicleId Vehicle, StepId Step) : Command(Vehicle);

/// <summary>Moves a step to another place in its vehicle's queue, counted from 0.</summary>
public sealed record MoveStep(VehicleId Vehicle, StepId Step, int Position) : Command(Vehicle);

/// <summary>A command and when it was applied. The start and these are enough to play the same game again.</summary>
public sealed record LoggedCommand(long AtMs, Command Command);
