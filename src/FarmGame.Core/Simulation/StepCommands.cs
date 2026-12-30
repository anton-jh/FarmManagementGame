using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Turns commands into steps in a vehicle's queue. What makes no sense there is refused.</summary>
internal sealed class StepCommands(FarmSimulation farm)
{
    /// <summary>Adds the steps, or changes nothing and returns why they can't be.</summary>
    public string? Apply(QueueCommand command, Vehicle vehicle)
    {
        var commands = CommandsIn(command);
        if (Check(command, vehicle, out var steps) is { } problem) return problem;
        // First, so that the step added last is the vehicle's own.
        foreach (var take in commands.OfType<TakeImplement>()) FreeFor(vehicle, take.Implement);
        vehicle.Add(steps.Zip(commands, Number).ToList(), command.At);
        return null;
    }

    /// <summary>Why the steps can't be added now, or null if they can.</summary>
    public string? ProblemWith(QueueCommand command, Vehicle vehicle) => Check(command, vehicle, out _);

    private static IReadOnlyList<StepCommand> CommandsIn(QueueCommand command) => command switch
    {
        AddSteps several => several.Steps,
        StepCommand one => [one],
        _ => throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command)),
    };

    /// <summary>Looks at the steps one after the other, each with what the vehicle will be like then.</summary>
    /// <param name="steps">Without their own numbers yet, and those of new jobs. Not complete if there is a problem.</param>
    private string? Check(QueueCommand command, Vehicle vehicle, out List<VehicleStep> steps)
    {
        steps = [];
        if (command.At is QueuePlace.InQueue { Position: { } position } && (position < 0 || position > vehicle.Steps.Count)) return $"The queue has no place {position}.";
        var commands = CommandsIn(command);
        if (commands.Count == 0) return "There is nothing to add.";
        if (commands.Any(c => c.Vehicle != vehicle.Id)) return "The steps are for different vehicles.";
        var before = vehicle.Steps.Take(vehicle.StepsBefore(command.At)).ToList();
        var mounted = vehicle.MountedBefore(command.At);
        foreach (var next in commands)
        {
            if (Check(next, vehicle, before, mounted, out var step) is { } problem) return problem;
            steps.Add(step!);
            before.Add(step!);
            mounted = vehicle.MountedAfter(mounted, step!);
        }
        return null;
    }

    /// <param name="before">What the vehicle does first.</param>
    /// <param name="mounted">What it has by then.</param>
    private string? Check(StepCommand command, Vehicle vehicle, IReadOnlyList<VehicleStep> before, MountedImplements mounted, out VehicleStep? step)
    {
        step = null;
        var willHaveTrailer = mounted.Items.Any(i => i.Implement.Tank is not null);
        switch (command)
        {
            case AddJob add:
                if (farm.Field(add.Field) is not { } field) return $"There is no field {add.Field.Value}.";
                if (!farm.TravelGraph.HasGround(add.Field)) return "No vehicle can drive on this field.";
                step = new WorkField(default, add.Field, default, ValueList<ImplementId>.Empty);
                if (add.Behind is not { } behind) return null;
                return field.Job(behind) is { } earlier ? field.ProblemWithAddingBehind(earlier) : JobIsDone;
            case JoinJob join:
                if (IsDone(join.Field, join.Job)) return JobIsDone;
                step = new WorkField(default, join.Field, join.Job, ValueList<ImplementId>.Empty);
                return null;
            case AddDriveToFarmyard:
                step = new DriveToFarmyard(default);
                return null;
            case AddEmptyAtFarmyard:
                if (vehicle.Tank is null && !willHaveTrailer) return $"{vehicle.Name} has no tank or trailer.";
                step = new EmptyAtFarmyard(default);
                return null;
            case AddAttachImplement attach:
                step = new AttachImplement(default, attach.Implement, attach.Place);
                return ProblemWithAttaching(attach.Implement, attach.Place);
            case TakeImplement take:
                step = new AttachImplement(default, take.Implement, take.Place);
                if (ProblemWithAttaching(take.Implement, take.Place) is { } attachProblem) return attachProblem;
                return farm.HolderOf(take.Implement) is { } holder && holder != vehicle && !holder.CanDetachWhereItIs ? $"{holder.Name} is on a road." : null;
            case AddDetachImplement detach:
                if (farm.Implement(detach.Implement) is null) return NoImplement(detach.Implement);
                step = new DetachImplement(default, detach.Implement);
                return null;
            case AddDetachInPlace detach:
                if (ProblemWithTakingOff(detach.Implement) is { } detachProblem) return detachProblem;
                if (before.Count == 0 && !vehicle.CanDetachWhereItIs) return $"{vehicle.Name} is on a road.";
                step = new DetachInPlace(default, detach.Implement);
                return null;
            case AddLeaveImplement leave:
                if (ProblemWithTakingOff(leave.Implement) is { } leaveProblem) return leaveProblem;
                step = new LeaveImplement(default, leave.Implement, leave.Field, leave.XPx, leave.YPx);
                return ProblemWithSpot(leave.Field, leave.XPx, leave.YPx);
            case AddDriveToSpot drive:
                step = new DriveToSpot(default, drive.Field, drive.XPx, drive.YPx);
                return ProblemWithSpot(drive.Field, drive.XPx, drive.YPx);
            case AddSupportJob support:
                if (IsDone(support.Field, support.Job)) return JobIsDone;
                if (!farm.IsHarvestQueued(w => w.Job == support.Job)) return "No combine is to work on this job.";
                if (!willHaveTrailer) return NoTrailer();
                step = new SupportJob(default, support.Field, support.Job);
                return null;
            case AddWaitForTrailer:
                if (!willHaveTrailer) return NoTrailer();
                if (vehicle.WaitingFieldAfter(before) is not { } waitingField) return $"{vehicle.Name} has to drive to a spot on a field first.";
                step = new WaitForTrailer(default, waitingField);
                return null;
            case AddWaitUntil wait:
                if (wait.UntilMs <= farm.NowMs) return "That time has passed.";
                step = new WaitUntil(default, wait.UntilMs);
                return null;
            case AddWaitForJob wait:
                if (IsDone(wait.Field, wait.Job)) return JobIsDone;
                step = new WaitForJob(default, wait.Field, wait.Job);
                return null;
            default:
                throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command));
        }

        string? ProblemWithAttaching(ImplementId id, MountPlace place)
        {
            if (farm.Implement(id)?.Implement is not { } implement) return NoImplement(id);
            if (!implement.Fits.Contains(place.Point)) return $"{implement.Name} doesn't fit there.";
            var hasPlace = place.Carrier is { } carrier
                ? carrier != id && farm.Implement(carrier)?.Implement.Offers?.Contains(place.Point) == true
                : vehicle.MountPoints.Contains(place.Point);
            return hasPlace ? null : $"{vehicle.Name} has nowhere to attach {implement.Name}.";
        }

        string? ProblemWithTakingOff(ImplementId id) =>
            farm.Implement(id)?.Implement is not { } attached ? NoImplement(id) : mounted.Has(id) ? null : $"{vehicle.Name} won't have {attached.Name} then.";

        string NoTrailer() => $"{vehicle.Name} won't have a trailer then.";
    }

    /// <summary>Gives a checked step its number, and adds the job if it is for a new one.</summary>
    private VehicleStep Number(VehicleStep step, StepCommand command)
    {
        if (command is AddJob add)
        {
            var job = farm.NextJob();
            var field = farm.Field(add.Field)!;
            field.AddJob(job, add.Start, add.Behind is { } behind ? field.Job(behind) : null);
            step = (WorkField)step with { Job = job };
        }
        return step with { Id = farm.NextStep() };
    }

    /// <summary>Has another vehicle detach an implement, unless it is just doing that.</summary>
    private void FreeFor(Vehicle vehicle, ImplementId implement)
    {
        if (farm.HolderOf(implement) is not { } holder || holder == vehicle) return;
        if (holder.Steps is [DetachInPlace detach, ..] && detach.Implement == implement) return;
        holder.Add([new DetachInPlace(farm.NextStep(), implement)], QueuePlace.Front);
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
