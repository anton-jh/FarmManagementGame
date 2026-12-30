using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Something the player tells the simulation to do. The only way anything outside it changes its state.</summary>
public abstract record Command;

/// <summary>A command to one vehicle.</summary>
public abstract record VehicleCommand(VehicleId Vehicle) : Command;

/// <summary>A command that adds something to a vehicle's queue.</summary>
public abstract record QueueCommand(VehicleId Vehicle) : VehicleCommand(Vehicle)
{
    public QueuePlace At { get; init; } = QueuePlace.End;
}

/// <summary>A command that adds one step to a vehicle's queue.</summary>
public abstract record StepCommand(VehicleId Vehicle) : QueueCommand(Vehicle);

/// <summary>Adds several steps to a vehicle's queue, one behind the other. Either all are added or none.</summary>
/// <param name="Steps">For the same vehicle. Where each of them would go by itself doesn't matter.</param>
public sealed record AddSteps(VehicleId Vehicle, ValueList<StepCommand> Steps) : QueueCommand(Vehicle);

/// <summary>Adds a vehicle to the farm, without any implement, parked in the first farmyard.</summary>
public sealed record AddVehicle(VehicleTypeId Type) : Command;

/// <summary>Adds an implement to the farm, kept in the first farmyard.</summary>
public sealed record AddImplement(ImplementTypeId Type) : Command;

/// <summary>A command about a job on a field.</summary>
public abstract record JobCommand(FieldId Field, JobId Job) : Command;

/// <summary>Adds a new job to a field and work on it to a vehicle's queue.</summary>
/// <param name="Start">Matters only if there are jobs before it.</param>
/// <param name="Behind">The job it goes right behind, or null for after all the others there. The jobs that were behind that one come after the new one.</param>
public sealed record AddJob(VehicleId Vehicle, FieldId Field, JobStart Start = JobStart.AfterEarlier, JobId? Behind = null) : StepCommand(Vehicle);

/// <summary>Adds work on a job there is already to a vehicle's queue.</summary>
public sealed record JoinJob(VehicleId Vehicle, FieldId Field, JobId Job) : StepCommand(Vehicle);

/// <summary>Switches an implement off or on for one step of field work.</summary>
public sealed record SwitchImplement(VehicleId Vehicle, StepId Step, ImplementId Implement, bool IsOn) : VehicleCommand(Vehicle);

/// <summary>Moves a job that hasn't started to another place in its field's order, counted from 0.</summary>
public sealed record MoveJob(FieldId Field, JobId Job, int Position) : JobCommand(Field, Job);

/// <summary>Removes a job, and the steps for it from every queue. Vehicles working on it break it off where they are, and waits for it are over.</summary>
public sealed record RemoveJob(FieldId Field, JobId Job) : JobCommand(Field, Job);

/// <summary>What happens to the jobs a field has already when others are copied to it.</summary>
public enum CopyStart
{
    /// <summary>The first copied job starts when they are done.</summary>
    AfterEarlier,

    /// <summary>The first copied job follows the last of them (07, Following).</summary>
    Following,

    /// <summary>They are removed.</summary>
    Replace,
}

/// <summary>Adds the jobs of one field to another as new ones, and what the vehicles have to do for them to the ends of their queues (07, Copying jobs).</summary>
/// <param name="Start">Matters only if the other field has jobs.</param>
public sealed record CopyJobs(FieldId From, FieldId To, CopyStart Start = CopyStart.AfterEarlier) : Command;

/// <summary>Adds a drive to the farmyard to a vehicle's queue.</summary>
public sealed record AddDriveToFarmyard(VehicleId Vehicle) : StepCommand(Vehicle);

/// <summary>Adds emptying its grain at the farmyard to a vehicle's queue.</summary>
public sealed record AddEmptyAtFarmyard(VehicleId Vehicle) : StepCommand(Vehicle);

/// <summary>Adds attaching an implement to a vehicle's queue.</summary>
public sealed record AddAttachImplement(VehicleId Vehicle, ImplementId Implement, MountPlace Place) : StepCommand(Vehicle);

/// <summary>Adds attaching an implement to a vehicle's queue. If another vehicle has it, that one detaches it where it is, before anything else it has to do.</summary>
public sealed record TakeImplement(VehicleId Vehicle, ImplementId Implement, MountPlace Place) : StepCommand(Vehicle);

/// <summary>Adds detaching an implement to a vehicle's queue.</summary>
public sealed record AddDetachImplement(VehicleId Vehicle, ImplementId Implement) : StepCommand(Vehicle);

/// <summary>Adds detaching an implement where the vehicle stands by then to a vehicle's queue.</summary>
public sealed record AddDetachInPlace(VehicleId Vehicle, ImplementId Implement) : StepCommand(Vehicle);

/// <summary>Adds leaving an attached implement at a spot on a field to a vehicle's queue.</summary>
/// <param name="XPx">In map pixels, like <paramref name="YPx"/>.</param>
public sealed record AddLeaveImplement(VehicleId Vehicle, ImplementId Implement, FieldId Field, double XPx, double YPx) : StepCommand(Vehicle);

/// <summary>Adds a drive to a spot on a field to a vehicle's queue.</summary>
/// <param name="XPx">In map pixels, like <paramref name="YPx"/>.</param>
public sealed record AddDriveToSpot(VehicleId Vehicle, FieldId Field, double XPx, double YPx) : StepCommand(Vehicle);

/// <summary>Adds supporting the combines on a job to a vehicle's queue.</summary>
public sealed record AddSupportJob(VehicleId Vehicle, FieldId Field, JobId Job) : StepCommand(Vehicle);

/// <summary>Adds a wait until its trailer is full to a vehicle's queue. It has to stand on a field by then.</summary>
public sealed record AddWaitForTrailer(VehicleId Vehicle) : StepCommand(Vehicle);

/// <summary>Adds a wait until a time to a vehicle's queue.</summary>
public sealed record AddWaitUntil(VehicleId Vehicle, long UntilMs) : StepCommand(Vehicle);

/// <summary>Adds a wait until a job is done to a vehicle's queue.</summary>
public sealed record AddWaitForJob(VehicleId Vehicle, FieldId Field, JobId Job) : StepCommand(Vehicle);

/// <summary>Takes a step out of a vehicle's queue. If it is under way, the vehicle breaks it off where it is.</summary>
public sealed record RemoveStep(VehicleId Vehicle, StepId Step) : VehicleCommand(Vehicle);

/// <summary>Takes everything out of a vehicle's queue.</summary>
public sealed record ClearQueue(VehicleId Vehicle) : VehicleCommand(Vehicle);

/// <summary>Has a vehicle do its field work with what is attached by then, though it was planned with something else.</summary>
public sealed record ContinueWork(VehicleId Vehicle) : VehicleCommand(Vehicle);

/// <summary>Moves a step from a vehicle's queue to another vehicle's. Work stays on the same job, with nothing switched off.</summary>
public sealed record GiveStep(VehicleId Vehicle, StepId Step, VehicleId To, QueuePlace.InQueue At) : VehicleCommand(Vehicle);

/// <summary>Moves a step to another place in its vehicle's queue, counted from 0.</summary>
public sealed record MoveStep(VehicleId Vehicle, StepId Step, int Position) : VehicleCommand(Vehicle);

/// <summary>A command and when it was applied. The start and these are enough to play the same game again.</summary>
public sealed record LoggedCommand(long AtMs, Command Command);
