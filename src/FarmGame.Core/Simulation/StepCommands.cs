using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Turns commands into steps in a vehicle's queue. What makes no sense there is refused.</summary>
internal sealed class StepCommands(FarmSimulation farm)
{
    /// <summary>Adds the step, or changes nothing and returns why it can't be.</summary>
    public string? Apply(StepCommand command, Vehicle vehicle)
    {
        if (command.At is QueuePlace.InPlan { Position: { } position } && (position < 0 || position > vehicle.PlanCount)) return $"The plan has no place {position}.";
        var before = vehicle.StepsBefore(command.At);
        var mounted = vehicle.MountedBefore(before);
        var willHaveTrailer = mounted.Items.Any(i => i.Implement.Tank is not null);
        switch (command)
        {
            case AddJob add:
                if (farm.Field(add.Field) is not { } field) return $"There is no field {add.Field.Value}.";
                if (!farm.TravelGraph.HasGround(add.Field)) return "No vehicle can drive on this field.";
                var job = farm.NextJob();
                field.AddJob(job, add.Start);
                return Add(new WorkField(farm.NextStep(), add.Field, job, ValueList<ImplementId>.Empty));
            case JoinJob join:
                if (IsDone(join.Field, join.Job)) return JobIsDone;
                return Add(new WorkField(farm.NextStep(), join.Field, join.Job, ValueList<ImplementId>.Empty));
            case AddDriveToFarmyard:
                return Add(new DriveToFarmyard(farm.NextStep()));
            case AddEmptyAtFarmyard:
                if (vehicle.Tank is null && !willHaveTrailer) return $"{vehicle.Name} has no tank or trailer.";
                return Add(new EmptyAtFarmyard(farm.NextStep()));
            case AddAttachImplement attach:
                if (farm.Implement(attach.Implement)?.Implement is not { } implement) return NoImplement(attach.Implement);
                if (!implement.Fits.Contains(attach.Place.Point)) return $"{implement.Name} doesn't fit there.";
                var hasPlace = attach.Place.Carrier is { } carrier
                    ? carrier != implement.Id && farm.Implement(carrier)?.Implement.Offers?.Contains(attach.Place.Point) == true
                    : vehicle.MountPoints.Contains(attach.Place.Point);
                if (!hasPlace) return $"{vehicle.Name} has nowhere to attach {implement.Name}.";
                return Add(new AttachImplement(farm.NextStep(), implement.Id, attach.Place));
            case AddDetachImplement detach:
                if (farm.Implement(detach.Implement) is null) return NoImplement(detach.Implement);
                return Add(new DetachImplement(farm.NextStep(), detach.Implement));
            case AddDetachInPlace detach:
                if (ProblemWithTakingOff(detach.Implement) is { } detachProblem) return detachProblem;
                if (before == 0 && !vehicle.CanDetachWhereItIs) return $"{vehicle.Name} is on a road.";
                return Add(new DetachInPlace(farm.NextStep(), detach.Implement));
            case AddLeaveImplement leave:
                if (ProblemWithTakingOff(leave.Implement) is { } leaveProblem) return leaveProblem;
                if (ProblemWithSpot(leave.Field, leave.XPx, leave.YPx) is { } leaveSpotProblem) return leaveSpotProblem;
                return Add(new LeaveImplement(farm.NextStep(), leave.Implement, leave.Field, leave.XPx, leave.YPx));
            case AddDriveToSpot drive:
                if (ProblemWithSpot(drive.Field, drive.XPx, drive.YPx) is { } driveProblem) return driveProblem;
                return Add(new DriveToSpot(farm.NextStep(), drive.Field, drive.XPx, drive.YPx));
            case AddSupportJob support:
                if (IsDone(support.Field, support.Job)) return JobIsDone;
                if (!farm.IsHarvestQueued(w => w.Job == support.Job)) return "No combine is to work on this job.";
                if (!willHaveTrailer) return NoTrailer();
                return Add(new SupportJob(farm.NextStep(), support.Field, support.Job));
            case AddWaitForTrailer:
                if (!willHaveTrailer) return NoTrailer();
                if (vehicle.WaitingFieldAfter(before) is not { } waitingField) return $"{vehicle.Name} has to drive to a spot on a field first.";
                return Add(new WaitForTrailer(farm.NextStep(), waitingField));
            case AddWaitUntil wait:
                if (wait.UntilMs <= farm.NowMs) return "That time has passed.";
                return Add(new WaitUntil(farm.NextStep(), wait.UntilMs));
            case AddWaitForJob wait:
                if (IsDone(wait.Field, wait.Job)) return JobIsDone;
                return Add(new WaitForJob(farm.NextStep(), wait.Field, wait.Job));
            default:
                throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command));
        }

        string? Add(VehicleStep step)
        {
            vehicle.Add(step, command.At);
            return null;
        }

        string? ProblemWithTakingOff(ImplementId id) =>
            farm.Implement(id)?.Implement is not { } attached ? NoImplement(id) : mounted.Has(id) ? null : $"{vehicle.Name} won't have {attached.Name} then.";

        string NoTrailer() => $"{vehicle.Name} won't have a trailer then.";
    }

    /// <summary>The command that adds the same step to a vehicle's queue.</summary>
    public static StepCommand CommandFor(VehicleStep step, VehicleId vehicle) => step switch
    {
        WorkField work => new JoinJob(vehicle, work.Field, work.Job),
        SupportJob support => new AddSupportJob(vehicle, support.Field, support.Job),
        DriveToFarmyard => new AddDriveToFarmyard(vehicle),
        EmptyAtFarmyard => new AddEmptyAtFarmyard(vehicle),
        AttachImplement attach => new AddAttachImplement(vehicle, attach.Implement, attach.Place),
        DetachImplement detach => new AddDetachImplement(vehicle, detach.Implement),
        DetachInPlace detach => new AddDetachInPlace(vehicle, detach.Implement),
        LeaveImplement leave => new AddLeaveImplement(vehicle, leave.Implement, leave.Field, leave.XPx, leave.YPx),
        DriveToSpot drive => new AddDriveToSpot(vehicle, drive.Field, drive.XPx, drive.YPx),
        WaitForTrailer => new AddWaitForTrailer(vehicle),
        WaitUntil wait => new AddWaitUntil(vehicle, wait.UntilMs),
        WaitForJob wait => new AddWaitForJob(vehicle, wait.Field, wait.Job),
        _ => throw new ArgumentException($"Unknown step {step.GetType().Name}.", nameof(step)),
    };

    private const string JobIsDone = "The job is already done.";

    private static string NoImplement(ImplementId id) => $"There is no implement '{id}'.";

    private bool IsDone(FieldId field, JobId job) => farm.Field(field)?.Job(job) is null;

    private string? ProblemWithSpot(FieldId id, double xPx, double yPx)
    {
        if (farm.Field(id) is not { } field) return $"There is no field {id.Value}.";
        if (!farm.TravelGraph.HasGround(id)) return "No vehicle can drive on this field.";
        return double.IsFinite(xPx) && double.IsFinite(yPx) && field.Has(xPx, yPx) ? null : "The spot isn't on the field.";
    }
}
