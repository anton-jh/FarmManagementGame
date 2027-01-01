using FarmGame.Client.Orders;
using FarmGame.Client.Time;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// What every vehicle will do as things stand (07, Forecast), one row each: work as named bars with the pauses marked
/// along their lower edge, drives as thin bars, other waits as empty ones. Time slides past a line that marks now;
/// the mouse wheel changes how much time is shown. A click on the times offers to skip there. In the planning view, a
/// second lane shows what is attached, the player can look further ahead, and steps can be dragged.
/// </summary>
public sealed partial class Timeline : Control
{
    private const float NamesWidth = 170;
    private const float RowHeight = 24;
    private const float ImplementsHeight = 22;
    private const float RowGap = 6;
    private const float BarInset = 3;
    private const float DriveInset = 10;

    /// <summary>Fits below the name on the bar.</summary>
    private const float PauseHeight = 3;

    /// <summary>How far beside a pause the pointer still finds it, as most are narrow.</summary>
    private const float PauseReachPx = 2;
    private const float MinTickPx = 90;
    private const float NowShare = 0.12f;

    /// <summary>How many vehicles are seen at once outside the planning view. Half a row shows that there are more to scroll to.</summary>
    private const float MostRows = 8.5f;
    private const int FontSize = 15;
    private const double ZoomStep = 1.25;
    private const double MinuteMs = 60_000;
    private const double HourMs = 60 * MinuteMs;
    private const double DayMs = 24 * HourMs;
    private const double MinSpanMs = 6 * HourMs;

    /// <summary>Dropping something this close after the last step adds no wait.</summary>
    private const float SnapPx = 40;

    /// <summary>A time to skip to is a round one, in steps at least this wide.</summary>
    private const float MinSkipStepPx = 4;

    private static readonly double[] TickSteps = [HourMs, 3 * HourMs, 6 * HourMs, 12 * HourMs, DayMs, 2 * DayMs, 7 * DayMs, 14 * DayMs];

    private static readonly double[] SkipSteps = [5 * MinuteMs, 15 * MinuteMs, HourMs, 3 * HourMs, 6 * HourMs];

    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly InfoWindows _windows;
    private readonly VehicleMenu _menu;
    private readonly Selection _selection;
    private readonly Planning _planning;
    private readonly OrderDrag _drag;
    private readonly GameClock _clock;
    private readonly double _maxSpanMs;
    private readonly List<(long Ms, bool IsMidnight)> _ticks = [];
    private readonly Dictionary<long, string> _tickText = [];
    private readonly Dictionary<string, float> _nameWidths = [];
    private readonly List<List<ImplementPeriod>> _periods = [];

    /// <summary>The vehicle of each row.</summary>
    private List<Vehicle> _vehicles = [];
    private double _spanMs = 2 * DayMs;

    /// <summary>How far ahead and down it is scrolled.</summary>
    private double _aheadMs;
    private float _downPx;

    /// <summary>Where the right button was pressed, until it is let go, and whether that has become a drag.</summary>
    private (Vector2 At, bool IsDrag)? _rightPress;

    /// <summary>Where the times were pressed with the left button, until it is let go, and whether that has become a drag, which pulls them along.</summary>
    private (Vector2 At, bool IsDrag)? _timesPress;

    /// <summary>Whether the left button was pressed for the second time of a double click.</summary>
    private bool _isDoubleClick;
    private PlanSpot? _drawnSpot;
    private long? _drawnSkipMs;
    private long _drawnMs = -1;
    private Vehicle? _drawnSelected;
    private Vehicle? _drawnHovered;
    private Forecast? _drawnForecast;

