using System.Globalization;
using System.IO.Compression;
using System.Text;
using FarmGame.Core.Collections;
using FarmGame.Core.Grain;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Saves;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Saves.SaveTestFarms;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Saves;

public sealed class SaveFileTests : IDisposable
{
    private const long HourMs = 3_600_000;

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("farmgame-tests-");

    public void Dispose() => _folder.Delete(recursive: true);

    private string FilePath => Path.Combine(_folder.FullName, "test.farm");

    /// <summary>A combine at work on the ripe field, with some grain in its tank.</summary>
    private static OpenFarm Working()
    {
        var map = Map();
        var farm = new FarmSimulation(map, LargerConfig);
        Assert.Null(farm.Apply(new AddJob(Combine, new FieldId(4))));
        farm.AdvanceTo(HourMs / 2);
        Assert.True(farm.Vehicles[0].Tank!.Grams > 0);
        return Open(map, farm);
    }

    private OpenFarm Written()
    {
        var farm = Working();
        SaveWriter.Write(FilePath, farm.Capture(), SavedAt);
        return farm;
    }

    private void RefusesToOpen(string reason, PrototypeConfig? config = null) =>
        Assert.StartsWith(reason, Assert.Throws<SaveLoadException>(() => SaveReader.Open(FilePath, config ?? LargerConfig)).Reason);

    /// <summary>Changes a part of the file and leaves the rest as it is.</summary>
    private void Change(string entryName, Func<byte[], byte[]> change)
    {
        using var zip = ZipFile.Open(FilePath, ZipArchiveMode.Update);
        var entry = zip.GetEntry(entryName)!;
        using var old = new MemoryStream();
        using (var stream = entry.Open()) stream.CopyTo(old);
        entry.Delete();
        using var changed = zip.CreateEntry(entryName).Open();
        changed.Write(change(old.ToArray()));
    }

    private static byte[] Replace(byte[] json, string text, string by)
    {
        var old = Encoding.UTF8.GetString(json);
        Assert.Contains(text, old);
        return Encoding.UTF8.GetBytes(old.Replace(text, by));
    }

    [Fact]
    public void A_save_tells_what_it_is()
    {
        var farm = Written();
        var info = SaveReader.ReadInfo(FilePath);
        Assert.Equal(("Test", farm.Simulation.DateAt(HourMs / 2), SavedAt), (info.MapName, info.FarmDate, info.SavedAt));
        Assert.Equal(DateTimeKind.Utc, info.SavedAt.Kind);
    }

    [Fact]
    public void A_save_says_nothing_about_the_computer_and_brings_its_map()
    {
        var map = CheckedMap.Check(Map().Header with
        {
            Definition = Map().Definition with { Image = "../Secret folder/map.png", Heights = new HeightSource("C:\\Users\\someone\\h.bin", 50, -5, 0.01) },
        });
        var metres = Enumerable.Range(0, 14 * 6).Select(i => i / 4f).ToArray();
        var farm = new OpenFarm(map, new HeightField(14, 6, 50, metres), new FarmSimulation(map, LargerConfig));
        SaveWriter.Write(FilePath, farm.Capture(), SavedAt);

        using (var zip = ZipFile.OpenRead(FilePath))
        {
            Assert.Equal(["save.json", "map.json", "heights.r16", "state.json", "ground.bin"], zip.Entries.Select(e => e.FullName));
            foreach (var entry in zip.Entries)
            {
                using var reader = new StreamReader(entry.Open());
                var text = reader.ReadToEnd();
                Assert.DoesNotContain("Secret", text);
                Assert.DoesNotContain("someone", text);
                Assert.DoesNotContain(Environment.UserName, text);
                Assert.Equal(1980, entry.LastWriteTime.Year);
            }
        }
        var opened = SaveReader.Open(FilePath, LargerConfig);
        Assert.Equal(map.Definition with { Image = "map.png", Heights = map.Definition.Heights! with { File = "heights.r16" } }, opened.Map.Definition);
        Assert.Equal(metres.Length, opened.Heights.Metres.Length);
        for (var i = 0; i < metres.Length; i++) Assert.Equal(metres[i], opened.Heights.Metres[i], 0.005);
    }

    [Fact]
    public void Saves_are_the_same_whatever_language_the_computer_is_in()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            var files = new List<byte[]>();
            foreach (var culture in new[] { "en-US", "sv-SE", "ar-SA", "tr-TR" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                var hash = Written().Simulation.StateHash();
                files.Add(File.ReadAllBytes(FilePath));
                Assert.Equal(hash, SaveReader.Open(FilePath, LargerConfig).Simulation.StateHash());
            }
            Assert.All(files, f => Assert.Equal(files[0], f));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData("save.json", "The save is damaged.")]
    [InlineData("map.json", "The map in the save can't be used.")]
    [InlineData("state.json", "The save is damaged.")]
    [InlineData("ground.bin", "The save is damaged.")]
    public void A_changed_part_is_refused(string entry, string reason)
    {
        Written();
        Change(entry, data => [.. data[..^3], (byte)(data[^3] ^ 1), .. data[^2..]]);
        RefusesToOpen(reason);
    }

