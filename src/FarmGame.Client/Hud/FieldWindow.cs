using FarmGame.Client.Orders;
using FarmGame.Client.Style;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What is on a field, what grows there, and its jobs, which the player reorders, removes or copies here, and the vehicles for them.</summary>
public sealed partial class FieldWindow(FieldPixels subject, FarmSimulation simulation, PlayerOrders orders, HeightField heights, OrderDrag drag) : InfoWindow(subject.Field.Name)
{
    private readonly FarmField _field = simulation.Field(subject.Field.Id)!;
    private readonly int[] _covers = new int[Enum.GetValues<GroundCover>().Length];
    private InfoRows _cover = null!;
    private QueueRows<JobId> _jobs = null!;
    private Label _noJobs = null!;
    private Button _copy = null!;
    private InfoRows _vehicles = null!;

    public override IReadOnlyList<FieldPixels> ShownFields { get; } = [subject];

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
        _copy = new Button { Text = "Copy jobs to…", TooltipText = "Then click a field. The same vehicles do the work there last", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        _copy.Pressed += () => drag.Take(new GrabbedFieldJobs(_field));
        AddContent(_copy);
        _vehicles = AddSection("Vehicles");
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
        _copy.Disabled = !JobCopy.IsPossibleFrom(simulation, _field);
        var abandoned = simulation.AbandonedJobs().ToList();
        _jobs.Show(_field.Jobs.Count, i =>
        {
            var job = _field.Jobs[i];
            var isAbandoned = abandoned.Contains(job);
            var name = i > 0 && job.Start == JobStart.Following ? $"Job {i + 1}, follows job {i}" : $"Job {i + 1}";
            return new QueueRow<JobId>(job.Id, name, job.IsStarted ? HudText.JobProgress(job, isAbandoned, simulation) : "", isAbandoned,
                !job.IsStarted && i > 0 && !_field.Jobs[i - 1].IsStarted, !job.IsStarted && i < _field.Jobs.Count - 1, []);
        });

        _vehicles.Begin();
        var hasVehicles = false;
        foreach (var vehicle in simulation.Vehicles)
        foreach (var step in vehicle.Steps)
        {
            var (id, verb) = step switch
            {
                WorkField work => (work.Job, "Job"),
                SupportJob support => (support.Job, "Supports job"),
                _ => ((JobId?)null, ""),
            };
            if (id is not { } jobId || _field.Job(jobId) is not { } job) continue;
            hasVehicles = true;
            _vehicles.Add(vehicle.Name, $"{verb} {HudText.JobNumber(job)}, {HudText.Progress(step, vehicle)}");
        }
        if (!hasVehicles) _vehicles.Add("None", "");
        _vehicles.End();
    }

    private void Move(JobId job, int places)
    {
        var place = 0;
        while (place < _field.Jobs.Count && _field.Jobs[place].Id != job) place++;
        orders.Give(new MoveJob(_field.Pixels.Field.Id, job, Math.Clamp(place + places, 0, Math.Max(0, _field.Jobs.Count - 1))));
    }

    private void RefreshAfterCommand(string? refusal) => Refresh();
}
