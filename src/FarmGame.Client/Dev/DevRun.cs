using System.Globalization;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using Godot;

namespace FarmGame.Client.Dev;

/// <summary>Takes the picture or measures the frames the development options ask for, then quits.</summary>
public sealed partial class DevRun(DevOptions options, GameClock clock, GroundTiles tiles) : Node
{
    /// <summary>Frames left out at the start, while shaders compile.</summary>
    private const int SettleFrames = 90;

    private readonly DevInput _input = new(options.Input ?? "");
    private readonly List<double> _frameMs = [];
    private readonly List<double> _simulationMs = [];
    private int _frame;
    private int _tilesSent;
    private int _behind;
    private double _elapsed;

    public override void _Ready()
    {
        if (options.BenchmarkSeconds > 0) DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
    }

    /// <summary>Call at the end of each frame.</summary>
    public void FrameDone(double delta)
    {
        if (!_input.IsDone)
        {
            _input.Update();
            return;
        }
        if (++_frame <= SettleFrames) return;
        if (options.BenchmarkSeconds > 0)
        {
            _frameMs.Add(delta * 1000);
            _simulationMs.Add(clock.LastAdvanceMs);
            _tilesSent += tiles.SentLastUpdate;
            if (clock.IsBehind) _behind++;
            _elapsed += delta;
            if (_elapsed < options.BenchmarkSeconds) return;
            Report();
        }
        if (options.CapturePath is { } path)
        {
            var error = GetViewport().GetTexture().GetImage().SavePng(path);
            if (error != Error.Ok) GD.PushError($"Saving '{path}' failed: {error}.");
        }
        GetTree().Quit();
    }

    private void Report()
    {
        _frameMs.Sort();
        _simulationMs.Sort();
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"BENCHMARK view={options.ViewHeightMetres} overlay={options.Overlay} speed={clock.CurrentSpeed} frames={_frameMs.Count} frame ms median={_frameMs[_frameMs.Count / 2]:0.00} p99={_frameMs[(int)(_frameMs.Count * 0.99)]:0.00} max={_frameMs[^1]:0.00} | simulation ms median={_simulationMs[_simulationMs.Count / 2]:0.00} p99={_simulationMs[(int)(_simulationMs.Count * 0.99)]:0.00} behind={_behind} | tiles/frame={(double)_tilesSent / _frameMs.Count:0.0} | triangles={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}"));
    }
}
