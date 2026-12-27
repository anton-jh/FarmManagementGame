using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Steps are numbered in the order they are added, across all vehicles.</summary>
public readonly record struct StepId(int Value);

/// <summary>Something a vehicle is to do. Its queue of steps is what the player plans.</summary>
public abstract record VehicleStep(StepId Id);

/// <summary>Work on a job until it is done, with everything attached except what is switched off for this step.</summary>
public sealed record WorkField(StepId Id, FieldId Field, JobId Job, ValueList<ImplementId> SwitchedOff) : VehicleStep(Id);

/// <summary>Drive to the farmyard and park there.</summary>
public sealed record DriveToFarmyard(StepId Id) : VehicleStep(Id);

/// <summary>Drive to an implement in the farmyard and attach it. Whatever is in that place is put back in its own spot.</summary>
public sealed record AttachImplement(StepId Id, ImplementId Implement, MountPlace Place) : VehicleStep(Id);

/// <summary>Drive to the farmyard and put an implement back in its spot, with everything attached to it.</summary>
public sealed record DetachImplement(StepId Id, ImplementId Implement) : VehicleStep(Id);
