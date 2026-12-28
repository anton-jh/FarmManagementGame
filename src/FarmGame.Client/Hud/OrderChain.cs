using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>The orders given while Ctrl is held. For each vehicle, the next one goes right behind the last.</summary>
public sealed class OrderChain
{
    private readonly Dictionary<VehicleId, StepId> _last = [];

    public QueuePlace PlaceOfNext(Vehicle vehicle) => _last.TryGetValue(vehicle.Id, out var step) ? new QueuePlace.First(step) : QueuePlace.Front;

    public void Add(Vehicle vehicle, StepId step) => _last[vehicle.Id] = step;

    public void End() => _last.Clear();
}
