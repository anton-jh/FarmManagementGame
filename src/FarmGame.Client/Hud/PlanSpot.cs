using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>A place in a vehicle's plan where something can be dropped. It stays with the step it is in front of when others get done.</summary>
/// <param name="Before">Null for the end of the plan.</param>
/// <param name="WaitUntilMs">The time to wait for first, if it is well after everything planned.</param>
public sealed record PlanSpot(Vehicle Vehicle, VehicleStep? Before, long? WaitUntilMs = null) : OrderSpot(Vehicle)
{
    private const long WaitGridMs = 15 * 60_000;

    public override QueuePlace.InPlan Place => Before is null ? QueuePlace.EndOfPlan : new QueuePlace.InPlan(IndexWithout(null) - Vehicle.DirectCount);

    public override MountedImplements Mounted => Vehicle.MountedBefore(IndexWithout(null));

    /// <summary>The place counted over the vehicle's whole queue, as if a step weren't in it.</summary>
    public int IndexWithout(StepId? moved)
    {
        var index = 0;
        foreach (var step in Vehicle.Steps)
        {
            if (step.Id == moved) continue;
            if (step.Id == Before?.Id) return index;
            index++;
        }
        // The step it was in front of is done, so this is the start of the plan by now.
        return Before is null ? index : Vehicle.DirectCount;
    }

    /// <summary>The place right behind a step, or the end of the plan if there is none or it is done. The plan starts behind all direct orders.</summary>
    public static PlanSpot After(Vehicle vehicle, StepId? step)
    {
        for (var i = 0; i < vehicle.Steps.Count; i++)
            if (vehicle.Steps[i].Id == step) return new PlanSpot(vehicle, vehicle.Steps.ElementAtOrDefault(Math.Max(vehicle.DirectCount, i + 1)));
        return new PlanSpot(vehicle, null);
    }

    /// <summary>The place for something dropped at a time: in front of the first step whose middle is later.</summary>
    /// <param name="moved">A step that is moved, which may leave time before it. Null if something is added.</param>
    /// <param name="snapMs">This close after the last step, there is no wait.</param>
    public static PlanSpot At(Vehicle vehicle, Forecast forecast, double ms, StepId? moved, long nowMs, double snapMs)
    {
        double lastEndMs = nowMs;
        foreach (var entry in forecast.Of(vehicle.Id))
            if (entry.Step is { } step && step.Id != moved) lastEndMs = Math.Max(lastEndMs, entry.EndMs ?? double.PositiveInfinity);
        for (var i = vehicle.DirectCount; i < vehicle.Steps.Count; i++)
        {
            var step = vehicle.Steps[i];
            if (step.Id != moved && TimesOf(step.Id, vehicle, forecast) is var (startMs, endMs) && ms < (startMs + endMs) / 2.0) return new PlanSpot(vehicle, step);
        }
        return new PlanSpot(vehicle, null, moved is not null && ms > lastEndMs + snapMs ? (long)Math.Ceiling(ms / WaitGridMs) * WaitGridMs : null);
    }

    /// <summary>From when to when a step takes, with the driving for it, or null if the forecast never gets to it.</summary>
    public static (long StartMs, long EndMs)? TimesOf(StepId step, Vehicle vehicle, Forecast forecast)
    {
        (long StartMs, long EndMs)? times = null;
        foreach (var entry in forecast.Of(vehicle.Id))
            if (entry.Step?.Id == step) times = (times?.StartMs ?? entry.StartMs, entry.EndMs ?? forecast.EndMs);
        return times;
    }
}

/// <summary>A step picked up from a vehicle's plan.</summary>
public sealed record PlannedStep(Vehicle Vehicle, VehicleStep Step);

/// <summary>A field picked up at a spot, in map pixels.</summary>
public sealed record GrabbedField(FarmField Field, double XPx, double YPx);

/// <summary>What a vehicle can do about a job.</summary>
public enum JobRole { Work, Support, WaitFor }

/// <summary>A job that was planned for one vehicle and can be given to others.</summary>
public sealed record GrabbedJob(FieldJob Job, JobRole Role)
{
    /// <summary>Whether the job is still to be done.</summary>
    public bool IsOpen => Job.Field.Job(Job.Id) is not null;

    /// <summary>Whether a vehicle has it in its queue already.</summary>
    public bool IsQueuedFor(Vehicle vehicle) => vehicle.Steps.Any(step => step switch
    {
        WorkField work => Role == JobRole.Work && work.Job == Job.Id,
        SupportJob support => Role == JobRole.Support && support.Job == Job.Id,
        WaitForJob wait => Role == JobRole.WaitFor && wait.Job == Job.Id,
        _ => false,
    });
}
