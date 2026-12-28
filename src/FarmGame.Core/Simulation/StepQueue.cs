using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>
/// What a vehicle is to do, in order (07, Queue and jobs). When an order that changes the implements comes in front,
/// the field work behind it notes what it was planned with.
/// </summary>
internal sealed class StepQueue(FarmSimulation farm)
{
    private readonly List<VehicleStep> _steps = [];

    public StepQueue(StepQueue other, FarmSimulation farm)
        : this(farm)
    {
        _steps.AddRange(other._steps);
    }

    public IReadOnlyList<VehicleStep> Steps => _steps;

    /// <summary>How many steps come before a new one in this place.</summary>
    public int IndexOf(QueuePlace place) => place switch
    {
        QueuePlace.Replace => 0,
        // Behind nothing that is there, this is the front.
        QueuePlace.First first => _steps.FindIndex(s => s.Id == first.Behind) + 1,
        QueuePlace.InQueue inQueue => inQueue.Position ?? _steps.Count,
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
    public void Add(IReadOnlyList<VehicleStep> steps, QueuePlace place, MountedImplements mounted)
    {
        var index = IndexOf(place);
        if (place is QueuePlace.Replace) _steps.Clear();
        else if (steps.Any(ChangesImplements))
        {
            if (place is QueuePlace.First) NotePlannedImplements(index, mounted);
            else ForgetPlannedImplements(index);
        }
        _steps.InsertRange(index, steps);
    }

    public void Remove(Predicate<VehicleStep> which)
    {
        for (var i = _steps.Count - 1; i >= 0; i--)
        {
            var step = _steps[i];
            if (!which(step)) continue;
            _steps.RemoveAt(i);
            if (ChangesImplements(step)) ForgetPlannedImplements(i);
        }
    }

    public void RemoveFirst() => _steps.RemoveAt(0);

    public void Replace(VehicleStep step, VehicleStep by) => _steps[_steps.IndexOf(step)] = by;

    /// <param name="position">Counted from 0.</param>
    public void Move(VehicleStep step, int position)
    {
        var from = _steps.IndexOf(step);
        _steps.RemoveAt(from);
        _steps.Insert(position, step);
        if (from != position && ChangesImplements(step)) ForgetPlannedImplements(Math.Min(from, position));
    }

    /// <summary>Has work from this place in the queue on go ahead with whatever is attached by then.</summary>
    public void ForgetPlannedImplements(int from)
    {
        for (var i = from; i < _steps.Count; i++)
            if (_steps[i] is WorkField { PlannedWith: not null } work) _steps[i] = work with { PlannedWith = null };
    }

    private void NotePlannedImplements(int from, MountedImplements mounted)
    {
        for (var i = 0; i < _steps.Count; i++)
        {
            if (i >= from && _steps[i] is WorkField { PlannedWith: null } work)
                _steps[i] = work with { PlannedWith = mounted.Items.Where(m => m.Implement.Work is not null).Select(m => m.Implement.Id).ToValueList() };
            mounted = MountedAfter(mounted, _steps[i]);
        }
    }

    private static bool ChangesImplements(VehicleStep step) => step is AttachImplement or DetachImplement or DetachInPlace or LeaveImplement;
}
