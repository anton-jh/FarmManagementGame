using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Orders;

/// <summary>While it is on, clicked fields are added to one vehicle's queue instead of opening their window.</summary>
public sealed class FieldPicking
{
    /// <summary>The vehicle fields are added for, or null while it is off.</summary>
    public Vehicle? Vehicle { get; private set; }

    /// <summary>The kind of work that is added while it is on.</summary>
    public ImplementKind Kind { get; private set; }

    public event Action? Changed;

    public void Start(Vehicle vehicle, ImplementKind kind) => Set(vehicle, kind);

    /// <summary>Stops picking. False if it was off already.</summary>
    public bool Stop()
    {
        if (Vehicle is null) return false;
        Set(null, Kind);
        return true;
    }

    private void Set(Vehicle? vehicle, ImplementKind kind)
    {
        (Vehicle, Kind) = (vehicle, kind);
        Changed?.Invoke();
    }
}
