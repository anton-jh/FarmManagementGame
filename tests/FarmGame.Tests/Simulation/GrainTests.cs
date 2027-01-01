using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Grain from the field to the farmyard (07, Emptying combines).</summary>
public sealed class GrainTests
{
    internal const long HourMs = 3_600_000;

    /// <summary>8 t/ha on pixels of 1 m².</summary>
    internal const long GramsPerPixel = 800;

    /// <summary>A header's width times the length of a piece, with a pixel to spare each way.</summary>
    private const long MostGramsPerPiece = 10 * 2 * GramsPerPixel;

    internal static readonly FieldId Ripe = new(4);

    internal static void Do(FarmSimulation farm, Command command) => Assert.Null(farm.Apply(command));

    internal static void AdvanceUntil(FarmSimulation farm, Func<bool> isSo)
    {
        while (!isSo())
        {
            Assert.True(farm.NowMs < 100 * HourMs, "It never happened.");
            farm.AdvanceTo(farm.NowMs + 10_000);
        }
    }

    internal static long CutPixels(FarmSimulation farm)
    {
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        var pixels = farm.Field(Ripe)!.Pixels.Pixels;
        farm.Ground.CountCovers(pixels, counts);
        return pixels.PixelCount - counts[(int)GroundCover.RipeCrop];
    }

    internal static void AssertNothingIsLost(FarmSimulation farm) => Assert.Equal(CutPixels(farm) * GramsPerPixel,
        farm.BinSite.Grain.Grams + farm.Vehicles.Sum(v => v.Tank?.Grams ?? 0) + farm.Implements.Sum(i => i.Load?.Grams ?? 0));

    [Fact]
    public void A_combine_stops_where_its_tank_is_full_and_keeps_its_strip()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        var combine = farm.Vehicles[0];
        AdvanceUntil(farm, () => combine.Activity is Standing);

        Assert.Equal(WaitReason.TankFull, ((Standing)combine.Activity).Reason);
        Assert.InRange(combine.Tank!.Grams, 9_000_000 - MostGramsPerPiece, 9_000_000);
        AssertNothingIsLost(farm);
        var pose = combine.PoseAt(farm.NowMs);
        Assert.False(pose.IsWorking);
        Assert.False(Assert.Single(farm.Field(Ripe)!.Passes).IsStripFinished);
        var alert = Assert.Single(farm.Alerts);
        Assert.Equal((combine.Activity.StartMs, AlertKind.TankFull, Combine, (FieldId?)Ripe, combine.Tank.Grams), (alert.AtMs, alert.Kind, alert.Vehicle, alert.Field, alert.GrainGrams));

