namespace FarmGame.Core.Simulation;

/// <summary>Where new steps go in a vehicle's queue (07, Queue and jobs).</summary>
public abstract record QueuePlace
{
    /// <summary>At once, instead of everything in the queue.</summary>
    public static Replace Instead { get; } = new Replace();

    /// <summary>At once. The vehicle goes on with the rest afterwards.</summary>
    public static First Front { get; } = new First();

    public static InQueue End { get; } = new InQueue(null);

    public sealed record Replace : QueuePlace;

    /// <summary>In front of what the vehicle had to do. Work behind it waits if the vehicle has other implements by then.</summary>
    /// <param name="Behind">Right behind this step, which came in front earlier. If it isn't in the queue any more, or null, the place is the very front.</param>
    public sealed record First(StepId? Behind = null) : QueuePlace;

    /// <summary>Where the player wants it among the others. What comes later is meant to be done with the implements the vehicle has by then.</summary>
    /// <param name="Position">Counted from 0, or null for the end.</param>
    public sealed record InQueue(int? Position) : QueuePlace;
}
