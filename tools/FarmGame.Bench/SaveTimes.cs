using System.Diagnostics;
using System.Globalization;
using FarmGame.Core.Maps;
using FarmGame.Core.Saves;
using FarmGame.Core.Simulation;

namespace FarmGame.Bench;

/// <summary>How long it takes to save a farm at work and to open it again.</summary>
internal static class SaveTimes
{
    private const int Rounds = 5;

    public static string Measure(MapFile file, FarmSimulation farm, PrototypeConfig config)
    {
        var open = new OpenFarm(CheckedMap.Check(file.Header), MapLoader.LoadHeights(file), farm);
        var path = Path.Combine(Path.GetTempPath(), $"farmgame-bench-{Environment.ProcessId}.farm");
        try
        {
            double captureMs = 0, writeMs = 0, openMs = 0;
            // The first round only gets the code compiled.
            for (var i = 0; i <= Rounds; i++)
            {
                if (i == 1) captureMs = writeMs = openMs = 0;
                var watch = Stopwatch.StartNew();
                var captured = open.Capture();
                captureMs += watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                SaveWriter.Write(path, captured, DateTime.UtcNow);
                writeMs += watch.Elapsed.TotalMilliseconds;
                watch.Restart();
                SaveReader.Open(path, config);
                openMs += watch.Elapsed.TotalMilliseconds;
            }
            return string.Create(CultureInfo.InvariantCulture,
                $"Save with {farm.Vehicles.Count} vehicles: captured in {captureMs / Rounds:0.0} ms, written in {writeMs / Rounds:0} ms, opened in {openMs / Rounds:0} ms, {new FileInfo(path).Length / 1e6:0.0} MB");
        }
        finally
        {
            File.Delete(path);
        }
    }
}
