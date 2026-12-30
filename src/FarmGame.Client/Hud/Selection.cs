using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>The machine the player has selected, if any. A selected vehicle is the one that orders on the map go to.</summary>
public sealed class Selection
{
    public event Action? Changed;

    /// <summary>A <see cref="FarmGame.Core.Simulation.Vehicle"/> or <see cref="FarmImplement"/>, or null for nothing.</summary>
    public object? Machine { get; private set; }

    public Vehicle? Vehicle => Machine as Vehicle;

    public void Select(Vehicle vehicle) => Change(vehicle);

    public void Select(FarmImplement implement) => Change(implement);

    public void Clear() => Change(null);

    private void Change(object? machine)
    {
        if (Machine == machine) return;
        Machine = machine;
        Changed?.Invoke();
    }
}
