using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>Whether the planning view is open, and which step of the selected vehicle is selected in it.</summary>
public sealed class Planning
{
    private readonly Selection _selection;
    private bool _isOpen;

    public Planning(Selection selection)
    {
        _selection = selection;
        selection.Changed += () =>
        {
            Step = null;
            Changed?.Invoke();
        };
    }

    /// <summary>Raised when it opens or closes, and when another vehicle or step is selected.</summary>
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

    public Vehicle? Vehicle => _selection.Vehicle;

    /// <summary>The step that is selected, or null for the end of the queue. It may be done by now.</summary>
    public StepId? Step { get; private set; }

    public void Select(Vehicle vehicle, StepId? step = null)
    {
        _selection.Select(vehicle);
        if (Step == step) return;
        Step = step;
        Changed?.Invoke();
    }
}
