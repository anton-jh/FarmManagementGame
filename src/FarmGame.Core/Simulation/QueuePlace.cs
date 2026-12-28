namespace FarmGame.Core.Simulation;

/// <summary>Where a new step goes in a vehicle's queue, which is its direct orders and then its plan (07, Queue and jobs).</summary>
public abstract record QueuePlace
{
    /// <summary>At once, instead of all direct orders there are. The plan stays.</summary>
    public static QueuePlace Now { get; } = new Direct(AfterOthers: false);

    /// <summary>After the other direct orders, before the plan.</summary>
    public static QueuePlace AfterDirect { get; } = new Direct(AfterOthers: true);

    public static QueuePlace EndOfPlan { get; } = new InPlan(null);

    public sealed record Direct(bool AfterOthers) : QueuePlace;

    /// <param name="Position">Counted from 0 at the start of the plan, or null for its end.</param>
    public sealed record InPlan(int? Position) : QueuePlace;
}
