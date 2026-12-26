using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What a machine is doing and what is planned for it.</summary>
public sealed partial class MachineWindow(Machine machine, FarmSimulation simulation) : InfoWindow(machine.Name)
{
    private const int JobsShown = 5;

    private InfoRows _now = null!;
    private InfoRows _planned = null!;

    public override FieldPixels? ShownField => ShownJob?.Field.Pixels;

    public override Job? ShownJob => machine.JobAt(simulation.NowMs);

    protected override void Build()
    {
        var facts = AddSection();
        facts.Begin();
        facts.Add("Implement", machine.Implement.Name);
        facts.Add("Working width", $"{machine.Implement.WorkingWidthMetres:0.#} m");
        facts.End();
        _now = AddSection("Now");
        _planned = AddSection("Planned");
    }

    protected override void ShowNow()
    {
        var job = ShownJob;
        _now.Begin();
        if (job is null)
        {
            _now.Add("Waiting", "");
        }
        else
        {
            _now.Add("Field", job.Field.Pixels.Field.Name);
            _now.Add("Worked", HudText.Percent(job.WorkedShareAt(simulation.NowMs)));
            _now.Add("Done", HudText.When(simulation.DateAt(job.EndMs), simulation.DateAt(simulation.NowMs)));
        }
        _now.End();

        _planned.Begin();
        foreach (var next in machine.Jobs.Skip(job is null ? 0 : 1).Take(JobsShown)) _planned.Add(next.Field.Pixels.Field.Name, HudText.When(next, simulation));
        if (machine.Jobs.Count == (job is null ? 0 : 1)) _planned.Add("Nothing", "");
        _planned.End();
    }
}
