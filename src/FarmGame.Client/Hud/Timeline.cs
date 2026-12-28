using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// What every vehicle will do as things stand (07, Forecast), one row each: work as named bars, drives as thin ones,
/// waits as empty ones. Time slides past a line that marks now; the mouse wheel changes how much time is shown. In the
/// planning view, a second lane shows what is attached, the player can look further ahead, and planned steps can be
/// dragged.
/// </summary>
public sealed partial class Timeline : Control
{
    private const float NamesWidth = 170;
    private const float RowHeight = 24;
    private const float ImplementsHeight = 22;
    private const float RowGap = 6;
    private const float BarInset = 3;
    private const float DriveInset = 10;
    private const float MinTickPx = 90;
    private const float NowShare = 0.12f;

    /// <summary>How many vehicles are seen at once outside the planning view. Half a row shows that there are more to scroll to.</summary>
    private const float MostRows = 8.5f;
    private const float MarkPx = 3;
    private const float MarkDashPx = 7;
    private const int FontSize = 15;
    private const double ZoomStep = 1.25;
    private const double HourMs = 3_600_000;
    private const double DayMs = 24 * HourMs;
    private const double MinSpanMs = 6 * HourMs;

    /// <summary>Dropping something this close after the last step adds no wait.</summary>
    private const float SnapPx = 40;

    private static readonly double[] TickSteps = [HourMs, 3 * HourMs, 6 * HourMs, 12 * HourMs, DayMs, 2 * DayMs, 7 * DayMs, 14 * DayMs];

    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly InfoWindows _windows;
    private readonly VehicleMenu _menu;
    private readonly Planning _planning;
    private readonly OrderDrag _drag;
    private readonly double _maxSpanMs;
    private readonly List<(long Ms, bool IsMidnight)> _ticks = [];
    private readonly Dictionary<long, string> _tickText = [];
    private readonly Dictionary<string, float> _nameWidths = [];
    private readonly List<List<ImplementPeriod>> _periods = [];
    private int _rows;
    private double _spanMs = 2 * DayMs;

    /// <summary>How far ahead and down it is scrolled.</summary>
    private double _aheadMs;
    private float _downPx;

    /// <summary>Where the right button was pressed, until it is let go, and whether that has become a drag.</summary>
    private (Vector2 At, bool IsDrag)? _rightPress;

    /// <summary>Whether the times were pressed with the left button, which pulls them along.</summary>
    private bool _isPullingTimes;
    private PlanSpot? _drawnSpot;
    private long _drawnMs = -1;
    private Vehicle? _drawnFront;
    private Forecast? _drawnForecast;

    public Timeline(FarmSimulation simulation, PlayerOrders orders, InfoWindows windows, VehicleMenu menu, OrderDrag drag, Planning planning)
    {
        _simulation = simulation;
        _orders = orders;
        _windows = windows;
        _menu = menu;
        _drag = drag;
        _planning = planning;
        _maxSpanMs = Math.Max(MinSpanMs, simulation.ForecastMs);
        ClipContents = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MakeRows();
        Resized += () => Look(_aheadMs, _downPx);
        planning.Changed += () => Look(_aheadMs, _downPx);
    }

    private double PxPerMs => (Size.X - NamesWidth) / _spanMs;

    private double StartMs => _simulation.NowMs - _spanMs * NowShare + _aheadMs;

    /// <summary>The height of all lanes of a vehicle.</summary>
    private float RowPx => _planning.IsOpen ? RowHeight + ImplementsHeight + RowGap : RowHeight;

    private float TopOf(int row) => RowHeight + RowPx * row - _downPx;

    private Vehicle? Highlighted => _planning.IsOpen ? _planning.Vehicle : _windows.FrontVehicle;

    private float XAt(double ms) => NamesWidth + (float)((ms - StartMs) * PxPerMs);

    private double MsAt(float x) => StartMs + (x - NamesWidth) / PxPerMs;

