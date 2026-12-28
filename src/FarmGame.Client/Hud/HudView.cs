using FarmGame.Client.Camera;
using FarmGame.Client.Vehicles;
using FarmGame.Client.Orders;
using FarmGame.Client.Overlays;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Everything drawn over the map, and the keys for it.</summary>
public sealed partial class HudView : CanvasLayer
{
    private readonly GameClock _clock;
    private readonly OverlayChoice _overlay;
    private readonly MapCamera _camera;
    private readonly BottomPanel _bottom;
    private readonly FieldPicking _picking = new();

    public HudView(
        FarmSimulation simulation, PlayerOrders orders, GameClock clock, OverlayChoice overlay, HeightScale heightScale, GroundTiles tiles, MapCamera camera, VehicleView vehicles, MapSurface surface, FieldLayer fields, Vector2? pinnedLens)
    {
        _clock = clock;
        _overlay = overlay;
        _camera = camera;

        var root = new Control { Theme = HudTheme.Create(), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        Windows = new InfoWindows(simulation, orders, _picking, surface.Heights);
        Labels = new VehicleLabels(simulation, vehicles, Windows, orders);
        Pointer = new MapPointer(simulation, fields, overlay, surface, camera, vehicles, Labels, Windows, orders, _picking) { PinnedLens = pinnedLens };
        foreach (var layer in (ReadOnlySpan<Control>)[Pointer, Labels, Windows])
        {
            layer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            root.AddChild(layer);
        }

        // Keeps the legend right above the bottom panel, whatever the panel's height.
        var stack = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        stack.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var legend = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
        legend.AddThemeConstantOverride("margin_right", HudTheme.Gap);
        legend.AddChild(new OverlayWindow(overlay, heightScale));
        stack.AddChild(legend);
        _bottom = new BottomPanel(simulation, clock, overlay, new Timeline(simulation, orders, Windows));
        stack.AddChild(_bottom);
        root.AddChild(stack);

        var top = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        top.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        top.OffsetTop = HudTheme.Gap;
        top.AddChild(new Notice(simulation, orders, _picking));
        root.AddChild(top);

        root.AddChild(new DebugReadout(clock, tiles, camera) { Position = Vector2.One * HudTheme.Gap });
    }

    public InfoWindows Windows { get; }

    public MapPointer Pointer { get; }

    private VehicleLabels Labels { get; }

    /// <summary>Call each frame once the camera and vehicles are in place.</summary>
    public void ShowLabels() => Labels.Show(_camera, _bottom.GlobalPosition.Y);

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode == Key.Space) _clock.TogglePause();
        else if (key.PhysicalKeycode is >= Key.Key1 and <= Key.Key6) _clock.Speed = GameClock.Speeds[(int)(key.PhysicalKeycode - Key.Key0)];
        else if (key.PhysicalKeycode == Key.Tab) _overlay.Shown = (Overlay)(((int)_overlay.Shown + 1) % Enum.GetValues<Overlay>().Length);
        else if (key.PhysicalKeycode != Key.Escape || !(_picking.Stop() || Windows.CloseFront())) return;
        GetViewport().SetInputAsHandled();
    }
}
