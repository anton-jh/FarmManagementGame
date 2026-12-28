using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Machines that come to the farm during play (07, Vehicles and implements).</summary>
public sealed class AddMachineTests
{
    private const long HourMs = 3_600_000;

    private static readonly VehicleTypeId CombineType = new("combine"), TractorType = new("tractor");
    private static readonly ImplementTypeId CultivatorType = new("cultivator");
    private static readonly VehicleId Tractor = new(2), NewTractor = new(3);

    private readonly FarmSimulation _farm = new(Map(), ShippedConfig);

    [Fact]
    public void The_game_starts_with_one_of_each()
    {
        Assert.Equal(ShippedConfig.VehicleTypes.Select(t => t.Id), _farm.Vehicles.Select(v => v.Type.Id));
        Assert.Equal(ShippedConfig.ImplementTypes.Select(t => t.Id.Value).Order(), _farm.Implements.Select(i => i.Implement.Type.Id.Value).Order());
    }

    [Fact]
    public void A_new_vehicle_is_parked_empty_in_the_first_farmyard()
    {
        _farm.AdvanceTo(HourMs);
        Assert.Null(_farm.Apply(new AddVehicle(CombineType)));
        var combine = _farm.Vehicles[^1];
        Assert.Equal((NewTractor, "Combine 2", _farm.Farmyards[0]), (combine.Id, combine.Name, combine.ParkedIn));
        Assert.Empty(combine.Mounted.Items);
        Assert.Equal(0, combine.Tank!.Grams);
        Assert.IsType<Standing>(combine.Activity);
    }

    [Fact]
    public void A_new_implement_is_kept_in_the_first_farmyard()
    {
        Assert.Null(_farm.Apply(new AddImplement(CultivatorType)));
        var cultivator = _farm.Implements[^1];
        Assert.Equal("Cultivator 2", cultivator.Implement.Name);
        Assert.Equal(_farm.Farmyards[0], _farm.FarmyardOf(cultivator));
        Assert.Equal(_farm.Implements.Count, _farm.Implements.Select(i => i.Implement.Id).Distinct().Count());
    }

    [Fact]
    public void New_machines_work_like_the_others()
    {
        WorkWithNewMachines(_farm);
        _farm.AdvanceTo(5 * HourMs);
        Assert.Empty(_farm.Vehicles[^1].Steps);
        Assert.Empty(_farm.Field(new FieldId(1))!.Jobs);
    }

    [Fact]
    public void The_same_machines_added_at_the_same_time_give_the_same_state()
    {
        WorkWithNewMachines(_farm);
        _farm.AdvanceTo(2 * HourMs);
        var copy = _farm.Copy();
        Assert.Equal(_farm.StateHash(), copy.StateHash());

        var replay = new FarmSimulation(Map(), ShippedConfig);
        foreach (var (atMs, command) in _farm.Commands)
        {
            // Many small steps, as in real time.
            while (replay.NowMs < atMs) replay.AdvanceTo(Math.Min(atMs, replay.NowMs + 7_777));
            Assert.Null(replay.Apply(command));
        }
        foreach (var farm in new[] { _farm, copy, replay }) farm.AdvanceTo(5 * HourMs);
        Assert.Equal(_farm.StateHash(), copy.StateHash());
        Assert.Equal(_farm.StateHash(), replay.StateHash());
    }

    [Fact]
    public void Different_types_give_different_states()
    {
        var other = new FarmSimulation(Map(), ShippedConfig);
        _farm.Apply(new AddImplement(CultivatorType));
        other.Apply(new AddImplement(new ImplementTypeId("drill")));
        Assert.NotEqual(_farm.StateHash(), other.StateHash());
    }

    [Fact]
    public void A_forecast_from_before_knows_nothing_of_a_new_vehicle()
    {
        var forecast = Forecast.Run(_farm.Copy());
        _farm.Apply(new AddVehicle(TractorType));
        Assert.Empty(forecast.Of(NewTractor));
        Assert.Null(forecast.AtStart(NewTractor));
        Assert.NotNull(forecast.AtStart(Tractor));
    }

    [Fact]
    public void A_type_there_is_not_is_refused()
    {
        var hash = _farm.StateHash();
        Assert.Equal("There is no vehicle type 'plough'.", _farm.Apply(new AddVehicle(new VehicleTypeId("plough"))));
        Assert.Equal("There is no implement type 'plough'.", _farm.Apply(new AddImplement(new ImplementTypeId("plough"))));
        Assert.Equal(hash, _farm.StateHash());
        Assert.Empty(_farm.Commands);
    }

    private static void WorkWithNewMachines(FarmSimulation farm)
    {
        farm.AdvanceTo(HourMs + 123);
        Assert.Null(farm.Apply(new AddVehicle(TractorType)));
        Assert.Null(farm.Apply(new AddImplement(CultivatorType)));
        Assert.Null(farm.Apply(new AddAttachImplement(NewTractor, Cultivator2Implement, Hitch)));
        Assert.Null(farm.Apply(new AddJob(NewTractor, new FieldId(1))));
    }
}
