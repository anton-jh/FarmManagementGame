using FarmGame.Core.Maps;
using FarmGame.Core.Saves;
using FarmGame.Core.Simulation;

namespace FarmGame.Tests.Saves;

/// <summary>Farms that go through a save file.</summary>
internal static class SaveTestFarms
{
    public static readonly DateTime SavedAt = new(2026, 12, 30, 12, 34, 56, DateTimeKind.Utc);

    public static OpenFarm Open(CheckedMap map, FarmSimulation farm) => new(map, HeightField.Flat(map.Header.WidthPx, map.Header.HeightPx), farm);

    /// <summary>The farm as it comes back from a save. Checks that saving doesn't change it, and that saving what came back gives the same file.</summary>
    public static FarmSimulation Reloaded(CheckedMap map, FarmSimulation farm)
    {
        var folder = Directory.CreateTempSubdirectory("farmgame-tests-");
        try
        {
            string first = Path.Combine(folder.FullName, "first.farm"), second = Path.Combine(folder.FullName, "second.farm");
            var before = farm.StateHash();
            SaveWriter.Write(first, Open(map, farm).Capture(), SavedAt);
            Assert.Equal(before, farm.StateHash());
            var opened = SaveReader.Open(first, farm.Config);
            Assert.Equal(before, opened.Simulation.StateHash());
            SaveWriter.Write(second, opened.Capture(), SavedAt);
            Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
            return opened.Simulation;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
