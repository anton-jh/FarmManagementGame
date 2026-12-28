using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>Whether the planning view is open, and what is selected in it.</summary>
public sealed class Planning
{
    private bool _isOpen;

    public event Action? Changed;

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (_isOpen == value) return;
            _isOpen = value;
            Changed?.Invoke();
        }
    }

    public Vehicle? Vehicle { get; private set; }

    /// <summary>The step that is selected, or null for the end of the queue. It may be done by now.</summary>
    public StepId? Step { get; private set; }

    public void Select(Vehicle vehicle, StepId? step = null)
    {
        (Vehicle, Step) = (vehicle, step);
        Changed?.Invoke();
    }
}
