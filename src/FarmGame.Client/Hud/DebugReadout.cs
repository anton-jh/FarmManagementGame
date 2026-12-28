using FarmGame.Client.Camera;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using Godot;
using static System.FormattableString;

namespace FarmGame.Client.Hud;

/// <summary>Frame and simulation timing, always shown during development.</summary>
public sealed partial class DebugReadout : PanelContainer
{
    private const double RefreshSeconds = 0.5;

    /// <summary>Room for the longest usual value, so that windows placed beside the readout stay clear of it.</summary>
    private const float ValueWidthPx = 170;

    private static readonly string[] Names = ["Frames", "Frame", "Simulation", "Ground tiles sent", "Draw calls", "Triangles", "View height"];

    private readonly GameClock _clock;
    private readonly GroundTiles _tiles;
    private readonly MapCamera _camera;
    private readonly Label _values = new() { ThemeTypeVariation = HudTheme.Muted, CustomMinimumSize = new Vector2(ValueWidthPx, 0) };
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
        var columns = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        columns.AddChild(new Label { Text = string.Join('\n', Names), ThemeTypeVariation = HudTheme.Muted });
        columns.AddChild(_values);
        AddChild(columns);
        // As high as it will be once something is measured.
        ShowValues(Names.Select(_ => "…"));
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        _frames++;
        _tilesSent += _tiles.SentLastUpdate;
        _longestFrame = Math.Max(_longestFrame, delta);
        _longestAdvanceMs = Math.Max(_longestAdvanceMs, _clock.LastAdvanceMs);
        if (_elapsed < RefreshSeconds) return;

        var triangles = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
        ShowValues(
        [
            Invariant($"{_frames / _elapsed:0} per s"),
            Invariant($"{_elapsed * 1000 / _frames:0.0} ms, longest {_longestFrame * 1000:0.0} ms"),
            Invariant($"longest {_longestAdvanceMs:0.00} ms{(_clock.IsBehind ? ", behind" : "")}"),
            Invariant($"{_tilesSent / _elapsed:0} per s"),
            Invariant($"{RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}"),
            Invariant($"{triangles / 1000.0:#,0} k"),
            Invariant($"{_camera.ViewHeightMetres:0} m"),
        ]);
        (_elapsed, _longestFrame, _longestAdvanceMs, _frames, _tilesSent) = (0, 0, 0, 0, 0);
    }

    /// <param name="values">One for each name.</param>
    private void ShowValues(IEnumerable<string> values) => _values.Text = string.Join('\n', values);
}
