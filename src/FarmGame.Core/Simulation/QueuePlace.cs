namespace FarmGame.Core.Simulation;

/// <summary>Where a new step goes in a vehicle's queue, which is its direct orders and then its plan (07, Queue and jobs).</summary>
public abstract record QueuePlace
{
    /// <summary>At once, instead of all direct orders there are. The plan stays.</summary>
    public static Direct Now { get; } = new Direct(AfterOthers: false);

    /// <summary>After the other direct orders, before the plan.</summary>
    public static Direct AfterDirect { get; } = new Direct(AfterOthers: true);

    public static InPlan EndOfPlan { get; } = new InPlan(null);

    /// <summary>The place that follows, once this many steps have been added from here on.</summary>
    public abstract QueuePlace After(int added);

    public sealed record Direct(bool AfterOthers) : QueuePlace
    {
        public override QueuePlace After(int added) => added == 0 ? this : AfterDirect;
    }

    /// <param name="Position">Counted from 0 at the start of the plan, or null for its end.</param>
    public sealed record InPlan(int? Position) : QueuePlace
    {
        public override QueuePlace After(int added) => new InPlan(Position + added);
    }
}
