using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Simulation;

public sealed class FarmSimulationTests
{
    private const long HourMs = 3_600_000;

    internal static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "prototype-farm.json");

    internal static PrototypeConfig ShippedConfig => PrototypeConfig.Parse(File.ReadAllText(ConfigPath), "prototype-farm.json");

    /// <summary>The shipped config with two combines, three tractors and enough implements for them.</summary>
    internal static PrototypeConfig LargerConfig => ShippedConfig with
    {
        Start = new FarmStart(
            [.. Enumerable.Repeat(new StartVehicle(new("combine"), [new StartAttached(new("header"), MountPoint.Header)]), 2), .. Enumerable.Repeat(new StartVehicle(new("tractor")), 3)],
            [new("cultivator"), new("cultivator"), new("drill"), new("harrow"), new("frontCultivator"), new("trailer"), new("trailer")]),
    };

    /// <summary>The larger config with tanks that never fill, for tests that aren't about grain.</summary>
    internal static PrototypeConfig Config => LargerConfig with
    {
        VehicleTypes = ShippedConfig.VehicleTypes.Select(v => v with { Tank = v.Tank is { } tank ? tank with { CapacityLitres = 1e9, CapacityKg = 1e9 } : null }).ToValueList(),
    };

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
            Farmyards = ValueList.Of(Farmyard(1, "Yard", 1, 5, 20)),
        };
        var map = Check(definition, 650, 240);
        Assert.Empty(map.Problems);
        return map;
    }

    internal static readonly VehicleId Combine = new(1), Combine2 = new(2), Cultivator = new(3), Cultivator2 = new(4), Drill = new(5);

    /// <summary>What the tests attach to the tractor of the same name.</summary>
    internal static readonly ImplementId CultivatorImplement = new("cultivator-1"), Cultivator2Implement = new("cultivator-2"), DrillImplement = new("drill-1"),
        Harrow = new("harrow-1"), FrontCultivator = new("frontCultivator-1"), Header1 = new("header-1"), Header2 = new("header-2");

    internal static readonly MountPlace Hitch = new(MountPoint.Hitch), Rear = new(MountPoint.RearThreePoint), Front = new(MountPoint.FrontThreePoint),
        Header = new(MountPoint.Header),
        OnHarrow = new(MountPoint.RearThreePoint, Harrow);

    /// <summary>
    /// A game where every kind of command is used, some while the vehicle is driving or working. The fields start
    /// cultivated (1), drilled (2), as a young crop (3) and ripe (4).
    /// </summary>
    private static readonly (long AtMs, Command Command)[] Game =
    [
        (0, new AddJob(Combine, new FieldId(4))),
        (0, new JoinJob(Combine2, new FieldId(4), new JobId(1))),
        (0, new AddAttachImplement(Cultivator, CultivatorImplement, Hitch)),
        (0, new AddJob(Cultivator, new FieldId(4))),
        (0, new AddJob(Cultivator, new FieldId(1))),
        (0, new AddAttachImplement(Drill, DrillImplement, Rear)),
        (0, new AddJob(Drill, new FieldId(4))),
        (20_123, new AddJob(Drill, new FieldId(1))),
        (45_678, new MoveStep(Drill, new StepId(8), 0)),
        (1_000_777, new RemoveStep(Combine, new StepId(1))),
        (HourMs, new AddDriveToFarmyard(Combine)),
        (2 * HourMs, new AddJob(Combine, new FieldId(3))),
        (3 * HourMs, new AddDetachImplement(Drill, DrillImplement)),
        (3 * HourMs, new AddAttachImplement(Cultivator2, Harrow, Rear)),
        (3 * HourMs, new AddAttachImplement(Cultivator2, DrillImplement, OnHarrow)),
        (3 * HourMs, new AddJob(Cultivator2, new FieldId(3))),
        (3 * HourMs, new AddJob(Cultivator2, new FieldId(2))),
        (3 * HourMs, new MoveJob(new FieldId(3), new JobId(7), 0)),
        (3 * HourMs + 600_123, new SwitchImplement(Cultivator2, new StepId(14), DrillImplement, false)),
        (3 * HourMs + 1_234_567, new RemoveJob(new FieldId(3), new JobId(7))),
    ];

    private static FarmSimulation Play(CheckedMap map, long endMs, Func<long> step)
    {
        var simulation = new FarmSimulation(map, Config);
        foreach (var (atMs, command) in Game.Append((endMs, null!)))
        {
            while (simulation.NowMs < Math.Min(atMs, endMs)) simulation.AdvanceTo(Math.Min(Math.Min(atMs, endMs), simulation.NowMs + step()));
            if (atMs < endMs) Assert.Null(simulation.Apply(command));
        }
        return simulation;
    }

    [Fact]
    public void The_result_doesnt_depend_on_the_steps_taken()
    {
        var map = Map();
        const long end = 1300 * HourMs;
        var once = Play(map, end, () => end).StateHash();

        // About a frame at 3,600×, at 86,400× and at random speeds.
        var random = new Random(1);
        foreach (var step in new Func<long>[] { () => 60_000, () => 1_440_000, () => random.NextInt64(1, 5 * HourMs) })
            Assert.Equal(once, Play(map, end, step).StateHash());
    }

    [Theory]
    [InlineData(100_000)]
    [InlineData(1_100_000)]
    [InlineData(3 * HourMs + 50_000)]
    public void Real_time_frames_give_the_same_result_as_one_step(long end)
    {
        var map = Map();
        Assert.Equal(Play(map, end, () => end).StateHash(), Play(map, end, () => 16).StateHash());
    }

    [Fact]
    public void Applying_the_logged_commands_again_plays_the_same_game()
    {
        var map = Map();
        const long end = 30 * HourMs;
        var played = Play(map, end, () => 60_000);
        Assert.Equal(Game.Length, played.Commands.Count);

        var replayed = new FarmSimulation(map, Config);
        foreach (var (atMs, command) in played.Commands)
        {
            replayed.AdvanceTo(atMs);
            Assert.Null(replayed.Apply(command));
        }
        replayed.AdvanceTo(end);
        Assert.Equal(played.StateHash(), replayed.StateHash());
    }

    [Theory]
    [InlineData(30_000)]
    [InlineData(1_500_000)]
    [InlineData(4 * HourMs)]
    public void A_copy_and_a_reloaded_save_go_on_just_like_the_original_and_dont_touch_it(long atMs)
    {
        var original = Play(Map(), atMs, () => 60_000);
        var before = original.StateHash();
        var copy = original.Copy();
        var reloaded = SaveTestFarms.Reloaded(Map(), original);
        Assert.Equal(before, copy.StateHash());
        copy.AdvanceTo(300 * HourMs);
        Assert.Equal(before, original.StateHash());
        original.AdvanceTo(300 * HourMs);
        Assert.Equal(original.StateHash(), copy.StateHash());
        reloaded.AdvanceTo(300 * HourMs);
        Assert.Equal(original.StateHash(), reloaded.StateHash());
    }

    [Fact]
    public void Looking_at_the_farm_changes_nothing()
    {
        var simulation = Play(Map(), HourMs / 2, () => 60_000);
        var before = simulation.StateHash();
        foreach (var vehicle in simulation.Vehicles) _ = vehicle.PoseAt(simulation.NowMs);
        foreach (var field in simulation.Fields) _ = field.Jobs.FirstOrDefault()?.WorkedShareAt(simulation.NowMs);
        Forecast.Run(simulation.Copy());
        Assert.Equal(before, simulation.StateHash());
    }

    [Fact]
    public void Ground_outside_fields_stays_unfarmed_and_fields_never_become_unfarmed()
    {
        var map = Map();
        foreach (var hours in new[] { 0, 5, 400, 1300 })
        {
            var simulation = Play(map, hours * HourMs, () => 60 * HourMs);
            for (var y = 0; y < 240; y++)
            for (var x = 0; x < 650; x++)
                Assert.Equal(map.Fields.FieldAt(x, y) is null, simulation.Ground[x, y] == GroundCover.Unfarmed);
        }
    }

    [Fact]
    public void Counting_covers_finds_every_pixel_of_the_field_once()
    {
        var simulation = Play(Map(), HourMs / 2, () => HourMs);
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        foreach (var field in simulation.Fields)
        {
            simulation.Ground.CountCovers(field.Pixels.Pixels, counts);
            Assert.Equal(field.Pixels.Pixels.PixelCount, counts.Sum());
            Assert.Equal(0, counts[(int)GroundCover.Unfarmed]);
        }
    }

    [Fact]
    public void A_drilled_field_grows_into_a_ripe_crop_by_itself()
    {
        var simulation = new FarmSimulation(Map(), Config);
        var field = simulation.Field(new FieldId(2))!;
        GroundCover Cover() => simulation.Ground[field.Pixels.Pixels.Left, field.Pixels.Pixels.Top];
        Assert.Equal(GroundCover.Drilled, Cover());
        simulation.AdvanceTo(240 * HourMs - 1);
        Assert.Equal(GroundCover.Drilled, Cover());
        simulation.AdvanceTo(240 * HourMs);
        Assert.Equal(GroundCover.YoungCrop, Cover());
        simulation.AdvanceTo(1200 * HourMs);
        Assert.Equal(GroundCover.RipeCrop, Cover());
        Assert.Null(field.GrownMs);
    }

    [Fact]
    public void The_calendar_starts_at_midnight_on_the_configs_date() =>
        Assert.Equal(new DateTime(2026, 8, 21, 6, 30, 0), new FarmSimulation(Map(), Config).DateAt(30 * HourMs + 30 * 60_000));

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

        simulation.Apply(new AddJob(Combine, new FieldId(4)));
        simulation.AdvanceTo(HourMs / 2);
        var after = Revisions(ground);
        var changed = Enumerable.Range(0, cells.Length).Where(i => cells[i] != ground.Cells[i])
            .Select(i => i / ground.WidthPx / GroundLayer.TileSizePx * ground.TileColumns + i % ground.WidthPx / GroundLayer.TileSizePx).ToHashSet();
        Assert.NotEmpty(changed);
        Assert.All(changed, tile => Assert.True(after[tile] > revisions[tile]));
    }

    private static int[] Revisions(GroundLayer ground) =>
        Enumerable.Range(0, ground.TileColumns * ground.TileRows).Select(i => ground.TileRevision(i % ground.TileColumns, i / ground.TileColumns)).ToArray();

    [Theory]
    [InlineData("\"speedKmPerHour\": 6", "\"speedKmPerHour\": 0", "farm.json: 'header' must have a positive 'speedKmPerHour', got 0.")]
    [InlineData("\"minSpeedKmPerHour\": 3", "\"minSpeedKmPerHour\": 6.5", "farm.json: 'header' must have a positive 'minSpeedKmPerHour' no higher than its speed, got 6.5.")]
    [InlineData("\"worksOn\": [\"ripeCrop\"]", "\"worksOn\": []", "farm.json: 'header' has nothing in 'worksOn'.")]
    [InlineData("\"worksOn\": [\"ripeCrop\"]", "\"worksOn\": [\"stubble\"]", "farm.json: 'header' has the same ground in 'worksOn' and 'passesOver'.")]
    [InlineData("{ \"type\": \"tractor\" }", "{ \"type\": \"plough\" }", "farm.json: 'start' has a vehicle of a type that doesn't exist: 'plough'.")]
    [InlineData("\"implements\": [\"cultivator\"", "\"implements\": [\"plough\"", "farm.json: 'start' has an implement of a type that doesn't exist: 'plough'.")]
    [InlineData("\"implement\": \"header\"", "\"implement\": \"drill\"", "farm.json: a 'combine' in 'start' can't have a 'drill' at that mounting point.")]
    [InlineData("\"rearThreePoint\", \"hitch\"]", "\"hitch\", \"hitch\"]", "farm.json: 'tractor' has the same mounting point twice in 'mountPoints'.")]
    [InlineData("\"id\": \"harrow\"", "\"id\": \"drill\"", "farm.json: there are two implement types with the ID 'drill'.")]
    [InlineData("\"name\": \"Combine\"", "\"name\": \"Tractor\"", "farm.json: there are two vehicle types called 'Tractor'.")]
    [InlineData("\"roadSpeedKmPerHour\": 40", "\"roadSpeedKmPerHour\": 10", "farm.json: 'tractor' must have a 'roadSpeedKmPerHour' no lower than its field speed, got 10.")]
    [InlineData("\"forecastDays\": 120", "\"forecastDays\": 0", "farm.json: 'forecastDays' must be from 1 to 3650, got 0.")]
    [InlineData("\"fieldWeight\": 3", "\"fieldWeight\": 0.5", "farm.json: 'driving' must have a 'fieldWeight' of at least 1, got 0.5.")]
    [InlineData("\"hours\": 240", "\"hours\": -1", "farm.json: 'growth' has a rule with 'hours' -1; it must be positive.")]
    [InlineData("\"yieldKgPerHa\": 8000", "\"yieldKgPerHa\": 0", "farm.json: 'grain' must have a positive 'yieldKgPerHa', got 0.")]
    [InlineData("\"capacityKg\": 9000", "\"capacityKg\": -1", "farm.json: 'combine' must have a tank with a positive 'capacityKg', got -1.")]
    [InlineData("\"capacityKg\": 9000", "\"capacityKg\": 50", "farm.json: 'combine' has a tank that is too small for 10 m of harvest.")]
    [InlineData("\"capacityKg\": 9000, \"unloadKgPerSecond\": 100", "\"capacityKg\": 9000, \"unloadKgPerSecond\": 0", "farm.json: 'combine' must have a tank with an 'unloadKgPerSecond' of at least 0.001, got 0.")]
    [InlineData("\"tank\": { \"capacityLitres\": 12500", "\"tanks\": { \"capacityLitres\": 12500", "farm.json: 'combine' has a header mounting point and needs a 'tank'.")]
    [InlineData("\"tank\": { \"capacityLitres\": 26000", "\"tanks\": { \"capacityLitres\": 26000", "farm.json: 'trailer' must have a 'tank' if it is a 'trailer', and only then.")]
    [InlineData("\"kind\": \"trailer\"", "\"kind\": \"tillage\"", "farm.json: 'trailer' must have 'work', unless it is a 'trailer'.")]
    [InlineData("\"shape\": \"trailer\"", "\"shape\": \"header\"", "farm.json: 'trailer' must have the 'shape' of a 'trailer' if it is one, and only then.")]
    [InlineData("\"capacityKg\": 18000", "\"capacityKg\": 0", "farm.json: 'trailer' must have a tank with a positive 'capacityKg', got 0.")]
    [InlineData("\"besideMetres\": 6", "\"besideMetres\": 2", "farm.json: 'support' must have 'besideMetres' of more than half the widest header, got 2.")]
    [InlineData("\"behindMetres\": 16", "\"behindMetres\": 0", "farm.json: 'support' must have a positive 'behindMetres', got 0.")]
    [InlineData("\"fullShare\": 0.95", "\"fullShare\": 1.5", "farm.json: 'support' must have a 'fullShare' above 0.5 and up to 1, got 1.5.")]
    [InlineData("\"cultivated\": 4", "\"cultivated\": 0.5", "farm.json: 'groundWeights' must have a 'cultivated' of at least 1, got 0.5.")]
    [InlineData("\"supportStandingCropWeight\": 2.5", "\"supportStandingCropWeight\": 0.5", "farm.json: 'driving' must have a 'supportStandingCropWeight' of at least 1, got 0.5.")]
    [InlineData("\"blockedAlertMinutes\": 5", "\"blockedAlertMinutes\": -1", "farm.json: 'blockedAlertMinutes' can't be negative, got -1.")]
    [InlineData("\"longWaitMinutes\": 30", "\"longWaitMinutes\": -1", "farm.json: 'longWaitMinutes' can't be negative, got -1.")]
    [InlineData("\"fits\": [\"header\"]", "\"fits\": [\"hitch\"]", "farm.json: 'header' harvests, so it can only fit a 'header' mounting point.")]
    [InlineData("\"from\": \"youngCrop\"", "\"from\": \"ripeCrop\"", "farm.json: 'growth' can't have a rule from 'ripeCrop', which is ready to harvest.")]
    public void A_bad_config_is_refused_naming_the_file_and_value(string good, string bad, string message)
    {
        var json = File.ReadAllText(ConfigPath);
        Assert.Contains(good, json);
        Assert.Equal(message, Assert.Throws<InvalidDataException>(() => PrototypeConfig.Parse(json.Replace(good, bad), "farm.json")).Message);
    }
}
