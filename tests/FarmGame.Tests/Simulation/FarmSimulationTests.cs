using FarmGame.Core.Collections;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Simulation;

public sealed class FarmSimulationTests
{
    private const long HourMs = 3_600_000;

    private static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "prototype-farm.json");

    internal static PrototypeConfig Config => PrototypeConfig.Parse(File.ReadAllText(ConfigPath), "prototype-farm.json");

    /// <summary>Four 3 ha fields along a road from the farmyard.</summary>
    internal static CheckedMap Map()
    {
        var definition = new MapDefinition
        {
            Name = "Test",
            Image = "map.png",
            MetresPerPixel = 1,
            Fields = Enumerable.Range(0, 4).Select(i => Field(i + 1, $"Field {i + 1}", Rect(10 + i * 160, 20, 160 + i * 160, 220))).ToValueList(),
            RoadNodes = ValueList.Of(Node(1, 5, 20), Node(2, 640, 20)),
            RoadSegments = ValueList.Of(Segment(1, 1, 2)),
            Farmyards = ValueList.Of(Farmyard(1, "Yard", 1)),
        };
        var map = Check(definition, 650, 240);
        Assert.Empty(map.Problems);
        return map;
    }

    [Fact]
    public void The_result_doesnt_depend_on_the_steps_taken()
    {
        var map = Map();
        const long end = 400 * HourMs;

        var once = new FarmSimulation(map, Config);
        once.AdvanceTo(end);

        // About a frame at 3,600×, at 86,400× and at random speeds.
        foreach (var step in new Func<Random, long>[] { _ => 60_000, _ => 1_440_000, r => r.NextInt64(1, 5 * HourMs) })
        {
            var random = new Random(1);
            var stepped = new FarmSimulation(map, Config);
            while (stepped.NowMs < end) stepped.AdvanceTo(Math.Min(end, stepped.NowMs + step(random)));
            Assert.Equal(once.StateHash(), stepped.StateHash());
        }
    }

    [Theory]
    [InlineData(1, 0x100ed284d610b031UL)]
    [InlineData(4, 0xa4110f4ab2a2ab65UL)]
    [InlineData(1204, 0x6b777a2f962631b5UL)]
    [InlineData(3000, 0xfb9fa044145ae1a5UL)]
    public void The_farm_reaches_a_known_state(int hours, ulong ground)
    {
        var simulation = new FarmSimulation(Map(), Config);
        simulation.AdvanceTo(hours * HourMs);
        Assert.Equal(ground, simulation.Ground.StateHash());
    }

    [Fact]
    public void Real_time_frames_give_the_same_result_as_one_step()
    {
        var map = Map();
        const long start = 2 * HourMs, end = start + 120_000;
        var once = new FarmSimulation(map, Config);
        once.AdvanceTo(end);

        var frames = new FarmSimulation(map, Config);
        frames.AdvanceTo(start);
        while (frames.NowMs < end) frames.AdvanceTo(Math.Min(end, frames.NowMs + 16));

        Assert.Equal(once.StateHash(), frames.StateHash());
    }

    [Fact]
    public void Looking_at_the_machines_changes_nothing()
    {
        var simulation = new FarmSimulation(Map(), Config);
        simulation.AdvanceTo(HourMs);
        var before = simulation.StateHash();
        foreach (var machine in simulation.Machines)
        {
            _ = machine.PoseAt(simulation.NowMs);
            foreach (var job in machine.Jobs) _ = job.WorkedShareAt(simulation.NowMs);
        }
        Assert.Equal(before, simulation.StateHash());
    }

    [Fact]
    public void Ground_outside_fields_stays_unfarmed_and_fields_never_become_unfarmed()
    {
        var map = Map();
        var simulation = new FarmSimulation(map, Config);
        for (var day = 1; day <= 60; day += 7)
        {
            simulation.AdvanceTo(day * 24 * HourMs);
            for (var y = 0; y < 240; y++)
            for (var x = 0; x < 650; x++)
                Assert.Equal(map.Fields.FieldAt(x, y) is null, simulation.Ground[x, y] == GroundCover.Unfarmed);
        }
    }

    [Fact]
    public void Counting_covers_finds_every_pixel_of_the_field_once()
    {
        var simulation = new FarmSimulation(Map(), Config);
        simulation.AdvanceTo(HourMs);
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        foreach (var field in simulation.WorkedFields)
        {
            simulation.Ground.CountCovers(field.Pixels.Pixels, counts);
            Assert.Equal(field.Pixels.Pixels.PixelCount, counts.Sum());
            Assert.Equal(0, counts[(int)GroundCover.Unfarmed]);
            Assert.True(counts.Count(c => c > 0) is 1 or 2);
        }
    }

    [Fact]
    public void A_fields_height_range_covers_its_own_pixels_only()
    {
        // Rises by 1 m per pixel to the right.
        var heights = new HeightField(66, 66, 10, Enumerable.Range(0, 66 * 66).Select(i => i % 66 * 10f).ToArray());
        var (low, high) = Map().Fields.Fields[1].HeightRangeMetres(heights);
        Assert.Equal(170.5f, low, 3);
        Assert.Equal(319.5f, high, 3);
    }

    [Fact]
    public void A_tiles_revision_goes_up_when_a_pixel_in_it_changes_and_not_when_nothing_is_written()
    {
        var simulation = new FarmSimulation(Map(), Config);
        var ground = simulation.Ground;
        var cells = ground.Cells.ToArray();
        var revisions = Revisions(ground);

        simulation.AdvanceTo(1);
        Assert.Equal(revisions, Revisions(ground));

        simulation.AdvanceTo(HourMs / 6);
        var after = Revisions(ground);
        var changed = Enumerable.Range(0, cells.Length).Where(i => cells[i] != ground.Cells[i])
            .Select(i => i / ground.WidthPx / GroundLayer.TileSizePx * ground.TileColumns + i % ground.WidthPx / GroundLayer.TileSizePx).ToHashSet();
        Assert.NotEmpty(changed);
        Assert.All(changed, tile => Assert.True(after[tile] > revisions[tile]));
    }

    private static int[] Revisions(GroundLayer ground) =>
        Enumerable.Range(0, ground.TileColumns * ground.TileRows).Select(i => ground.TileRevision(i % ground.TileColumns, i / ground.TileColumns)).ToArray();

    [Theory]
    [InlineData("\"speedKmPerHour\": 6", "\"speedKmPerHour\": 0", "farm.json: 'combine' must have a positive 'speedKmPerHour', got 0.")]
    [InlineData("\"work\", \"implement\": \"drill\"", "\"work\", \"implement\": \"plough\"", "farm.json: 'cycle' uses an implement that doesn't exist: 'plough'.")]
    [InlineData("\"Combine 1\", \"implement\": \"combine\"", "\"Combine 1\", \"implement\": \"plough\"", "farm.json: 'Combine 1' uses an implement that doesn't exist: 'plough'.")]
    [InlineData("\"Tractor 3\", \"implement\": \"drill\"", "\"Tractor 3\", \"implement\": \"cultivator\"", "farm.json: 'cycle' uses 'drill', but no machine has it.")]
    [InlineData("\"Combine 2\"", "\"Combine 1\"", "farm.json: there are two machines called 'Combine 1'.")]
    [InlineData("\"planAheadDays\": 60", "\"planAheadDays\": -1", "farm.json: 'planAheadDays' must be from 0 to 3650, got -1.")]
    [InlineData("\"hours\": 240", "\"hours\": -1", "farm.json: 'cycle' has a step with 'hours' -1; it must be positive.")]
    public void A_bad_config_is_refused_naming_the_file_and_value(string good, string bad, string message)
    {
        var json = File.ReadAllText(ConfigPath);
        Assert.Contains(good, json);
        Assert.Equal(message, Assert.Throws<InvalidDataException>(() => PrototypeConfig.Parse(json.Replace(good, bad), "farm.json")).Message);
    }
}
