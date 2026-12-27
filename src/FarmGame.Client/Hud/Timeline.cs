using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The jobs of every vehicle over time, one row each. Time slides past a line that marks now; the mouse wheel changes
/// how much time is shown.
/// </summary>
public sealed partial class Timeline : Control
{
    private const float NamesWidth = 170;
    private const float RowHeight = 24;
    private const float BarInset = 3;
    private const float MinTickPx = 90;
    private const float NowShare = 0.12f;
    private const int FontSize = 15;
    private const double ZoomStep = 1.25;
    private const double HourMs = 3_600_000;
    private const double DayMs = 24 * HourMs;
    private const double MinSpanMs = 6 * HourMs;

    private static readonly double[] TickSteps = [HourMs, 3 * HourMs, 6 * HourMs, 12 * HourMs, DayMs, 2 * DayMs, 7 * DayMs, 14 * DayMs];

    private readonly FarmSimulation _simulation;
    private readonly InfoWindows _windows;
    private readonly double _maxSpanMs;
    private readonly Dictionary<long, string> _tickText = [];
    private readonly Dictionary<string, float> _nameWidths = [];
    private double _spanMs = 2 * DayMs;
    private long _drawnMs = -1;
    private Vehicle? _drawnFront;

    public Timeline(FarmSimulation simulation, InfoWindows windows)
    {
        _simulation = simulation;
        _windows = windows;
        _maxSpanMs = Math.Max(MinSpanMs, simulation.PlanAheadMs);
        ClipContents = true;
        CustomMinimumSize = new Vector2(0, RowHeight * (simulation.Vehicles.Count + 1) + BarInset);
        Resized += QueueRedraw;
    }

    private double PxPerMs => (Size.X - NamesWidth) / _spanMs;

    private double StartMs => _simulation.NowMs - _spanMs * NowShare;

    private float XAt(double ms) => NamesWidth + (float)((ms - StartMs) * PxPerMs);

    public override void _Process(double delta)
    {
        if (_drawnMs == _simulation.NowMs && _drawnFront == _windows.FrontVehicle) return;
        // Less than half a pixel can't be seen.
        if (_drawnMs >= 0 && (_simulation.NowMs - _drawnMs) * PxPerMs < 0.5 && _drawnFront == _windows.FrontVehicle) return;
        QueueRedraw();
    }

    public override void _Draw()
    {
        _drawnMs = _simulation.NowMs;
        _drawnFront = _windows.FrontVehicle;
        var font = GetThemeDefaultFont();
        DrawLine(Vector2.Zero, new Vector2(Size.X, 0), HudTheme.Line);
        DrawTicks(font);

        for (var i = 0; i < _simulation.Vehicles.Count; i++)
        {
            var vehicle = _simulation.Vehicles[i];
            var top = RowHeight * (i + 1);
            foreach (var job in vehicle.Jobs)
            {
                if (XAt(job.StartMs) > Size.X) break;
                DrawJob(job, top, font);
            }
        }

        var now = XAt(_simulation.NowMs);
        DrawLine(new Vector2(now, 0), new Vector2(now, Size.Y), HudTheme.Light, 2);

        // Over the bars, which run out of sight behind the names.
        DrawRect(new Rect2(0, 1, NamesWidth, Size.Y), HudTheme.Surface with { A = 1 });
        for (var i = 0; i < _simulation.Vehicles.Count; i++)
        {
            var vehicle = _simulation.Vehicles[i];
            Write(font, vehicle.Name, 2 * HudTheme.Gap, RowHeight * (i + 1), vehicle == _drawnFront ? HudTheme.Text : HudTheme.MutedText);
        }
    }

    private void DrawTicks(Font font)
    {
        var step = (long)Array.Find(TickSteps, s => s * PxPerMs >= MinTickPx);
        if (step == 0) step = (long)TickSteps[^1];
        if (_tickText.Count > 200) _tickText.Clear();
        var end = StartMs + _spanMs;
        for (var ms = (long)Math.Max(0, Math.Floor(StartMs / step)) * step; ms <= end; ms += step)
        {
            var x = XAt(ms);
            var midnight = ms % (long)DayMs == 0;
            DrawLine(new Vector2(x, 0), new Vector2(x, Size.Y), midnight ? HudTheme.StrongLine : HudTheme.Line);
            if (!_tickText.TryGetValue(ms, out var text))
                _tickText[ms] = text = midnight ? HudText.Date(_simulation.DateAt(ms)) : HudText.Time(_simulation.DateAt(ms));
            Write(font, text, x + HudTheme.Gap, 0, HudTheme.MutedText);
        }
    }

    private void DrawJob(Job job, float top, Font font)
    {
        float from = XAt(job.StartMs), to = Math.Max(XAt(job.EndMs) - 1, from + 1);
        var bar = new Rect2(from, top + BarInset, to - from, RowHeight - 2 * BarInset);
        var running = job.StartMs <= _simulation.NowMs;
        DrawRect(bar, running ? HudTheme.JobLeft : HudTheme.JobPlanned);
        if (running) DrawRect(bar with { Size = new Vector2(XAt(_simulation.NowMs) - from, bar.Size.Y) }, HudTheme.JobDone);
        // A bar that starts behind the vehicles' names keeps its text in sight. Names that don't fit are left out, as
        // a cut-off number would be another field's.
        var textFrom = Math.Max(from, NamesWidth) + HudTheme.Gap;
        var name = job.Field.Pixels.Field.Name;
        if (!_nameWidths.TryGetValue(name, out var width)) _nameWidths[name] = width = font.GetStringSize(name, fontSize: FontSize).X;
        if (width <= to - textFrom) Write(font, name, textFrom, top, running ? HudTheme.DarkText : HudTheme.Text);
    }

    private void Write(Font font, string text, float x, float top, Color colour)
    {
        var baseline = top + (RowHeight + font.GetAscent(FontSize) - font.GetDescent(FontSize)) / 2;
        DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1, FontSize, colour);
    }

    public override void _GuiInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                Zoom(1 / ZoomStep);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                Zoom(ZoomStep);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click when VehicleAt(click.Position) is { } vehicle:
                _windows.Open(vehicle);
                break;
            default:
                return;
        }
        AcceptEvent();
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        if (VehicleAt(atPosition) is not { } vehicle || atPosition.X < NamesWidth) return "";
        var ms = StartMs + (atPosition.X - NamesWidth) / PxPerMs;
        foreach (var job in vehicle.Jobs)
            if (job.StartMs <= ms && ms < job.EndMs)
                return $"{job.Field.Pixels.Field.Name}\n{HudText.DateTime(_simulation.DateAt(job.StartMs))} to {HudText.When(_simulation.DateAt(job.EndMs), _simulation.DateAt(job.StartMs))}";
        return "";
    }

    private void Zoom(double factor)
    {
        _spanMs = Math.Clamp(_spanMs * factor, MinSpanMs, _maxSpanMs);
        QueueRedraw();
    }

    private Vehicle? VehicleAt(Vector2 at)
    {
        var row = (int)MathF.Floor(at.Y / RowHeight) - 1;
        return row >= 0 && row < _simulation.Vehicles.Count ? _simulation.Vehicles[row] : null;
    }
}