        var cut = CutPixels(farm);
        farm.AdvanceTo(farm.NowMs + 5 * HourMs);
        Assert.Equal(pose, combine.PoseAt(farm.NowMs));
        Assert.Equal(cut, CutPixels(farm));
        Assert.Single(farm.Alerts);
    }

    [Fact]
    public void Each_full_tank_is_one_alert_whatever_others_do_on_the_field()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        AdvanceUntil(farm, () => farm.Alerts.Count == 1);
        // Claims strip after strip beside the one that stands still.
        Do(farm, new JoinJob(Combine2, Ripe, new JobId(1)));
        AdvanceUntil(farm, () => farm.Vehicles[1].Activity is Standing { Reason: WaitReason.TankFull });
        Assert.Equal([Combine, Combine2], farm.Alerts.Select(a => a.Vehicle));
        AssertNothingIsLost(farm);
    }

    [Fact]
    public void A_tank_is_full_at_its_volume_if_that_comes_first()
    {
        var config = LargerConfig;
        var farm = new FarmSimulation(Map(), config with { VehicleTypes = config.VehicleTypes.Select(v => v with { Tank = v.Tank is { } t ? t with { CapacityLitres = 4000 } : null }).ToValueList() });
        Do(farm, new AddJob(Combine, Ripe));
        AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Standing);
        // 4 m³ of 750 kg/m³.
        Assert.InRange(farm.Vehicles[0].Tank!.Grams, 3_000_000 - MostGramsPerPiece, 3_000_000);
    }

    [Fact]
    public void A_crop_that_is_cultivated_gives_no_grain()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddAttachImplement(Cultivator, CultivatorImplement, Hitch));
        Do(farm, new AddJob(Cultivator, Ripe));
        AdvanceUntil(farm, () => farm.Vehicles[2].Steps.Count == 0);
        Assert.Equal(0, farm.BinSite.Grain.Grams + farm.Vehicles.Sum(v => v.Tank?.Grams ?? 0));
    }

    [Fact]
    public void Emptying_takes_as_long_as_the_rate_says_and_the_work_can_be_taken_up_again()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        var combine = farm.Vehicles[0];
        while (farm.Field(Ripe)!.Jobs.Count > 0)
        {
            AdvanceUntil(farm, () => combine.Activity is Standing);
            if (combine.Steps.Count == 0) break;
            var full = combine.Tank!.Grams;
            var stored = farm.BinSite.Grain.Grams;
            Do(farm, new AddEmptyAtFarmyard(Combine));
            Do(farm, new MoveStep(Combine, combine.Steps[^1].Id, 0));
            AdvanceUntil(farm, () => combine.Activity is Emptying);
            var startMs = combine.Activity.StartMs;
            farm.AdvanceTo(startMs + 30_000);
            Assert.Equal(full - 3_000_000, combine.Tank.Grams);
            AssertNothingIsLost(farm);
            // 100 kg/s are 100 g per ms.
            var endMs = startMs + (full + 99) / 100;
            farm.AdvanceTo(endMs - 1);
            Assert.IsType<Emptying>(combine.Activity);
            farm.AdvanceTo(endMs);
            Assert.IsNotType<Emptying>(combine.Activity);
            Assert.Equal((0, stored + full), (combine.Tank.Grams, farm.BinSite.Grain.Grams));
        }
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount, CutPixels(farm));
        AssertNothingIsLost(farm);
        // It ends with a tank that is partly full, and nothing queued to empty it.
        var last = farm.Alerts[^1];
        Assert.Equal((AlertKind.LeftWithGrain, combine.Tank!.Grams), (last.Kind, last.GrainGrams));
        Assert.True(combine.Tank.Grams > 0);
    }

    [Fact]
    public void Breaking_off_while_emptying_keeps_the_rest_in_the_tank()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        var combine = farm.Vehicles[0];
        AdvanceUntil(farm, () => combine.Activity is Standing);
        var full = combine.Tank!.Grams;
        Do(farm, new AddEmptyAtFarmyard(Combine));
        Do(farm, new MoveStep(Combine, combine.Steps[^1].Id, 0));
        AdvanceUntil(farm, () => combine.Activity is Emptying);
        farm.AdvanceTo(combine.Activity.StartMs + 12_345);
        Do(farm, new RemoveStep(Combine, combine.Steps[0].Id));
        Assert.Equal((full - 1_234_500, 1_234_500), (combine.Tank.Grams, farm.BinSite.Grain.Grams));
        farm.AdvanceTo(farm.NowMs + HourMs);
        AssertNothingIsLost(farm);
    }

    [Fact]
    public void Emptying_nothing_is_done_at_once_and_needs_a_tank()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddEmptyAtFarmyard(Combine));
        Assert.Empty(farm.Vehicles[0].Steps);
        Assert.Equal("Tractor 1 has no tank or trailer.", farm.Apply(new AddEmptyAtFarmyard(Cultivator)));
    }

    [Fact]
    public void No_alert_when_emptying_comes_right_after_the_work()
    {
        var farm = new FarmSimulation(Map(), Config);
        Do(farm, new AddJob(Combine, Ripe));
        Do(farm, new AddEmptyAtFarmyard(Combine));
        var forecast = Forecast.Run(farm.Copy()).Of(Combine);
        Assert.Equal(CutPixelsWhenDone(farm) * GramsPerPixel, forecast.Single(e => e.Kind == ForecastKind.Work).After.GrainGrams);
        AdvanceUntil(farm, () => farm.Vehicles[0].Steps.Count == 0);
        Assert.Empty(farm.Alerts);
        Assert.Equal(CutPixelsWhenDone(farm) * GramsPerPixel, farm.BinSite.Grain.Grams);

        static long CutPixelsWhenDone(FarmSimulation farm) => farm.Field(Ripe)!.Pixels.Pixels.PixelCount;
    }

    /// <summary>Two combines share a field. One stops with a full tank, empties and comes back; the other breaks off while emptying.</summary>
    private static readonly (long AtMs, Command Command)[] Game =
    [
        (0, new AddJob(Combine, Ripe)),
        (0, new JoinJob(Combine2, Ripe, new JobId(1))),
        (4_000_001, new AddEmptyAtFarmyard(Combine)),
        (4_000_001, new MoveStep(Combine, new StepId(3), 0)),
        (4_100_000, new AddEmptyAtFarmyard(Combine2)),
        (4_100_000, new MoveStep(Combine2, new StepId(4), 0)),
    ];

    private static FarmSimulation Play(long endMs, Func<long> step, IEnumerable<(long, Command)> commands)
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        foreach (var (atMs, command) in commands.Append((endMs, null!)))
        {
            while (farm.NowMs < Math.Min(atMs, endMs)) farm.AdvanceTo(Math.Min(Math.Min(atMs, endMs), farm.NowMs + step()));
            if (atMs < endMs) Do(farm, command);
        }
        return farm;
    }

    /// <summary>Times when a combine is emptying, found by running the game once.</summary>
    private static List<long> TimesWhileEmptying()
    {
        var farm = Play(4_100_001, () => 4_100_001, Game);
        var times = new List<long>();
        while (farm.NowMs < 3 * HourMs)
        {
            farm.AdvanceTo(farm.NowMs + 20_011);
            if (farm.Vehicles.Any(v => v.Activity is Emptying)) times.Add(farm.NowMs);
        }
        Assert.NotEmpty(times);
        return times;
    }

    [Fact]
    public void Speed_and_replays_dont_change_the_result()
    {
        foreach (var end in new[] { 3_900_000, TimesWhileEmptying()[1], 6 * HourMs })
        {
            var once = Play(end, () => end, Game);
            AssertNothingIsLost(once);
            var random = new Random(3);
            foreach (var step in new Func<long>[] { () => 1000, () => 60_000, () => 1_440_000, () => random.NextInt64(1, HourMs) })
                Assert.Equal(once.StateHash(), Play(end, step, Game).StateHash());
            Assert.Equal(once.StateHash(), Play(end, () => 60_000, once.Commands.Select(c => (c.AtMs, c.Command))).StateHash());
        }
    }

    [Fact]
    public void A_copy_and_a_reloaded_save_go_on_the_same_way_also_while_emptying_or_full()
    {
        foreach (var atMs in TimesWhileEmptying().Where((_, i) => i % 3 == 0).Prepend(3_900_000))
        {
            var farm = Play(atMs, () => atMs, Game);
            var before = farm.StateHash();
            var copy = farm.Copy();
            var reloaded = SaveTestFarms.Reloaded(Map(), farm);
            Assert.Equal(before, copy.StateHash());
            copy.AdvanceTo(8 * HourMs);
            reloaded.AdvanceTo(8 * HourMs);
            Assert.Equal(before, farm.StateHash());
            farm.AdvanceTo(8 * HourMs);
            Assert.Equal(farm.StateHash(), copy.StateHash());
            Assert.Equal(farm.StateHash(), reloaded.StateHash());
            AssertNothingIsLost(copy);
        }
    }

    [Fact]
    public void The_forecast_shows_when_the_tank_fills_and_when_it_is_empty()
    {
        var farm = Play(4_100_001, () => 60_000, Game);
        var forecast = Forecast.Run(farm.Copy());
        Assert.Contains(forecast.Of(Combine), e => e.Kind == ForecastKind.Empty);
        foreach (var (vehicle, entry) in farm.Vehicles.Take(2).SelectMany(v => forecast.Of(v.Id).Select(e => (v, e))).Where(p => p.e.EndMs > farm.NowMs).OrderBy(p => p.e.EndMs))
        {
            farm.AdvanceTo(entry.EndMs!.Value - 1);
            Assert.Equal(entry.Step, vehicle.Activity.Step);
            Assert.Equal(entry.Kind, vehicle.Activity switch
            {
                Driving => ForecastKind.Drive,
                Emptying => ForecastKind.Empty,
                ChangingImplement => ForecastKind.ChangeImplement,
                Standing { Reason: WaitReason.TankFull } => ForecastKind.Wait,
                Working or { Pass: not null } => ForecastKind.Work,
                _ => ForecastKind.Wait,
            });
        }
    }
}
