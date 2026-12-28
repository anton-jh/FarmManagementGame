using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>
/// What a vehicle is to do, in order: the player's direct orders first, then the plan (07, Queue and jobs). Before a
/// direct order comes in front of planned field work, the work notes what it was planned with.
/// </summary>
internal sealed class StepQueue(FarmSimulation farm)
{
    private readonly List<VehicleStep> _steps = [];

    public StepQueue(StepQueue other, FarmSimulation farm)
        : this(farm)
    {
        _steps.AddRange(other._steps);
        DirectCount = other.DirectCount;
    }

    public IReadOnlyList<VehicleStep> Steps => _steps;

    /// <summary>How many of the steps are direct orders. They come first.</summary>
    public int DirectCount { get; private set; }

    public int PlanCount => _steps.Count - DirectCount;

    /// <summary>How many steps come before a new one in this place.</summary>
    public int IndexOf(QueuePlace place) => place switch
    {
        QueuePlace.Direct direct => direct.AfterOthers ? DirectCount : 0,
        QueuePlace.InPlan inPlan => DirectCount + (inPlan.Position ?? PlanCount),
        _ => throw new ArgumentException($"Unknown place {place}.", nameof(place)),
    };

    /// <summary>What will be attached after the first <paramref name="count"/> steps.</summary>
    public MountedImplements MountedAfter(int count, MountedImplements now) => _steps.Take(count).Aggregate(now, MountedAfter);

    /// <summary>What will be attached after a step. If it can't be done, nothing changes.</summary>
    public MountedImplements MountedAfter(MountedImplements mounted, VehicleStep step) => step switch
    {
        DetachImplement detach => mounted.Without(detach.Implement),
        DetachInPlace detach => mounted.Without(detach.Implement),
        LeaveImplement leave => mounted.Without(leave.Implement),
        AttachImplement attach when farm.Implement(attach.Implement)!.Implement is var implement && mounted.PlacesFor(implement).Contains(attach.Place) => mounted.With(implement, attach.Place),
        _ => mounted,
    };

    /// <param name="mounted">What is attached now.</param>
    public void Add(VehicleStep step, QueuePlace place, MountedImplements mounted)
    {
        if (place is QueuePlace.Direct direct)
        {
            NotePlannedImplements(mounted);
            if (!direct.AfterOthers)
            {
                _steps.RemoveRange(0, DirectCount);
                DirectCount = 0;
            }
            _steps.Insert(DirectCount++, step);
            return;
        }
        var index = IndexOf(place);
        _steps.Insert(index, step);
        if (ChangesImplements(step)) ForgetPlannedImplements(index);
    }

    public void Remove(Predicate<VehicleStep> which)
    {
        for (var i = _steps.Count - 1; i >= 0; i--)
        {
            var step = _steps[i];
            if (!which(step)) continue;
            _steps.RemoveAt(i);
            if (i < DirectCount) DirectCount--;
            else if (ChangesImplements(step)) ForgetPlannedImplements(i);
        }
    }

    public void RemoveFirst()
    {
        _steps.RemoveAt(0);
        if (DirectCount > 0) DirectCount--;
    }

    public void RemovePlan() => _steps.RemoveRange(DirectCount, PlanCount);

    public void Replace(VehicleStep step, VehicleStep by) => _steps[_steps.IndexOf(step)] = by;

    /// <summary>Moves a step. It becomes a direct order in front of one, and part of the plan behind a planned step.</summary>
    /// <param name="position">Counted from 0 over the whole queue.</param>
    public void Move(VehicleStep step, int position)
    {
        var from = _steps.IndexOf(step);
        var wasDirect = from < DirectCount;
        _steps.RemoveAt(from);
        if (wasDirect) DirectCount--;
        var isDirect = position < DirectCount || (position == DirectCount && wasDirect);
        _steps.Insert(position, step);
        if (isDirect) DirectCount++;
        if (from != position && !(wasDirect && isDirect) && ChangesImplements(step)) ForgetPlannedImplements(Math.Min(from, position));
    }

    /// <summary>Has planned work from this place in the queue on go ahead with whatever is attached by then.</summary>
    public void ForgetPlannedImplements(int from)
    {
        for (var i = Math.Max(from, DirectCount); i < _steps.Count; i++)
            if (_steps[i] is WorkField { PlannedWith: not null } work) _steps[i] = work with { PlannedWith = null };
    }

    private void NotePlannedImplements(MountedImplements mounted)
    {
        for (var i = 0; i < _steps.Count; i++)
        {
            if (i >= DirectCount && _steps[i] is WorkField { PlannedWith: null } work)
                _steps[i] = work with { PlannedWith = mounted.Items.Where(m => m.Implement.Work is not null).Select(m => m.Implement.Id).ToValueList() };
            mounted = MountedAfter(mounted, _steps[i]);
        }
    }

    private static bool ChangesImplements(VehicleStep step) => step is AttachImplement or DetachImplement or DetachInPlace or LeaveImplement;
}
