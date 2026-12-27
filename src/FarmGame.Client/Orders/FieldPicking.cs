using FarmGame.Core.Simulation;

namespace FarmGame.Client.Orders;

/// <summary>While it is on, clicked fields are added to one vehicle's queue instead of opening their window.</summary>
public sealed class FieldPicking
{
    /// <summary>The vehicle fields are added for, or null while it is off.</summary>
    public Vehicle? Vehicle { get; private set; }

    public event Action? Changed;

    public void Start(Vehicle vehicle) => Set(vehicle);

    /// <summary>Stops picking. False if it was off already.</summary>
    public bool Stop()
    {
        if (Vehicle is null) return false;
        Set(null);
        return true;
    }

    private void Set(Vehicle? vehicle)
    {
        Vehicle = vehicle;
        Changed?.Invoke();
    }
}
