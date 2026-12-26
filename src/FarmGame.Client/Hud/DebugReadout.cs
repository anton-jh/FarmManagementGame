using System.Globalization;
using FarmGame.Client.Camera;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Frame and simulation timing, always shown during development.</summary>
public sealed partial class DebugReadout : PanelContainer
{
    private const double RefreshSeconds = 0.5;

    private readonly GameClock _clock;
    private readonly GroundTiles _tiles;
    private readonly MapCamera _camera;
    private readonly Label _text = new() { ThemeTypeVariation = HudTheme.Muted };
    private double _elapsed;
    private double _longestFrame;
    private double _longestAdvanceMs;
    private int _frames;
    private int _tilesSent;

    public DebugReadout(GameClock clock, GroundTiles tiles, MapCamera camera)
    {
        _clock = clock;
        _tiles = tiles;
        _camera = camera;
        ThemeTypeVariation = HudTheme.Readout;
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_text);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        _frames++;
        _tilesSent += _tiles.SentLastUpdate;
        _longestFrame = Math.Max(_longestFrame, delta);
        _longestAdvanceMs = Math.Max(_longestAdvanceMs, _clock.LastAdvanceMs);
        if (_elapsed < RefreshSeconds) return;

        _text.Text = string.Create(CultureInfo.InvariantCulture, $"""
            {_frames / _elapsed:0} FPS
            Frame {_elapsed * 1000 / _frames:0.0} ms, longest {_longestFrame * 1000:0.0} ms
            Simulation, longest {_longestAdvanceMs:0.00} ms{(_clock.IsBehind ? ", behind" : "")}
            Ground tiles sent {_tilesSent / _elapsed:0} per s
            Draw calls {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}
            Triangles {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1000.0:#,0} k
            View {_camera.ViewHeightMetres:0} m high
            """);
        (_elapsed, _longestFrame, _longestAdvanceMs, _frames, _tilesSent) = (0, 0, 0, 0, 0);
    }
}
