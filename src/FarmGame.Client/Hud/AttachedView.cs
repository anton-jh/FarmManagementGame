using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// A vehicle with what is attached to it now. The implement under the pointer, or else the selected one, is marked with
/// everything that would come off with it, and has a button that detaches it on the spot. The vehicle and its implements can be dragged from here.
/// </summary>
public sealed partial class AttachedView : VBoxContainer
{
    private static readonly Vector2I PictureSizePx = new(290, 160);

    private readonly Vehicle _vehicle;
    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly MachineDrag _drag;
    private readonly MachinePreview _picture;
    private readonly Label _names = new() { HorizontalAlignment = HorizontalAlignment.Center, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private readonly Button _detach = new() { Text = "×", TooltipText = "Detach here. With Shift: after the other direct orders", FocusMode = FocusModeEnum.None, Visible = false };
    private ImplementId? _selected;
    private ImplementId? _marked;
    private MountedImplements? _shown;

    /// <summary>What was found under the pointer, kept until the pointer or the picture changes.</summary>
    private (Vector2 At, MountedImplements Mounted, ImplementId? Implement)? _found;

    public AttachedView(Vehicle vehicle, FarmSimulation simulation, PlayerOrders orders, MachineModels models, MachineDrag drag)
    {
        (_vehicle, _simulation, _orders, _drag) = (vehicle, simulation, orders, drag);
        _picture = new MachinePreview(models, PictureSizePx) { MouseFilter = MouseFilterEnum.Pass };
        _picture.GuiInput += Select;
        _picture.AddChild(_detach);
        _detach.Pressed += Detach;
        AddChild(_picture);
        AddChild(_names);
    }

    public override void _Process(double delta)
    {
        _picture.Show(_vehicle);
        if (_selected is { } selected && !_vehicle.Mounted.Has(selected)) _selected = null;
        var marked = UnderPointer() ?? _selected;
        if (marked != _marked || !ReferenceEquals(_shown, _vehicle.Mounted)) Mark(marked);
        if (_marked is not { } implement) return;
        _detach.Visible = !IsBeingDetached(implement);
        _detach.Position = (_picture.TopOf(implement) - _detach.Size / 2).Clamp(Vector2.Zero, _picture.Size - _detach.Size).Round();
    }

    private ImplementId? UnderPointer()
    {
        var under = GetViewport().GuiGetHoveredControl();
        // The button belongs to the marked implement, also where it covers another one.
        if (under == _detach) return _marked;
        if (under != _picture) return null;
        var at = _picture.GetLocalMousePosition();
        if (_found is { } found && found.At == at && ReferenceEquals(found.Mounted, _vehicle.Mounted)) return found.Implement;
        _picture.IsOnMachine(at, out var implement);
        _found = (at, _vehicle.Mounted, implement);
        return implement;
    }

    private void Mark(ImplementId? implement)
    {
        (_marked, _shown) = (implement, _vehicle.Mounted);
        if (implement is not { } id)
        {
            _detach.Visible = false;
            _picture.Mark([]);
            _names.Text = _shown.Items.Count == 0 ? "Nothing attached" : NamesOf(_shown.Items);
            return;
        }
        var stays = _shown.Without(id);
        var comesOff = _shown.Items.Where(i => !stays.Has(i.Implement.Id)).ToList();
        _picture.Mark(comesOff.Select(i => i.Implement.Id).ToList());
        _names.Text = $"{NamesOf(comesOff)}: {HudText.Name(comesOff[0].Place, _simulation)}";
    }

    private static string NamesOf(IEnumerable<MountedImplement> implements) => string.Join(" + ", implements.Select(i => i.Implement.Name));

    /// <summary>Whether that is under way, so that the player doesn't start it over.</summary>
    private bool IsBeingDetached(ImplementId implement) => _vehicle.Activity is ChangingImplement { Step: DetachInPlace detach } && detach.Implement == implement;

    private void Select(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press) return;
        var isOnMachine = _picture.IsOnMachine(press.Position, out _selected);
        if (isOnMachine) _drag.Press(_selected is { } implement ? _simulation.Implement(implement)! : _vehicle, press.GlobalPosition);
    }

    private void Detach()
    {
        if (_marked is { } implement) _orders.Give(new AddDetachInPlace(_vehicle.Id, implement) { At = PlayerOrders.DirectPlace });
    }
}
