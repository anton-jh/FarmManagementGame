using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>All there is to know about a vehicle. Its ID and name come from the vehicles before it, and its work on a field is with the field.</summary>
/// <param name="Pose">Where it stands or last stood.</param>
/// <param name="TankGrams">Null if it has no tank.</param>
/// <param name="Mounted">From front to back.</param>
/// <param name="Activity">What it does for its first step, or without one if it has none.</param>
/// <param name="Meets">The combine it is on its way to or stands at on a support job.</param>
/// <param name="SupportSinceMs">When it started with its support job. 0 if it has none.</param>
/// <param name="WorkStartedMs">When it started to work on a field for its first step, or null if it hasn't.</param>
/// <param name="UnloadsBy">Its way to the farmyard while it goes there to unload, waits for that or unloads.</param>
internal sealed record VehicleState(
    VehicleTypeId Type, VehiclePose Pose, Place Place, bool IsAtChosenSpot, long? TankGrams, ValueList<MountedState> Mounted, ValueList<VehicleStep> Steps,
    ActivityState Activity, long? NextEventMs, VehicleId? Meets, long SupportSinceMs, long? WorkStartedMs, RouteState? UnloadsBy);

internal sealed record MountedState(ImplementId Implement, MountPlace Place);

/// <summary>What there is to know about an <see cref="Activity"/> besides the step and the work on a field it is for.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(StandingState), "standing")]
[JsonDerivedType(typeof(DrivingState), "driving")]
[JsonDerivedType(typeof(InLineState), "inLine")]
[JsonDerivedType(typeof(WorkingState), "working")]
[JsonDerivedType(typeof(ChangingImplementState), "changingImplement")]
[JsonDerivedType(typeof(EmptyingState), "emptying")]
internal abstract record ActivityState(long StartMs);

internal sealed record StandingState(long StartMs, WaitReason? Reason, bool PlayerKnows, long? GrainWaitsSinceMs) : ActivityState(StartMs);

internal sealed record DrivingState(long StartMs, RouteState Route, ImplementId? ToTrailer) : ActivityState(StartMs);

internal sealed record InLineState(long StartMs, double FromMetres, double ToMetres, long MovesMs, double SpeedKmPerHour) : ActivityState(StartMs);

internal sealed record WorkingState(long StartMs) : ActivityState(StartMs);

internal sealed record ChangingImplementState(long StartMs, long EndMs) : ActivityState(StartMs);

internal sealed record EmptyingState(long StartMs, GrainTransferState Transfer, ImplementId? From, ImplementId? Into) : ActivityState(StartMs);
