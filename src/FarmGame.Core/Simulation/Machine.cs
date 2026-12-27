using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>A machine's place in the config's list, counted from 1.</summary>
public readonly record struct MachineId(int Value) : IComparable<MachineId>
{
    public int CompareTo(MachineId other) => Value.CompareTo(other.Value);
    public override string ToString() => $"machine {Value}";
}

/// <summary>
/// A machine with its implement and the jobs planned for it. It does its jobs in order and waits where the last one
/// ended. It doesn't drive between fields yet: it is at a job's start when the job starts.
/// </summary>
public sealed class Machine
{
    private readonly Queue<Job> _jobs = new();
    private MachinePose _restingPose;

    internal Machine(MachineId id, string name, Implement implement, MachinePose startPose)
    {
        Id = id;
        Name = name;
        Implement = implement;
        _restingPose = startPose;
    }

    public MachineId Id { get; }

    public string Name { get; }

    public Implement Implement { get; }

    /// <summary>The job under way, if any, and the planned ones, in the order they are done.</summary>
    public IReadOnlyCollection<Job> Jobs => _jobs;

    /// <summary>When the machine has done everything planned for it.</summary>
    internal long FreeFromMs { get; private set; }

    /// <summary>The job under way at <paramref name="nowMs"/>, the simulation's current time.</summary>
    public Job? JobAt(long nowMs) => _jobs.TryPeek(out var next) && next.StartMs <= nowMs ? next : null;

    /// <summary>Where the machine is at <paramref name="nowMs"/>, the simulation's current time.</summary>
    public MachinePose PoseAt(long nowMs) => JobAt(nowMs) is { } job ? job.Plan.PoseAt(nowMs - job.StartMs) : _restingPose;

    internal void Add(Job job)
    {
        _jobs.Enqueue(job);
        FreeFromMs = job.EndMs;
    }

    /// <summary>Ends the job under way. The machine stays where it ended.</summary>
    internal void Finish(Job job)
    {
        if (!_jobs.TryDequeue(out var current) || current != job) throw new InvalidOperationException($"{Name} finished {job}, but was on {current}.");
        _restingPose = job.Plan.PoseAt(job.Plan.DurationMs);
    }
}
