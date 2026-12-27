using FarmGame.Client.Style;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What is on a field and what happens to it next.</summary>
public sealed partial class FieldWindow(FieldPixels subject, FarmSimulation simulation, HeightField heights) : InfoWindow(subject.Field.Name)
{
    private const int StepsShown = 5;

    private readonly WorkedField? _worked = simulation.Worked(subject.Field.Id);
    private readonly int[] _covers = new int[Enum.GetValues<GroundCover>().Length];
    private InfoRows _cover = null!;
    private InfoRows? _work;

    public override FieldPixels ShownField => subject;

    public override Job? ShownJob =>
        _worked is not null && _worked.Steps.FirstOrDefault() is Job job && job.StartMs <= simulation.NowMs ? job : null;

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
        if (_worked is not null) _work = AddSection("Work");
    }

    protected override void ShowNow()
    {
        simulation.Ground.CountCovers(subject.Pixels, _covers);
        _cover.Begin();
        for (var cover = 0; cover < _covers.Length; cover++)
            if (_covers[cover] > 0)
                _cover.Add(HudText.Name((GroundCover)cover), HudText.Percent((double)_covers[cover] / subject.Pixels.PixelCount), Palette.Overlay((GroundCover)cover));
        _cover.End();

        if (_work is null) return;
        _work.Begin();
        foreach (var step in _worked!.Steps.Take(StepsShown)) _work.Add(StepName(step), HudText.When(step, simulation));
        _work.End();
    }

    private static string StepName(FieldStep step) => step switch
    {
        Job job => $"{job.Vehicle.Name}, {job.Vehicle.Implement.Name.ToLowerInvariant()}",
        Growth growth => $"Growing to {HudText.Name(growth.Becomes).ToLowerInvariant()}",
        _ => throw new ArgumentException($"Unknown step {step.GetType().Name}.", nameof(step)),
    };
}
