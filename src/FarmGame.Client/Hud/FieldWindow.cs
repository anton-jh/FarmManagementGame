using FarmGame.Client.Orders;
using FarmGame.Client.Style;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What is on a field, what grows there, and its jobs, which the player reorders or removes here.</summary>
public sealed partial class FieldWindow(FieldPixels subject, FarmSimulation simulation, PlayerOrders orders, HeightField heights) : InfoWindow(subject.Field.Name)
{
    private readonly FarmField _field = simulation.Field(subject.Field.Id)!;
    private readonly int[] _covers = new int[Enum.GetValues<GroundCover>().Length];
    private InfoRows _cover = null!;
    private QueueRows<JobId> _jobs = null!;
    private Label _noJobs = null!;

    public override IReadOnlyList<FieldPixels> ShownFields { get; } = [subject];

    public override Vehicle? ShownVehicle => _field.Pass is { StartMs: not null } pass ? simulation.Vehicles.First(v => v.Id == pass.Vehicle) : null;

    public override void _ExitTree() => orders.Given -= RefreshAfterCommand;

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

        AddHeading("Jobs");
        _jobs = new QueueRows<JobId>(Move, job => orders.Give(new RemoveJob(_field.Pixels.Field.Id, job)));
        AddContent(_jobs.Control);
        AddContent(_noJobs = new Label { Text = "None", ThemeTypeVariation = HudTheme.Muted });
        orders.Given += RefreshAfterCommand;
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

        _noJobs.Visible = _field.Jobs.Count == 0;
        _jobs.Show(_field.Jobs.Count, i =>
        {
            var job = _field.Jobs[i];
            var name = HudText.JobName(job, simulation);
            return new QueueRow<JobId>(job.Id, char.ToUpperInvariant(name[0]) + name[1..], job.IsStarted ? HudText.Percent(job.WorkedShareAt(simulation.NowMs)) : "", false,
                !job.IsStarted && i > 0 && !_field.Jobs[i - 1].IsStarted, !job.IsStarted && i < _field.Jobs.Count - 1, []);
        });
    }

    private void Move(JobId job, int places)
    {
        var place = 0;
        while (place < _field.Jobs.Count && _field.Jobs[place].Id != job) place++;
        orders.Give(new MoveJob(_field.Pixels.Field.Id, job, Math.Clamp(place + places, 0, Math.Max(0, _field.Jobs.Count - 1))));
    }

    private void RefreshAfterCommand(string? refusal) => Refresh();
}