    public Timeline(FarmSimulation simulation, PlayerOrders orders, InfoWindows windows, Selection selection, VehicleMenu menu, OrderDrag drag, Planning planning, GameClock clock)
    {
        _simulation = simulation;
        _orders = orders;
        _windows = windows;
        _selection = selection;
        _menu = menu;
        _drag = drag;
        _planning = planning;
        _clock = clock;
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

    /// <summary>The vehicle whose row the pointer is over. An open menu is a window with the focus.</summary>
    private Vehicle? Hovered => Window.GetFocusedWindow() == GetWindow() && GetViewport().GuiGetHoveredControl() == this ? VehicleAt(GetLocalMousePosition()) : null;

    /// <summary>The time that a click on the times would offer to skip to.</summary>
    private long? HoveredSkipMs => Window.GetFocusedWindow() == GetWindow() && GetViewport().GuiGetHoveredControl() == this ? SkipMsAt(GetLocalMousePosition()) : null;

    private float XAt(double ms) => NamesWidth + (float)((ms - StartMs) * PxPerMs);

    private double MsAt(float x) => StartMs + (x - NamesWidth) / PxPerMs;

    /// <summary>A row for every vehicle on the farm.</summary>
    private void MakeRows()
    {
        _vehicles = MachineOrder.Vehicles(_simulation);
        _periods.Clear();
        _drawnForecast = null;
        CustomMinimumSize = new Vector2(0, RowHeight * (Math.Min(_vehicles.Count, MostRows) + 1) + BarInset);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_vehicles.Count != _simulation.Vehicles.Count) MakeRows();
        // Less than half a pixel can't be seen.
        var hasMoved = _simulation.NowMs != _drawnMs && (_drawnMs < 0 || (_simulation.NowMs - _drawnMs) * PxPerMs >= 0.5);
        if (!hasMoved && _drawnSelected == _selection.Vehicle && _drawnHovered == Hovered && _drawnForecast == _orders.Forecast && _drawnSpot == _drag.Target as PlanSpot && _drawnSkipMs == HoveredSkipMs) return;
        QueueRedraw();
    }

