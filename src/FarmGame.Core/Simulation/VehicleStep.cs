using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Serialization;

namespace FarmGame.Core.Simulation;

/// <summary>Steps are numbered in the order they are added, across all vehicles.</summary>
[JsonConverter(typeof(StepIdJsonConverter))]
public readonly record struct StepId(int Value);

internal sealed class StepIdJsonConverter() : NumberJsonConverter<StepId>("a step", number => new StepId(number), id => id.Value);

/// <summary>Something a vehicle is to do. Its queue of steps is what the player plans.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(WorkField), "workField")]
[JsonDerivedType(typeof(DriveToFarmyard), "driveToFarmyard")]
[JsonDerivedType(typeof(AttachImplement), "attachImplement")]
[JsonDerivedType(typeof(DetachImplement), "detachImplement")]
[JsonDerivedType(typeof(DetachInPlace), "detachInPlace")]
[JsonDerivedType(typeof(WaitUntil), "waitUntil")]
[JsonDerivedType(typeof(WaitForJob), "waitForJob")]
[JsonDerivedType(typeof(EmptyAtFarmyard), "emptyAtFarmyard")]
[JsonDerivedType(typeof(LeaveImplement), "leaveImplement")]
[JsonDerivedType(typeof(DriveToSpot), "driveToSpot")]
[JsonDerivedType(typeof(WaitForTrailer), "waitForTrailer")]
[JsonDerivedType(typeof(SupportJob), "supportJob")]
public abstract record VehicleStep(StepId Id);

/// <summary>Work on a job until there is no ground left to claim, with everything attached except what is switched off for this step.</summary>
/// <param name="PlannedWith">The working implements the vehicle would have had, from front to back, before an order that changes them came in front. It doesn't start with others. Null if any will do.</param>
public sealed record WorkField(StepId Id, FieldId Field, JobId Job, ValueList<ImplementId> SwitchedOff, ValueList<ImplementId>? PlannedWith = null) : VehicleStep(Id)
{
    /// <summary>Which of the attached implements work, from front to back.</summary>
    internal IReadOnlyList<Implement> WorkingOf(MountedImplements mounted) =>
        mounted.Items.Select(i => i.Implement).Where(i => i.Work is not null && !SwitchedOff.Contains(i.Id)).ToList();
}

/// <summary>Drive to the farmyard and park there.</summary>
public sealed record DriveToFarmyard(StepId Id) : VehicleStep(Id);

/// <summary>Drive to an implement and attach it. In the farmyard, whatever is in that place is taken off. On a field, the place has to be free.</summary>
public sealed record AttachImplement(StepId Id, ImplementId Implement, MountPlace Place) : VehicleStep(Id);

/// <summary>Drive to the farmyard and leave an implement there, with everything attached to it.</summary>
public sealed record DetachImplement(StepId Id, ImplementId Implement) : VehicleStep(Id);

/// <summary>Detach an implement where the vehicle stands, with everything attached to it. That has to be in the farmyard or on a field.</summary>
public sealed record DetachInPlace(StepId Id, ImplementId Implement) : VehicleStep(Id);

/// <summary>Stand off the fields until a time.</summary>
public sealed record WaitUntil(StepId Id, long UntilMs) : VehicleStep(Id);

/// <summary>Stand off the fields until a job is done or removed.</summary>
public sealed record WaitForJob(StepId Id, FieldId Field, JobId Job) : VehicleStep(Id);

/// <summary>Drive to the farmyard and empty all grain at its bin site. Done at once if there is none.</summary>
public sealed record EmptyAtFarmyard(StepId Id) : VehicleStep(Id);

/// <summary>Drive to a spot on a field, in map pixels, and leave an implement there, with everything attached to it.</summary>
public sealed record LeaveImplement(StepId Id, ImplementId Implement, FieldId Field, double XPx, double YPx) : VehicleStep(Id);

/// <summary>Drive to a spot on a field, in map pixels. The vehicle stays there while it waits after that.</summary>
public sealed record DriveToSpot(StepId Id, FieldId Field, double XPx, double YPx) : VehicleStep(Id);

/// <summary>Stand until all attached trailers are full, or until no combine is to work on the field any more.</summary>
public sealed record WaitForTrailer(StepId Id, FieldId Field) : VehicleStep(Id);

/// <summary>Tend the combines on a job with a trailer: take their grain when they are full, and bring it to the farmyard.</summary>
public sealed record SupportJob(StepId Id, FieldId Field, JobId Job) : VehicleStep(Id);
