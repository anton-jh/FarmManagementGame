using FarmGame.Client.Orders;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What an implement is for, where it is and which vehicles are to attach it.</summary>
public sealed partial class ImplementWindow(FarmImplement subject, FarmSimulation simulation, PlayerOrders orders) : InfoWindow(subject.Implement.Name)
{
    private InfoRows _place = null!;
    private InfoRows _queued = null!;

    public override IReadOnlyList<FieldPixels> ShownFields => [];

    protected override void Build()
    {
        var facts = AddSection();
        facts.Begin();
        facts.Add("Kind", HudText.Name(subject.Implement.Kind));
        if (subject.Implement.Work is { } work)
        {
            facts.Add("Working width", HudText.Metres(work.WorkingWidthMetres));
            facts.Add("Working speed", HudText.KmPerHour(work.SpeedKmPerHour));
            facts.Add("Slowest speed", HudText.KmPerHour(work.MinSpeedKmPerHour));
        }
        facts.End();
        _place = AddSection();
        _queued = AddSection("To be attached by");
    }

    protected override void ShowNow()
    {
        _place.Begin();
        _place.Add("Where", simulation.HolderOf(subject.Implement.Id) is { } holder ? holder.Name : subject.LeftAt is { } spot ? simulation.Field(spot.Field)!.Pixels.Field.Name : simulation.FarmyardOf(subject)!.Farmyard.Name);
        if (subject.Load is { } load) HudText.AddGrain(_place, "Grain", load, simulation);
        _place.End();

        _queued.Begin();
        var isQueued = false;
        foreach (var vehicle in simulation.Vehicles)
        foreach (var step in vehicle.Steps)
        {
            if (step is not AttachImplement attach || attach.Implement != subject.Implement.Id) continue;
            isQueued = true;
            _queued.Add(vehicle.Name, HudText.StepTime(step, vehicle, orders, simulation).Text);
        }
        if (!isQueued) _queued.Add("Nobody", "");
        _queued.End();
    }
}
