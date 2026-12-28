using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// What every vehicle will do as things stand (07, Forecast), one row each: work as named bars, drives as thin ones,
/// waits as empty ones. Time slides past a line that marks now; the mouse wheel changes
/// how much time is shown.
/// </summary>
public sealed partial class Timeline : Control
{
    private const float NamesWidth = 170;
    private const float RowHeight = 24;
    private const float BarInset = 3;
    private const float DriveInset = 10;
    private const float MinTickPx = 90;
    private const float NowShare = 0.12f;
    private const int FontSize = 15;
    private const double ZoomStep = 1.25;
    private const double HourMs = 3_600_000;
    private const double DayMs = 24 * HourMs;
    private const double MinSpanMs = 6 * HourMs;

    private static readonly double[] TickSteps = [HourMs, 3 * HourMs, 6 * HourMs, 12 * HourMs, DayMs, 2 * DayMs, 7 * DayMs, 14 * DayMs];

    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly InfoWindows _windows;
    private readonly VehicleMenu _menu;
    private readonly MachineDrag _drag;
    private readonly double _maxSpanMs;
    private readonly Dictionary<long, string> _tickText = [];
    private readonly Dictionary<string, float> _nameWidths = [];
    private double _spanMs = 2 * DayMs;
    private long _drawnMs = -1;
    private Vehicle? _drawnFront;
    private Forecast? _drawnForecast;

    public Timeline(FarmSimulation simulation, PlayerOrders orders, InfoWindows windows, VehicleMenu menu, MachineDrag drag)
    {
        _simulation = simulation;
        _orders = orders;
        _windows = windows;
        _menu = menu;
        _drag = drag;
        _maxSpanMs = Math.Max(MinSpanMs, simulation.ForecastMs);
        ClipContents = true;
        CustomMinimumSize = new Vector2(0, RowHeight * (simulation.Vehicles.Count + 1) + BarInset);
        Resized += QueueRedraw;
    }

    private double PxPerMs => (Size.X - NamesWidth) / _spanMs;

    private double StartMs => _simulation.NowMs - _spanMs * NowShare;

    private float XAt(double ms) => NamesWidth + (float)((ms - StartMs) * PxPerMs);

    public override void _Process(double delta)
    {
        // Less than half a pixel can't be seen.
        var hasMoved = _simulation.NowMs != _drawnMs && (_drawnMs < 0 || (_simulation.NowMs - _drawnMs) * PxPerMs >= 0.5);
        if (!hasMoved && _drawnFront == _windows.FrontVehicle && _drawnForecast == _orders.Forecast) return;
        QueueRedraw();
    }

    public override void _Draw()
    {
        _drawnMs = _simulation.NowMs;
        _drawnFront = _windows.FrontVehicle;
        _drawnForecast = _orders.Forecast;
        var font = GetThemeDefaultFont();
        DrawLine(Vector2.Zero, new Vector2(Size.X, 0), HudTheme.Line);
        DrawTicks(font);

        for (var i = 0; i < _simulation.Vehicles.Count; i++)
        {
            var vehicle = _simulation.Vehicles[i];
            var top = RowHeight * (i + 1);
            if (_drawnForecast is null) continue;
            foreach (var entry in _drawnForecast.Of(vehicle.Id))
            {
                if (XAt(entry.StartMs) > Size.X) break;
                DrawEntry(entry, top, font);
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

    private void DrawEntry(ForecastEntry entry, float top, Font font)
    {
        float from = XAt(entry.StartMs), to = entry.EndMs is { } endMs ? Math.Max(XAt(endMs) - 1, from + 1) : Size.X;
        // What is out of sight isn't drawn, however long the entry is.
        (from, to) = (Math.Max(from, 0), Math.Min(to, Size.X));
        if (to <= from) return;
        var inset = entry.Kind == ForecastKind.Drive ? DriveInset : BarInset;
        var bar = new Rect2(from, top + inset, to - from, RowHeight - 2 * inset);
        if (entry.Kind == ForecastKind.Drive)
        {
            DrawRect(bar, HudTheme.Drive);
            return;
        }

        var now = XAt(_simulation.NowMs);
        var isRunning = entry.Kind is ForecastKind.Work or ForecastKind.Support or ForecastKind.ChangeImplement && entry.StartMs <= _simulation.NowMs;
        Color text;
        if (entry.Kind == ForecastKind.Wait)
        {
            text = HudText.Problem(entry) is not null ? HudTheme.Alert : HudTheme.MutedText;
            DrawRect(bar, text, filled: false);
        }
        else
        {
            text = isRunning ? HudTheme.DarkText : HudTheme.Text;
            DrawRect(bar, isRunning ? HudTheme.JobLeft : HudTheme.JobPlanned);
            if (isRunning && now > from) DrawRect(bar with { Size = new Vector2(Math.Min(now, to) - from, bar.Size.Y) }, HudTheme.JobDone);
            if (entry.Warning is not null) DrawRect(bar, HudTheme.Alert, filled: false);
        }

        // A bar that starts behind the vehicles' names keeps its text in sight. Names that don't fit are left out, as
        // a cut-off number would be another field's.
        var textFrom = Math.Max(from, NamesWidth) + HudTheme.Gap;
        var name = entry.Step is WorkField work && HudText.Problem(entry) is null
            ? _simulation.Field(work.Field)!.Pixels.Field.Name
            : HudText.Describe(entry, _simulation);
        if (!_nameWidths.TryGetValue(name, out var width)) _nameWidths[name] = width = font.GetStringSize(name, fontSize: FontSize).X;
        if (width <= to - textFrom) Write(font, name, textFrom, top, text);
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
                if (click.Position.X < NamesWidth) _drag.Press(vehicle, click.GlobalPosition);
                break;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } click when !_drag.WasDragged && VehicleAt(click.Position) is { } vehicle:
                _windows.Open(vehicle);
                break;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Right } click when VehicleAt(click.Position) is { } vehicle:
                _menu.Open(vehicle, click.GlobalPosition);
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
        foreach (var entry in _orders.Forecast?.Of(vehicle.Id) ?? [])
            if (entry.StartMs <= ms && !(ms >= entry.EndMs))
                return $"{HudText.Describe(entry, _simulation)}\n{HudText.DateTime(_simulation.DateAt(entry.StartMs))} {(entry.EndMs is { } endMs ? $"to {HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(entry.StartMs))}" : "and no end in sight")}";
        return "";
    }

    private void Zoom(double factor)
    {
        _spanMs = Math.Clamp(_spanMs * factor, MinSpanMs, _maxSpanMs);
        QueueRedraw();
    }

    /// <summary>The vehicle whose name is at a screen position, if any.</summary>
    public Vehicle? NameAt(Vector2 screen) => screen.X - GlobalPosition.X < NamesWidth ? VehicleAt(screen - GlobalPosition) : null;

    private Vehicle? VehicleAt(Vector2 at)
    {
        var row = (int)MathF.Floor(at.Y / RowHeight) - 1;
        return row >= 0 && row < _simulation.Vehicles.Count ? _simulation.Vehicles[row] : null;
    }
}
