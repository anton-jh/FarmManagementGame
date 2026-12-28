using FarmGame.Core.Simulation;

namespace FarmGame.Client.Orders;

/// <summary>What fields are picked for.</summary>
public enum PickPurpose
{
    /// <summary>Work on each field clicked.</summary>
    Work,

    /// <summary>Wait until a job on the field is done.</summary>
    Wait,
}

/// <summary>While it is on, clicked fields are for one vehicle's queue instead of opening their window.</summary>
public sealed class FieldPicking
{
    /// <summary>The vehicle fields are picked for, or null while it is off.</summary>
    public Vehicle? Vehicle { get; private set; }

    public PickPurpose Purpose { get; private set; }

    public event Action? Changed;

    /// <summary>Raised with the reason when a field that was clicked can't be used.</summary>
    public event Action<string>? Refused;

    public bool IsFor(Vehicle vehicle, PickPurpose purpose) => Vehicle == vehicle && Purpose == purpose;

    public void Start(Vehicle vehicle, PickPurpose purpose) => Set(vehicle, purpose);

    /// <summary>Stops picking. False if it was off already.</summary>
    public bool Stop()
    {
        if (Vehicle is null) return false;
        Set(null, Purpose);
        return true;
    }

    public void Refuse(string reason) => Refused?.Invoke(reason);

    private void Set(Vehicle? vehicle, PickPurpose purpose)
    {
        (Vehicle, Purpose) = (vehicle, purpose);
        Changed?.Invoke();
    }
}
