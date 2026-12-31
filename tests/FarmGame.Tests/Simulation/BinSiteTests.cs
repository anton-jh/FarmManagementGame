using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Routing;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Simulation;

/// <summary>Vehicles that take turns at the bin site and wait in line on the road (07, Unloading in turn).</summary>
public sealed class BinSiteTests
{
    private const double SpacingMetres = 20, ToleranceMetres = 0.01;
    private const long SetOffMs = 15 * 60_000;

    /// <summary>West and East reach the farmyard by a road each that meet 100 m before it, Near by that shared stretch 30 m before it, and South by a road of its own.</summary>
    private static readonly FieldId West = new(1), East = new(2), Near = new(3), South = new(4);

    private const double YardX = 400, YardY = 400, SharedMetres = 100, NearMetres = 30;

    private static readonly Lazy<CheckedMap> Crossroads = new(() =>
    {
        var map = Check(new MapDefinition
        {
            Name = "Test",
            Image = "map.png",
            MetresPerPixel = 1,
            Fields = ValueList.Of(Field(1, "West", Rect(20, 50, 380, 290)), Field(2, "East", Rect(420, 50, 780, 290)), Field(3, "Near", Rect(420, 320, 780, 395)), Field(4, "South", Rect(420, 450, 780, 690))),
            RoadNodes = ValueList.Of(Node(1, 400, 400), Node(2, 400, 370), Node(3, 400, 300), Node(4, 200, 300), Node(5, 600, 300), Node(6, 400, 600)),
            RoadSegments = ValueList.Of(Segment(1, 1, 2), Segment(2, 2, 3), Segment(3, 3, 4), Segment(4, 5, 3), Segment(5, 1, 6)),
            Entrances = ValueList.Of<Entrance>(PointEntrance(1, 1, 4), PointEntrance(2, 2, 5), PointEntrance(3, 3, 2), PointEntrance(4, 4, 6)),
            Farmyards = ValueList.Of(Farmyard(1, "Yard", 1, 400, 400)),
        }, 800, 700);
        Assert.Empty(map.Problems);
        return map;
    });

    /// <summary>A combine for each of these fields that has harvested there for a while. The last vehicle is a tractor with nothing to do.</summary>
    private static FarmSimulation Harvesting(int vehiclesAtOnce, params FieldId[] fields)
    {
        var config = LargerConfig with
        {
            StartCovers = ValueList.Of(GroundCover.RipeCrop),
            BinSite = LargerConfig.BinSite with { VehiclesAtOnce = vehiclesAtOnce, MetresPerVehicle = SpacingMetres },
            Start = new FarmStart([.. fields.Select(_ => new StartVehicle(new("combine"), [new StartAttached(new("header"), MountPoint.Header)])), new StartVehicle(new("tractor"))], []),
        };
        var farm = new FarmSimulation(Crossroads.Value, config);
        for (var i = 0; i < fields.Length; i++)
            Do(farm, farm.Field(fields[i])!.Jobs is [var job, ..] ? new JoinJob(new(i + 1), fields[i], job.Id) : new AddJob(new(i + 1), fields[i]));
        farm.AdvanceTo(SetOffMs);
        return farm;
    }

    private static FarmSimulation Unloading(int vehiclesAtOnce, params FieldId[] fields)
    {
        var farm = Harvesting(vehiclesAtOnce, fields);
        for (var i = 0; i < fields.Length; i++) SendHome(farm, i);
        return farm;
    }

    private static void SendHome(FarmSimulation farm, int combine)
    {
        Assert.True(farm.Vehicles[combine].Tank!.Grams > 0);
        Do(farm, new AddEmptyAtFarmyard(farm.Vehicles[combine].Id) { At = QueuePlace.Instead });
    }

    private static bool IsUnloading(Vehicle vehicle) => vehicle.Activity is Emptying { Into: null };

    private static bool StandsInLine(Vehicle vehicle, FarmSimulation farm) => vehicle.Activity is InLine waiting && waiting.LeftAt(farm.NowMs) == waiting.ToMetres;

