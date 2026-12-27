using FarmGame.Client.Orders;
using FarmGame.Client.Style;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What is on a field, what grows there and which vehicles are to work it.</summary>
public sealed partial class FieldWindow(FieldPixels subject, FarmSimulation simulation, PlayerOrders orders, HeightField heights) : InfoWindow(subject.Field.Name)
{
    private readonly FarmField _field = simulation.Field(subject.Field.Id)!;
    private readonly int[] _covers = new int[Enum.GetValues<GroundCover>().Length];
    private InfoRows _cover = null!;
    private InfoRows _work = null!;

    public override IReadOnlyList<FieldPixels> ShownFields { get; } = [subject];

    public override Vehicle? ShownVehicle => _field.Job is { StartMs: not null } job ? simulation.Vehicles.First(v => v.Id == job.Vehicle) : null;

    protected override void Build()
    {
        var (low, high) = subject.HeightRangeMetres(heights);
        var facts = AddSection();
        facts.Begin();
        facts.Add("Number", subject.Field.Id.Value.ToString());
        facts.Add("Area", HudText.Hectares(subject.AreaHectares(simulation.World.MetresPerPixel)));
        facts.Add("Height", $"{low:0} to {high:0} m");
        facts.End();
        _cover = AddSection("Ground cover");
        _work = AddSection("Work");
    }

    protected override void ShowNow()
    {
        simulation.Ground.CountCovers(subject.Pixels, _covers);
        _cover.Begin();
        for (var cover = 0; cover < _covers.Length; cover++)
            if (_covers[cover] > 0)
                _cover.Add(HudText.Name((GroundCover)cover), HudText.Percent((double)_covers[cover] / subject.Pixels.PixelCount), Palette.Overlay((GroundCover)cover));
        if (_field is { GrowsInto: { } next, GrownMs: { } grownMs })
            _cover.Add($"Growing to {HudText.Name(next).ToLowerInvariant()}", HudText.When(simulation.DateAt(grownMs), simulation.DateAt(simulation.NowMs)));
        _cover.End();

        _work.Begin();
        var isQueued = false;
        foreach (var vehicle in simulation.Vehicles)
        foreach (var step in vehicle.Steps)
        {
            if (step is not WorkField work || work.Field != subject.Field.Id) continue;
            isQueued = true;
            _work.Add($"{vehicle.Name}, {HudText.Name(work.Kind).ToLowerInvariant()}", HudText.StepTime(step, vehicle, orders, simulation).Text);
        }
        if (!isQueued) _work.Add("Nothing", "");
        _work.End();
    }
}
