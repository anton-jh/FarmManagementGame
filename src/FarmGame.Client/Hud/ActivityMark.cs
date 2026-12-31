using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle is doing, as a picture and its colour.</summary>
public readonly record struct ActivityMark(MenuIcon Icon, Color Colour)
{
    public static ActivityMark Of(Vehicle vehicle, PlayerOrders orders) => vehicle.Activity switch
    {
        Working { Pass: { } pass } => new(MenuIcons.For(vehicle.Mounted.Items.Last(i => pass.Implements.Ids.Contains(i.Implement.Id)).Implement.Kind), HudTheme.JobDone),
        Driving => new(MenuIcon.Drive, HudTheme.Text),
        Emptying => new(MenuIcon.Empty, HudTheme.JobDone),
        ChangingImplement { Step: AttachImplement } => new(MenuIcon.Attach, HudTheme.JobDone),
        ChangingImplement => new(MenuIcon.Detach, HudTheme.JobDone),
        Standing when HudText.IsStuck(vehicle, orders) => new(MenuIcon.Problem, HudTheme.Alert),
        Standing { Step: null } => new(MenuIcon.Idle, HudTheme.MutedText),
        InLine or Standing => new(MenuIcon.Wait, HudTheme.MutedText),
        var other => throw new ArgumentException($"Unknown activity {other.GetType().Name}.", nameof(vehicle)),
    };
}
