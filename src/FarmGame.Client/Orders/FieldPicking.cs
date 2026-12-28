using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Orders;

/// <summary>What fields are picked for.</summary>
public abstract record PickPurpose
{
    /// <summary>Work on each field clicked.</summary>
    public sealed record Work : PickPurpose;

    /// <summary>Wait until a job on the field is done.</summary>
    public sealed record Wait : PickPurpose;

    /// <summary>Support a job on the field.</summary>
    public sealed record Support : PickPurpose;

    /// <summary>Drive to the spot clicked.</summary>
    public sealed record Drive : PickPurpose;

    /// <summary>Leave an implement at the spot clicked.</summary>
    public sealed record Leave(ImplementId Implement) : PickPurpose;
}

/// <summary>While it is on, clicked fields are for one vehicle's queue instead of opening their window.</summary>
public sealed class FieldPicking
{
    /// <summary>The vehicle fields are picked for, and what for, or null while it is off.</summary>
    public (Vehicle Vehicle, PickPurpose Purpose)? Current { get; private set; }

    public event Action? Changed;

    /// <summary>Raised with the reason when a field that was clicked can't be used.</summary>
    public event Action<string>? Refused;

    public bool IsFor(Vehicle vehicle, PickPurpose purpose) => Current == (vehicle, purpose);

    public void Start(Vehicle vehicle, PickPurpose purpose) => Set((vehicle, purpose));

    /// <summary>Stops picking. False if it was off already.</summary>
    public bool Stop()
    {
        if (Current is null) return false;
        Set(null);
        return true;
    }

    public void Refuse(string reason) => Refused?.Invoke(reason);

    private void Set((Vehicle, PickPurpose)? current)
    {
        Current = current;
        Changed?.Invoke();
    }
}