    public override void _Draw()
    {
        _drawnMs = _simulation.NowMs;
        _drawnSelected = _selection.Vehicle;
        _drawnHovered = Hovered;
        _drawnSpot = _drag.Target as PlanSpot;
        _drawnSkipMs = HoveredSkipMs;
        if (_drawnForecast != _orders.Forecast)
        {
            _drawnForecast = _orders.Forecast;
            _periods.Clear();
            if (_drawnForecast is not null) _periods.AddRange(_vehicles.Select(v => ImplementPeriod.Of(v.Id, _drawnForecast)));
        }
        var font = GetThemeDefaultFont();
        DrawLine(Vector2.Zero, new Vector2(Size.X, 0), HudTheme.Line);
        PlaceTicks();
        DrawHovered(Size.X);
        foreach (var (ms, isMidnight) in _ticks) DrawLine(new Vector2(XAt(ms), 0), new Vector2(XAt(ms), Size.Y), isMidnight ? HudTheme.StrongLine : HudTheme.Line);

        for (var i = 0; i < _vehicles.Count; i++)
        {
            var vehicle = _vehicles[i];
            var top = TopOf(i);
            if (_planning.IsOpen) DrawLine(new Vector2(0, top - RowGap / 2), new Vector2(Size.X, top - RowGap / 2), HudTheme.Line);
            if (_drawnForecast is null) continue;
            foreach (var entry in _drawnForecast.Of(vehicle.Id))
            {
                if (XAt(entry.StartMs) > Size.X) break;
                DrawEntry(entry, top, font);
            }
            if (_planning.IsOpen && i < _periods.Count)
                foreach (var period in _periods[i]) DrawPeriod(period, top + RowHeight, font);
        }

        var now = XAt(_simulation.NowMs);
        DrawLine(new Vector2(now, 0), new Vector2(now, Size.Y), HudTheme.Light, 2);

        if (_drawnSkipMs is { } skipMs) DrawLine(new Vector2(XAt(skipMs), 0), new Vector2(XAt(skipMs), Size.Y), HudTheme.MutedText);
        if (_drawnSpot is { } spot && _drawnForecast is not null) DrawSpot(spot, _drawnForecast);

        // Over the bars, which run out of sight behind the names.
        DrawRect(new Rect2(0, 1, NamesWidth, Size.Y), HudTheme.Surface with { A = 1 });
        DrawHovered(NamesWidth);
        for (var i = 0; i < _vehicles.Count; i++)
        {
            var vehicle = _vehicles[i];
            Write(font, vehicle.Name, 2 * HudTheme.Gap, TopOf(i), vehicle == _drawnSelected ? HudTheme.Text : HudTheme.MutedText);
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

    /// <summary>Marks the row under the pointer, with all its lanes, from the left edge on.</summary>
    private void DrawHovered(float width)
    {
        if (_drawnHovered is not { } hovered) return;
        DrawRect(new Rect2(0, TopOf(_vehicles.IndexOf(hovered)) - (_planning.IsOpen ? RowGap / 2 : 0), width, RowPx), HudTheme.HoveredRow);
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
        var top = TopOf(_vehicles.IndexOf(spot.Vehicle));
        DrawLine(new Vector2(x, top - RowGap / 2), new Vector2(x, top + RowPx - RowGap / 2), HudTheme.Later, 3);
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
            foreach (var pause in entry.Pauses)
            {
                if (XAt(pause.StartMs) > to) break;
                DrawPause(pause, bar);
            }
            if (entry.Warning is not null) DrawRect(bar, HudTheme.Alert, filled: false);
        }

        if (_planning.IsOpen && _planning.Step is { } selected && entry.Step?.Id == selected) DrawRect(bar, HudTheme.Light, filled: false, 2);
        var name = entry is { Kind: ForecastKind.Work, Step: WorkField work } && HudText.Problem(entry) is null
            ? _simulation.Field(work.Field)!.Pixels.Field.Name
            : HudText.Describe(entry, _simulation);
        WriteInside(font, name, from, to, top, text);
    }

    /// <summary>Marks a pause as a notch in the lower edge of the work's bar: empty for a wait, filled for a drive, emptying or a wait that needs the player.</summary>
    private void DrawPause(ForecastEntry pause, Rect2 bar)
    {
        var (from, to) = PauseSpan(pause);
        (from, to) = (Math.Max(from, bar.Position.X), Math.Min(to, bar.End.X));
        if (to <= from) return;
        var notch = new Rect2(from, bar.End.Y - PauseHeight, to - from, PauseHeight);
        DrawRect(notch, HudTheme.Surface with { A = 1 });
        Color? fill = pause.Kind switch
        {
            ForecastKind.Empty => HudTheme.Light,
            ForecastKind.Drive => HudTheme.Drive,
            _ => HudText.Problem(pause) is not null ? HudTheme.Alert : null,
        };
        if (fill is { } colour) DrawRect(notch.GrowSide(Side.Top, -1), colour);
    }

    /// <summary>Where a pause is drawn. It is never too narrow to see.</summary>
    private (float From, float To) PauseSpan(ForecastEntry pause)
    {
        var from = XAt(pause.StartMs);
        return (from, pause.EndMs is { } endMs ? Math.Max(XAt(endMs), from + 1) : Size.X);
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
                _timesPress = (press.Position, false);
                break;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } release when _timesPress is var (_, wasDrag):
                _timesPress = null;
                if (!wasDrag) OfferSkip(release);
                break;
            case InputEventMouseMotion motion when _timesPress is var (pressedAt, isPulling) && (isPulling || pressedAt.DistanceTo(motion.Position) >= HudTheme.DragStartPx):
                _timesPress = (pressedAt, true);
                Look(_aheadMs - motion.Relative.X / PxPerMs, _downPx);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click when VehicleAt(click.Position) is { } vehicle:
                _isDoubleClick = click.DoubleClick;
                if (click.Position.X < NamesWidth) _drag.Press(_planning.IsOpen ? new PlanSpot(vehicle, null) : vehicle, click.GlobalPosition);
                else if (_planning.IsOpen && EntryAt(vehicle, click.Position)?.Step is { } step && vehicle.Steps.Any(s => s.Id == step.Id)) _drag.Press(new PlannedStep(vehicle, step), click.GlobalPosition);
                break;
            case InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } click when !_drag.WasDragged && VehicleAt(click.Position) is { } vehicle:
                _planning.Select(vehicle, _planning.IsOpen ? StepAt(vehicle, click.Position) : null);
                if (!_planning.IsOpen && _isDoubleClick) _windows.Open(vehicle);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } right:
                if (!right.Pressed && _rightPress is { IsDrag: false })
                {
                    if (VehicleAt(right.Position) is { } clicked) OpenMenu(clicked, right);
                    else OfferSkip(right);
                }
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

    /// <summary>The time at a place in the row of times, rounded, or null elsewhere and for what is over.</summary>
    private long? SkipMsAt(Vector2 at)
    {
        if (at.Y < 0 || at.Y >= RowHeight || at.X < NamesWidth) return null;
        var step = Array.Find(SkipSteps, s => s * PxPerMs >= MinSkipStepPx);
        if (step == 0) step = SkipSteps[^1];
        var ms = (long)(Math.Round(MsAt(at.X) / step) * step);
        return ms > _simulation.NowMs ? ms : null;
    }

    /// <summary>Opens a menu to confirm a skip to the time that was clicked, or to change it first.</summary>
    private void OfferSkip(InputEventMouseButton click)
    {
        if (SkipMsAt(click.Position) is not { } ms) return;
        HudMenu.Open(this, click.GlobalPosition,
        [
            new HudMenuItem($"Skip to {HudText.DateTime(_simulation.DateAt(ms))}", () =>
            {
                // The time may be over by now.
                if (!_clock.StartSkip(ms)) ChooseTime();
            }),
            new HudMenuItem("Choose another time…", ChooseTime),
        ]);

        void ChooseTime() => SkipDialog.Open(this, _simulation, _clock, ms);
    }

    public override string _GetTooltip(Vector2 atPosition)
    {
        if (SkipMsAt(atPosition) is { } skipMs) return $"Click to skip to {HudText.DateTime(_simulation.DateAt(skipMs))}";
        if (VehicleAt(atPosition) is not { } vehicle || atPosition.X < NamesWidth) return "";
        if (_planning.IsOpen && IsInImplements(atPosition))
        {
            var ms = MsAt(atPosition.X);
            return _periods.ElementAtOrDefault(RowAt(atPosition))?.Find(p => p.StartMs <= ms && !(ms >= p.EndMs))?.Names ?? "";
        }
        if (EntryAt(vehicle, atPosition) is not { } entry) return "";
        return PauseAt(entry, atPosition.X) is { } pause ? $"{WithTimes(pause)}\n\n{WithTimes(entry)}" : WithTimes(entry);
    }

    private string WithTimes(ForecastEntry entry) =>
        $"{HudText.Describe(entry, _simulation)}\n{HudText.DateTime(_simulation.DateAt(entry.StartMs))} {(entry.EndMs is { } endMs ? $"to {HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(entry.StartMs))}" : "and no end in sight")}";

    /// <summary>The pause in an entry that is drawn closest to a position, or null if there is none within reach.</summary>
    private ForecastEntry? PauseAt(ForecastEntry entry, float x)
    {
        return entry.Pauses.Where(p => DistanceTo(p) <= PauseReachPx).MinBy(DistanceTo);

        float DistanceTo(ForecastEntry pause)
        {
            var (from, to) = PauseSpan(pause);
            return Math.Max(0, Math.Max(from - x, x - to));
        }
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
        _downPx = Math.Clamp(downPx, 0, Math.Max(0, RowHeight + RowPx * _vehicles.Count - Size.Y));
        QueueRedraw();
    }

    /// <summary>What something can be dropped on at a screen position: the vehicle whose name it is, or while planning a place in its queue, which is the end over its name.</summary>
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
        return row >= 0 && row < _vehicles.Count ? _vehicles[row] : null;
    }

    private int RowAt(Vector2 at) => at.Y < RowHeight ? -1 : (int)MathF.Floor((at.Y - TopOf(0)) / RowPx);

    private bool IsInImplements(Vector2 at) => at.Y >= TopOf(RowAt(at)) + RowHeight;
}