    [Theory]
    [InlineData("state.json")]
    [InlineData("ground.bin")]
    public void A_longer_or_shorter_part_is_refused(string entry)
    {
        Written();
        Change(entry, data => [.. data, 32]);
        RefusesToOpen("The save is damaged.");
        Written();
        Change(entry, data => data[..^1]);
        RefusesToOpen("The save is damaged.");
    }

    [Fact]
    public void A_file_that_is_cut_off_empty_or_something_else_is_refused()
    {
        Written();
        var whole = File.ReadAllBytes(FilePath);
        foreach (var length in new[] { 0, 1, whole.Length / 2, whole.Length - 1 })
        {
            File.WriteAllBytes(FilePath, whole[..length]);
            RefusesToOpen("The save is damaged.");
            Assert.Throws<SaveLoadException>(() => SaveReader.ReadInfo(FilePath));
        }
        File.WriteAllText(FilePath, "not a save");
        RefusesToOpen("The save is damaged.");
        File.Delete(FilePath);
        RefusesToOpen("The file doesn't exist.");
    }

    [Fact]
    public void Missing_doubled_and_unknown_parts_are_refused()
    {
        Written();
        using (var zip = ZipFile.Open(FilePath, ZipArchiveMode.Update)) zip.CreateEntry("../../evil.txt");
        RefusesToOpen("The save is damaged.");
        Written();
        using (var zip = ZipFile.Open(FilePath, ZipArchiveMode.Update)) zip.CreateEntry("state.json");
        RefusesToOpen("The save is damaged.");
        Written();
        using (var zip = ZipFile.Open(FilePath, ZipArchiveMode.Update)) zip.GetEntry("ground.bin")!.Delete();
        RefusesToOpen("The save is damaged.");
    }

    [Fact]
    public void Another_format_version_is_refused_naming_it()
    {
        Written();
        Change("save.json", _ => """{ "formatVersion": 2, "somethingNew": true }"""u8.ToArray());
        RefusesToOpen("The save is in format version 2; this version of the game reads version 1.");
        Assert.Equal("The save is in format version 2; this version of the game reads version 1.", Assert.Throws<SaveLoadException>(() => SaveReader.ReadInfo(FilePath)).Reason);
    }

    [Fact]
    public void An_impossible_map_size_is_refused()
    {
        foreach (var width in new[] { "0", "-650", "2000000000" })
        {
            Written();
            Change("save.json", data => Replace(data, "\"mapWidthPx\":650", $"\"mapWidthPx\":{width}"));
            RefusesToOpen("The save is damaged.");
        }
    }

    [Fact]
    public void Farms_go_on_by_the_rules_there_are_now()
    {
        Written();
        var faster = LargerConfig with { BlockedAlertMinutes = 1, VehicleTypes = [.. LargerConfig.VehicleTypes.Reverse()], ImplementTypes = [.. LargerConfig.ImplementTypes.Reverse()] };
        var opened = SaveReader.Open(FilePath, faster).Simulation;
        Assert.Same(faster, opened.Config);
        Assert.Equal(["Combine 1", "Combine 2", "Tractor 1", "Tractor 2", "Tractor 3"], opened.Vehicles.Select(v => v.Name));
        opened.AdvanceTo(20 * HourMs);
        Assert.Equal(WaitReason.TankFull, Assert.IsType<Standing>(opened.Vehicles[0].Activity).Reason);
    }

    [Fact]
    public void A_farm_the_rules_have_no_room_for_is_refused_and_says_why()
    {
        Written();
        RefusesToOpen("The farm in the save doesn't work in this version of the game. The game has no vehicle type 'combine'.",
            LargerConfig with { VehicleTypes = LargerConfig.VehicleTypes.Where(t => t.Id != new VehicleTypeId("combine")).ToValueList() });
        RefusesToOpen("The farm in the save doesn't work in this version of the game.",
            LargerConfig with { VehicleTypes = LargerConfig.VehicleTypes.Select(t => t with { Tank = t.Tank is { } tank ? tank with { CapacityKg = 1, CapacityLitres = 1 } : null }).ToValueList() });
    }

    [Fact]
    public void A_save_that_fails_leaves_the_old_one()
    {
        var hash = Written().Simulation.StateHash();
        var later = Working();
        later.Simulation.AdvanceTo(HourMs);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SaveWriter.Write(FilePath, later.Capture(), SavedAt, cancellation: cancelled.Token));
        Assert.Equal([FilePath], Directory.GetFiles(_folder.FullName));
        Assert.Equal(hash, SaveReader.Open(FilePath, LargerConfig).Simulation.StateHash());
    }

    [Fact]
    public void Progress_goes_up_to_the_end()
    {
        var reports = new List<double>();
        SaveWriter.Write(FilePath, Working().Capture(), SavedAt, new Reports(reports));
        Assert.Equal(reports.Order(), reports);
        Assert.Equal(1, reports[^1]);
    }

    private sealed class Reports(List<double> reports) : IProgress<double>
    {
        public void Report(double value) => reports.Add(value);
    }
}