    /// <summary>A row for every vehicle on the farm.</summary>
    private void MakeRows()
    {
        _rows = _simulation.Vehicles.Count;
        CustomMinimumSize = new Vector2(0, RowHeight * (Math.Min(_rows, MostRows) + 1) + BarInset);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_rows != _simulation.Vehicles.Count) MakeRows();
        // Less than half a pixel can't be seen.
        var hasMoved = _simulation.NowMs != _drawnMs && (_drawnMs < 0 || (_simulation.NowMs - _drawnMs) * PxPerMs >= 0.5);
        if (!hasMoved && _drawnFront == Highlighted && _drawnForecast == _orders.Forecast && _drawnSpot == _drag.Target as PlanSpot) return;
        QueueRedraw();
    }

    public override void _Draw()
    {
        _drawnMs = _simulation.NowMs;
        _drawnFront = Highlighted;
        _drawnSpot = _drag.Target as PlanSpot;
        if (_drawnForecast != _orders.Forecast)
        {
            _drawnForecast = _orders.Forecast;
            _periods.Clear();
            if (_drawnForecast is not null) _periods.AddRange(_simulation.Vehicles.Select(v => ImplementPeriod.Of(v.Id, _drawnForecast)));
        }
        var font = GetThemeDefaultFont();
        DrawLine(Vector2.Zero, new Vector2(Size.X, 0), HudTheme.Line);
        PlaceTicks();
        foreach (var (ms, isMidnight) in _ticks) DrawLine(new Vector2(XAt(ms), 0), new Vector2(XAt(ms), Size.Y), isMidnight ? HudTheme.StrongLine : HudTheme.Line);

        for (var i = 0; i < _simulation.Vehicles.Count; i++)
        {
            var vehicle = _simulation.Vehicles[i];
            var top = TopOf(i);
            if (_planning.IsOpen) DrawLine(new Vector2(0, top - RowGap / 2), new Vector2(Size.X, top - RowGap / 2), HudTheme.Line);
            if (_drawnForecast is null) continue;
            foreach (var entry in _drawnForecast.Of(vehicle.Id))
            {
                if (XAt(entry.StartMs) > Size.X) break;
                DrawEntry(entry, top, font);
                DrawTiming(entry, vehicle, top);
            }
            if (_planning.IsOpen && i < _periods.Count)
                foreach (var period in _periods[i]) DrawPeriod(period, top + RowHeight, font);
        }

        var now = XAt(_simulation.NowMs);
        DrawLine(new Vector2(now, 0), new Vector2(now, Size.Y), HudTheme.Light, 2);

        if (_drawnSpot is { } spot && _drawnForecast is not null) DrawSpot(spot, _drawnForecast);

        // Over the bars, which run out of sight behind the names.
        DrawRect(new Rect2(0, 1, NamesWidth, Size.Y), HudTheme.Surface with { A = 1 });
        for (var i = 0; i < _simulation.Vehicles.Count; i++)
        {
            var vehicle = _simulation.Vehicles[i];
            Write(font, vehicle.Name, 2 * HudTheme.Gap, TopOf(i), vehicle == _drawnFront ? HudTheme.Text : HudTheme.MutedText);
            if (_planning.IsOpen) Write(font, "Implements", 4 * HudTheme.Gap, TopOf(i) + RowHeight, HudTheme.StrongLine);
        }

        // Over the rows, which can be scrolled up behind the times.
        DrawRect(new Rect2(0, 1, Size.X, RowHeight - 1), HudTheme.Surface with { A = 1 });
        if (_tickText.Count > 200) _tickText.Clear();
        foreach (var (ms, isMidnight) in _ticks)
        {
            if (XAt(ms) < NamesWidth) continue;
            if (!_tickText.TryGetValue(ms, out var text))
                _tickText[ms] = text = isMidnight ? HudText.Date(_simulation.DateAt(ms)) : HudText.Time(_simulation.DateAt(ms));
            Write(font, text, XAt(ms) + HudTheme.Gap, 0, HudTheme.MutedText);
        }
    }

    private void PlaceTicks()
    {
        _ticks.Clear();
        var step = (long)Array.Find(TickSteps, s => s * PxPerMs >= MinTickPx);
        if (step == 0) step = (long)TickSteps[^1];
        var end = StartMs + _spanMs;
        for (var ms = (long)Math.Max(0, Math.Floor(StartMs / step)) * step; ms <= end; ms += step) _ticks.Add((ms, ms % (long)DayMs == 0));
    }

    private void DrawPeriod(ImplementPeriod period, float top, Font font)
    {
        float from = Math.Max(XAt(period.StartMs), 0), to = Math.Min(period.EndMs is { } endMs ? XAt(endMs) - 1 : Size.X, Size.X);
        if (to <= from) return;
        DrawRect(new Rect2(from, top, to - from, ImplementsHeight - BarInset), HudTheme.Implements);
        WriteInside(font, period.Names, from, to, top - BarInset / 2, HudTheme.Text);
    }

    /// <summary>Marks where what is in hand would go.</summary>
    private void DrawSpot(PlanSpot spot, Forecast forecast)
    {
        var entries = forecast.Of(spot.Vehicle.Id);
        double ms = spot.WaitUntilMs ?? (spot.Before is { } step && PlanSpot.TimesOf(step.Id, spot.Vehicle, forecast) is { } times ? times.StartMs : entries.Count > 0 ? entries[^1].EndMs ?? forecast.EndMs : _simulation.NowMs);
        var x = Math.Clamp(XAt(ms), NamesWidth + 1, Size.X - 1);
        var top = TopOf(_simulation.Vehicles.TakeWhile(v => v != spot.Vehicle).Count());
        DrawLine(new Vector2(x, top - RowGap / 2), new Vector2(x, top + RowPx - RowGap / 2), HudTheme.Planned, 3);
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

        if (_planning.IsOpen && _planning.Step is { } selected && entry.Step?.Id == selected) DrawRect(bar, HudTheme.Light, filled: false, 2);
        var name = entry is { Kind: ForecastKind.Work, Step: WorkField work } && HudText.Problem(entry) is null
            ? _simulation.Field(work.Field)!.Pixels.Field.Name
            : HudText.Describe(entry, _simulation);
        WriteInside(font, name, from, to, top, text);
    }

    /// <summary>Underlines a step and the driving for it: solid for a direct order and dashed for a planned one. What is done has no line.</summary>
    private void DrawTiming(ForecastEntry entry, Vehicle vehicle, float top)
    {
        if (entry.Step is not { } step) return;
        var place = 0;
        while (place < vehicle.Steps.Count && vehicle.Steps[place].Id != step.Id) place++;
        if (place == vehicle.Steps.Count) return;
        float from = Math.Max(XAt(entry.StartMs), NamesWidth), to = Math.Min(entry.EndMs is { } endMs ? XAt(endMs) - 1 : Size.X, Size.X);
        if (to <= from) return;
        var timing = OrderMark.Of(vehicle, place);
        var y = top + RowHeight - MarkPx / 2;
        if (timing == OrderTiming.Planned) DrawDashedLine(new Vector2(from, y), new Vector2(to, y), OrderMark.Colour(timing), MarkPx, MarkDashPx);
        else DrawLine(new Vector2(from, y), new Vector2(to, y), OrderMark.Colour(timing), MarkPx);
    }

    /// <summary>A bar that starts behind the vehicles' names keeps its text in sight. Names that don't fit are left out, as a cut-off number would be another field's.</summary>
    private void WriteInside(Font font, string name, float from, float to, float top, Color colour)
    {
        var textFrom = Math.Max(from, NamesWidth) + HudTheme.Gap;
        if (!_nameWidths.TryGetValue(name, out var width)) _nameWidths[name] = width = font.GetStringSize(name, fontSize: FontSize).X;
        if (width <= to - textFrom) Write(font, name, textFrom, top, colour);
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
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } wheel:
                Zoom(1 / ZoomStep, wheel.Position.X);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } wheel:
                Zoom(ZoomStep, wheel.Position.X);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press when press.Position.Y < RowHeight:
                _isPullingTimes = true;
                break;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } when _isPullingTimes:
                _isPullingTimes = false;
                break;
            case InputEventMouseMotion motion when _isPullingTimes:
                Look(_aheadMs - motion.Relative.X / PxPerMs, _downPx);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click when VehicleAt(click.Position) is { } vehicle:
                if (click.Position.X < NamesWidth) _drag.Press(_planning.IsOpen ? new PlanSpot(vehicle, null) : vehicle, click.GlobalPosition);
                // Direct orders aren't part of the plan, so they stay where they are.
                else if (_planning.IsOpen && EntryAt(vehicle, click.Position)?.Step is { } step && vehicle.Steps.Skip(vehicle.DirectCount).Any(s => s.Id == step.Id)) _drag.Press(new PlannedStep(vehicle, step), click.GlobalPosition);
                break;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } click when !_drag.WasDragged && VehicleAt(click.Position) is { } vehicle:
                if (_planning.IsOpen) _planning.Select(vehicle, StepAt(vehicle, click.Position));
                else _windows.Open(vehicle);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } right:
                if (!right.Pressed && _rightPress is { IsDrag: false } && VehicleAt(right.Position) is { } clicked) OpenMenu(clicked, right);
                _rightPress = right.Pressed ? (right.Position, false) : null;
                break;
            case InputEventMouseMotion motion when _rightPress is var (at, isDrag) && (isDrag || at.DistanceTo(motion.Position) >= HudTheme.DragStartPx):
                _rightPress = (at, true);
                Look(_aheadMs - motion.Relative.X / PxPerMs, _downPx - motion.Relative.Y);
                break;
            default:
                return;
        }
        AcceptEvent();
    }

    private void OpenMenu(Vehicle vehicle, InputEventMouseButton click)
    {
        if (!_planning.IsOpen)
        {
            _menu.Open(vehicle, click.GlobalPosition);
            return;
        }
        var step = StepAt(vehicle, click.Position);
        // Shows where the menu adds things.
        _planning.Select(vehicle, step);
        _menu.OpenPlan(vehicle, step, click.GlobalPosition);
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        if (VehicleAt(atPosition) is not { } vehicle || atPosition.X < NamesWidth) return "";
        if (_planning.IsOpen && IsInImplements(atPosition))
        {
            var ms = MsAt(atPosition.X);
            return _periods.ElementAtOrDefault(RowAt(atPosition))?.Find(p => p.StartMs <= ms && !(ms >= p.EndMs))?.Names ?? "";
        }
        if (EntryAt(vehicle, atPosition) is not { } entry) return "";
        return $"{HudText.Describe(entry, _simulation)}\n{HudText.DateTime(_simulation.DateAt(entry.StartMs))} {(entry.EndMs is { } endMs ? $"to {HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(entry.StartMs))}" : "and no end in sight")}";
    }

    /// <summary>The step at a position in a vehicle's row, or null over its name or where there is none.</summary>
    private StepId? StepAt(Vehicle vehicle, Vector2 at) => at.X < NamesWidth ? null : EntryAt(vehicle, at)?.Step?.Id;

    /// <summary>What a vehicle does at the time at a position.</summary>
    private ForecastEntry? EntryAt(Vehicle vehicle, Vector2 at)
    {
        var ms = MsAt(at.X);
        foreach (var entry in _orders.Forecast?.Of(vehicle.Id) ?? [])
            if (entry.StartMs <= ms && !(ms >= entry.EndMs)) return entry;
        return null;
    }

    /// <summary>In the planning view, the time under the pointer stays there.</summary>
    private void Zoom(double factor, float x)
    {
        var ms = MsAt(Math.Max(x, NamesWidth));
        _spanMs = Math.Clamp(_spanMs * factor, MinSpanMs, _maxSpanMs);
        Look(_aheadMs + ms - MsAt(Math.Max(x, NamesWidth)), _downPx);
    }

    /// <summary>Scrolls to the last row at most, and in the planning view ahead to where the forecast ends. Otherwise, now stays in its place.</summary>
    private void Look(double aheadMs, float downPx)
    {
        _aheadMs = _planning.IsOpen ? Math.Clamp(aheadMs, 0, Math.Max(0, _simulation.ForecastMs - _spanMs * (1 - NowShare))) : 0;
        _downPx = Math.Clamp(downPx, 0, Math.Max(0, RowHeight + RowPx * _rows - Size.Y));
        QueueRedraw();
    }

    /// <summary>What something can be dropped on at a screen position: the vehicle whose name it is, or while planning a place in its plan, which is the end over its name.</summary>
    public object? TargetAt(Vector2 screen)
    {
        var at = screen - GlobalPosition;
        if (!GetGlobalRect().HasPoint(screen) || VehicleAt(at) is not { } vehicle) return null;
        if (at.X < NamesWidth) return _planning.IsOpen ? new PlanSpot(vehicle, null) : vehicle;
        if (!_planning.IsOpen || _orders.Forecast is not { } forecast) return null;
        return PlanSpot.At(vehicle, forecast, MsAt(at.X), (_drag.InHand as PlannedStep)?.Step.Id, _simulation.NowMs, SnapPx / PxPerMs);
    }

    private Vehicle? VehicleAt(Vector2 at)
    {
        var row = RowAt(at);
        return row >= 0 && row < _simulation.Vehicles.Count ? _simulation.Vehicles[row] : null;
    }

    private int RowAt(Vector2 at) => at.Y < RowHeight ? -1 : (int)MathF.Floor((at.Y - TopOf(0)) / RowPx);

    private bool IsInImplements(Vector2 at) => at.Y >= TopOf(RowAt(at)) + RowHeight;
}
