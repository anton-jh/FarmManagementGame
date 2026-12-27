using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>A vehicle's place in the config's list, counted from 1.</summary>
public readonly record struct VehicleId(int Value) : IComparable<VehicleId>
{
    public int CompareTo(VehicleId other) => Value.CompareTo(other.Value);
    public override string ToString() => $"vehicle {Value}";
}

/// <summary>
/// A vehicle with its implement and the jobs planned for it. It does its jobs in order and waits where the last one
/// ended. It doesn't drive between fields yet: it is at a job's start when the job starts.
/// </summary>
public sealed class Vehicle
{
    private readonly Queue<Job> _jobs = new();
    private VehiclePose _restingPose;

    internal Vehicle(VehicleId id, string name, Implement implement, VehiclePose startPose)
    {
        Id = id;
        Name = name;
        Implement = implement;
        _restingPose = startPose;
    }

    public VehicleId Id { get; }

    public string Name { get; }

    public Implement Implement { get; }

    /// <summary>The job under way, if any, and the planned ones, in the order they are done.</summary>
    public IReadOnlyCollection<Job> Jobs => _jobs;

    /// <summary>When the vehicle has done everything planned for it.</summary>
    internal long FreeFromMs { get; private set; }

    /// <summary>The job under way at <paramref name="nowMs"/>, the simulation's current time.</summary>
    public Job? JobAt(long nowMs) => _jobs.TryPeek(out var next) && next.StartMs <= nowMs ? next : null;

    /// <summary>Where the vehicle is at <paramref name="nowMs"/>, the simulation's current time.</summary>
    public VehiclePose PoseAt(long nowMs) => JobAt(nowMs) is { } job ? job.Plan.PoseAt(nowMs - job.StartMs) : _restingPose;

    internal void Add(Job job)
    {
        _jobs.Enqueue(job);
        FreeFromMs = job.EndMs;
    }

    /// <summary>Ends the job under way. The vehicle stays where it ended.</summary>
    internal void Finish(Job job)
    {
        if (!_jobs.TryDequeue(out var current) || current != job) throw new InvalidOperationException($"{Name} finished {job}, but was on {current}.");
        _restingPose = job.Plan.PoseAt(job.Plan.DurationMs);
    }
}