    private static double MetresFromYard(Vehicle vehicle, FarmSimulation farm) => vehicle.PoseAt(farm.NowMs) is var pose ? Metres(pose, YardX, YardY) : 0;

    private static double Metres(VehiclePose pose, double x, double y) => Math.Sqrt((pose.XPx - x) * (pose.XPx - x) + (pose.YPx - y) * (pose.YPx - y));

    private static long GrainOf(FarmSimulation farm) => farm.BinSite.Grain.Grams + farm.Vehicles.Sum(v => v.Tank?.Grams ?? 0);

    /// <summary>Runs until everybody is done, looking every second.</summary>
    private static void Finish(FarmSimulation farm, Action look)
    {
        var endMs = farm.NowMs + 3 * HourMs;
        while (farm.Vehicles.Any(v => v.Steps.Count > 0))
        {
            Assert.True(farm.NowMs < endMs, "They are never done.");
            farm.AdvanceTo(farm.NowMs + 1000);
            look();
        }
    }

    private static readonly FieldId[][] Farms =
    [
        [West, West, West, West, West, West, West, West],
        [West, East, West, East, West, East, West, East],
        [West, East, Near, South, West, East, Near, South],
        [Near, Near, Near, South, South, South],
    ];

    public static TheoryData<int, int> Cases => new() { { 0, 1 }, { 1, 1 }, { 2, 1 }, { 3, 1 }, { 1, 2 }, { 2, 3 } };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Vehicles_unload_in_the_order_they_came_and_never_back_up(int fields, int atOnce)
    {
        var farm = Unloading(atOnce, Farms[fields]);
        var grain = GrainOf(farm);
        var joined = new List<VehicleId>();
        var unloaded = new List<VehicleId>();
        var left = new Dictionary<VehicleId, double>();
        var longest = 0;
        farm.ActivityBegan = v =>
        {
            if (IsUnloading(v) && !unloaded.Contains(v.Id)) unloaded.Add(v.Id);
        };
        Finish(farm, () =>
        {
            joined.AddRange(farm.BinSite.Line.Except(joined).ToList());
            longest = Math.Max(longest, farm.Vehicles.Count(v => v.Activity is InLine));
            Assert.InRange(farm.Vehicles.Count(IsUnloading), 0, atOnce);
            Assert.Equal(grain, GrainOf(farm));
            foreach (var vehicle in farm.Vehicles)
            {
                if (vehicle.Activity is not InLine waiting) continue;
                Assert.Equal(StandsInLine(vehicle, farm) ? null : RouteSurface.Road, vehicle.SurfaceAt(farm.NowMs));
                var now = waiting.LeftAt(farm.NowMs);
                Assert.True(now <= left.GetValueOrDefault(vehicle.Id, double.PositiveInfinity) + 1e-9, $"{vehicle} backed up.");
                left[vehicle.Id] = now;
                Assert.Null(vehicle.StandsAt);
                Assert.Null(vehicle.ParkedIn);
            }
        });
        Assert.True(longest > 0);
        Assert.Equal(joined, unloaded);
        Assert.Equal(Farms[fields].Length, unloaded.Count);
        Assert.Equal(grain, farm.BinSite.Grain.Grams);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Vehicles_that_stand_in_line_on_the_road_keep_apart(int fields)
    {
        var farm = Unloading(1, Farms[fields]);
        var compared = 0;
        Finish(farm, () =>
        {
            // Those that wait where a field meets the road can be beside the line.
            var standing = farm.Vehicles.Where(v => IsUnloading(v) || StandsInLine(v, farm)
                && new[] { (200, 300), (600, 300), (400, 370), (400, 600) }.All(e => Metres(v.PoseAt(farm.NowMs), e.Item1, e.Item2) > ToleranceMetres)).ToList();
            foreach (var (one, other) in standing.SelectMany((v, i) => standing.Skip(i + 1).Select(o => (v, o))))
            {
                compared++;
                // A corner makes the straight line between them shorter than the road.
                Assert.InRange(Metres(one.PoseAt(farm.NowMs), other.PoseAt(farm.NowMs).XPx, other.PoseAt(farm.NowMs).YPx), SpacingMetres / Math.Sqrt(2) - ToleranceMetres, double.PositiveInfinity);
            }
        });
        Assert.True(compared > 0);
    }

    [Fact]
    public void Every_vehicle_stands_behind_the_last_one_on_the_same_road()
    {
        var farm = Unloading(1, West, West, West, West);
        AdvanceUntil(farm, () => farm.Vehicles.Count(v => StandsInLine(v, farm)) == 3);
        var places = farm.BinSite.Line.Skip(1).Select(id => MetresFromYard(farm.Vehicle(id), farm)).ToList();
        for (var i = 0; i < 3; i++) Assert.Equal((i + 1) * SpacingMetres, places[i], ToleranceMetres);
    }

    [Fact]
    public void Roads_that_only_meet_in_the_farmyard_have_a_line_each()
    {
        var farm = Harvesting(1, West, South, West, South, West);
        foreach (var i in new[] { 0, 2, 4, 1, 3 }) SendHome(farm, i);
        AdvanceUntil(farm, () => farm.Vehicles.Count(v => StandsInLine(v, farm)) == 4);
        var north = farm.Vehicles.Where(v => StandsInLine(v, farm) && v.PoseAt(farm.NowMs).YPx < YardY).Select(v => MetresFromYard(v, farm)).Order().ToList();
        var south = farm.Vehicles.Where(v => StandsInLine(v, farm) && v.PoseAt(farm.NowMs).YPx > YardY).Select(v => MetresFromYard(v, farm)).Order().ToList();
        Assert.Equal(4, north.Count + south.Count);
        foreach (var line in new[] { north, south })
            for (var i = 0; i < line.Count; i++) Assert.Equal((i + 1) * SpacingMetres, line[i], ToleranceMetres);
    }

    [Fact]
    public void The_shared_stretch_goes_to_those_that_came_first()
    {
        var farm = Unloading(1, Farms[1]);
        AdvanceUntil(farm, () => farm.Vehicles.Count(v => StandsInLine(v, farm)) == 7);
        var places = farm.BinSite.Line.Skip(1).Select(id => ((InLine)farm.Vehicle(id).Activity).ToMetres).ToList();
        for (var i = 0; i < 5; i++) Assert.Equal((i + 1) * SpacingMetres, places[i], ToleranceMetres);
        Assert.All(places.Skip(5), p => Assert.True(p >= SharedMetres + SpacingMetres - ToleranceMetres));
    }

    [Fact]
    public void A_vehicle_waits_at_the_entrance_while_the_line_reaches_past_it()
    {
        var farm = Harvesting(1, West, West, West, West, Near);
        for (var i = 0; i < 4; i++) SendHome(farm, i);
        AdvanceUntil(farm, () => farm.Vehicles.Count(v => StandsInLine(v, farm)) == 3);
        SendHome(farm, 4);
        var near = farm.Vehicles[4];
        AdvanceUntil(farm, () => StandsInLine(near, farm));
        Assert.Equal(NearMetres, MetresFromYard(near, farm), ToleranceMetres);
        Assert.Null(near.StandsAt);
        Assert.Equal(near.Id, farm.BinSite.Line.Last());
        AdvanceUntil(farm, () => farm.BinSite.Line.ElementAtOrDefault(1) == near.Id && StandsInLine(near, farm));
        Assert.Equal(SpacingMetres, MetresFromYard(near, farm), ToleranceMetres);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Those_behind_move_up_when_a_vehicle_gets_another_order(bool isUnloading)
    {
        var farm = Unloading(1, West, West, West, West);
        AdvanceUntil(farm, () => farm.Vehicles.Count(v => StandsInLine(v, farm)) == 3);
        var line = farm.BinSite.Line.ToList();
        var grain = GrainOf(farm);
        var leaves = farm.Vehicle(line[isUnloading ? 0 : 1]);
        Do(farm, new RemoveStep(leaves.Id, leaves.Steps[0].Id));
        Assert.Equal(line.Where(id => id != leaves.Id), farm.BinSite.Line);
        Assert.Equal(grain, GrainOf(farm));
        farm.AdvanceTo(farm.NowMs + 10_000);
        Assert.Equal(SpacingMetres, MetresFromYard(farm.Vehicle(farm.BinSite.Line.ElementAt(1)), farm), ToleranceMetres);

        // It has lost its turn.
        Do(farm, new AddEmptyAtFarmyard(leaves.Id));
        farm.AdvanceTo(farm.NowMs + 1000);
        Assert.Equal(leaves.Id, farm.BinSite.Line.Last());
        Finish(farm, () => Assert.Equal(grain, GrainOf(farm)));
        Assert.Equal(grain, farm.BinSite.Grain.Grams);
    }

    [Fact]
    public void An_order_in_front_loses_the_turn_and_one_behind_doesnt()
    {
        var farm = Unloading(1, West, West, West);
        AdvanceUntil(farm, () => farm.Vehicles.Count(v => StandsInLine(v, farm)) == 2);
        var line = farm.BinSite.Line.ToList();
        Do(farm, new AddDriveToFarmyard(line[1]));
        Assert.Equal(line, farm.BinSite.Line);
        Do(farm, new AddWaitUntil(line[1], farm.NowMs + 1000) { At = QueuePlace.Front });
        Assert.Equal([line[0], line[2]], farm.BinSite.Line);
        farm.AdvanceTo(farm.NowMs + 2000);
        Assert.Equal([line[0], line[2], line[1]], farm.BinSite.Line);
    }

    [Fact]
    public void A_vehicle_in_the_farmyard_waits_there_parked()
    {
        var farm = Harvesting(1, West, West);
        Do(farm, new AddDriveToFarmyard(new(1)) { At = QueuePlace.Instead });
        AdvanceUntil(farm, () => farm.Vehicles[0].ParkedIn is not null);
        SendHome(farm, 1);
        AdvanceUntil(farm, () => IsUnloading(farm.Vehicles[1]));
        SendHome(farm, 0);
        Assert.IsType<InLine>(farm.Vehicles[0].Activity);
        Assert.Same(farm.Farmyards[0], farm.Vehicles[0].ParkedIn);
        AdvanceUntil(farm, () => IsUnloading(farm.Vehicles[0]));
        Assert.Empty(farm.Vehicles[1].Steps);
    }

    [Fact]
    public void A_vehicle_with_two_trailers_empties_both_in_one_turn()
    {
        var config = LargerConfig with
        {
            StartCovers = ValueList.Of(GroundCover.RipeCrop),
            ImplementTypes = LargerConfig.ImplementTypes.Select(t => t.Tank is null ? t : t with { Offers = ValueList.Of(MountPoint.Hitch) }).ToValueList(),
        };
        var farm = new FarmSimulation(Map(), config);
        ImplementId front = new("trailer-1"), rear = new("trailer-2");
        var (tractor, other) = (farm.Vehicles[2], farm.Vehicles[1]);
        Do(farm, new AddJob(Combine, Ripe));
        Do(farm, new AddAttachImplement(tractor.Id, front, Hitch));
        Do(farm, new AddAttachImplement(tractor.Id, rear, new MountPlace(MountPoint.Hitch, front)));
        Do(farm, new AddSupportJob(tractor.Id, Ripe, new JobId(1)));
        AdvanceUntil(farm, () => tractor.Meets is not null);
        Do(farm, new AddJob(other.Id, new FieldId(1)));
        AdvanceUntil(farm, () => IsUnloading(tractor));
        Assert.All(new[] { front, rear }, t => Assert.True(farm.Implement(t)!.Load!.Grams > 0));
        SendHome(farm, 1);
        AdvanceUntil(farm, () => other.Activity is InLine);
        Assert.True(farm.Implement(front)!.Load!.Grams > 0);
        AdvanceUntil(farm, () => IsUnloading(other));
        Assert.All(new[] { front, rear }, t => Assert.Equal(0, farm.Implement(t)!.Load!.Grams));
    }

    [Fact]
    public void The_line_doesnt_hold_up_vehicles_that_drive_past()
    {
        var arrivals = new List<long>();
        foreach (var atOnce in new[] { 1, 100 })
        {
            var farm = Unloading(atOnce, West, West, West, West);
            var tractor = farm.Vehicles[^1];
            Do(farm, new AddDriveToSpot(tractor.Id, East, 500.5, 200.5));
            Do(farm, new AddDriveToFarmyard(tractor.Id));
            farm.ActivityBegan = v =>
            {
                if (v == tractor && v.Steps.Count == 0) arrivals.Add(farm.NowMs);
            };
            Finish(farm, () => { });
        }
        Assert.Equal(2, arrivals.Count);
        Assert.Equal(arrivals[0], arrivals[1]);
    }

    [Fact]
    public void The_forecast_has_one_wait_for_the_whole_time_in_line_and_is_right()
    {
        var farm = Unloading(1, West, West, West);
        var forecast = Forecast.Run(farm.Copy());
        var began = farm.Vehicles.ToDictionary(v => v.Id, _ => new List<long>());
        farm.ActivityBegan = v =>
        {
            if (IsUnloading(v)) began[v.Id].Add(farm.NowMs);
        };
        Finish(farm, () => { });
        var last = farm.Vehicles.Take(3).MaxBy(v => began[v.Id][0])!;
        Assert.Equal([ForecastKind.Drive, ForecastKind.Wait, ForecastKind.Empty], forecast.Of(last.Id).Take(3).Select(e => e.Kind));
        Assert.Equal(WaitReason.NotItsTurn, forecast.Of(last.Id)[1].Reason);
        foreach (var vehicle in farm.Vehicles.Take(3))
            Assert.Equal(began[vehicle.Id][0], forecast.Of(vehicle.Id).Single(e => e.Kind == ForecastKind.Empty).StartMs);
    }

    [Fact]
    public void The_result_doesnt_depend_on_the_steps_taken_or_on_copying_or_saving()
    {
        var once = Unloading(1, Farms[2]);
        once.AdvanceTo(SetOffMs + 2 * HourMs);
        var expected = once.StateHash();
        var random = new Random(1);
        foreach (var step in new Func<long>[] { () => 250, () => 60_000, () => random.NextInt64(1, 200_000) })
        {
            var farm = Unloading(1, Farms[2]);
            while (farm.NowMs < once.NowMs) farm.AdvanceTo(Math.Min(once.NowMs, farm.NowMs + step()));
            Assert.Equal(expected, farm.StateHash());
        }
        for (var minute = 1; minute < 30; minute += 3)
        {
            var farm = Unloading(1, Farms[2]);
            farm.AdvanceTo(SetOffMs + minute * 60_000 + 123);
            var copy = farm.Copy();
            Assert.Equal(farm.StateHash(), copy.StateHash());
            var reloaded = SaveTestFarms.Reloaded(Crossroads.Value, farm);
            copy.AdvanceTo(once.NowMs);
            Assert.Equal(expected, copy.StateHash());
            reloaded.AdvanceTo(once.NowMs);
            Assert.Equal(expected, reloaded.StateHash());
        }
    }

    [Theory]
    [InlineData("\"vehiclesAtOnce\": 1", "\"vehiclesAtOnce\": 0", "'vehiclesAtOnce' of at least 1, got 0")]
    [InlineData("\"metresPerVehicle\": 20", "\"metresPerVehicle\": 0", "positive 'metresPerVehicle', got 0")]
    public void A_line_that_makes_no_sense_is_refused(string value, string by, string problem)
    {
        var json = File.ReadAllText(ConfigPath).Replace(value, by);
        Assert.Contains(problem, Assert.Throws<InvalidDataException>(() => PrototypeConfig.Parse(json, "farm.json")).Message);
    }
}
