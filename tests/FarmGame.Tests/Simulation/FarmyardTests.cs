using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Parking in the farmyard, and attaching and detaching there.</summary>
public sealed class FarmyardTests
{
    private const long MinuteMs = 60_000, HourMs = 60 * MinuteMs;

    private readonly FarmSimulation _farm = new(Map(), Config);

    private static long ChangeMs => (long)(Config.ImplementTypes.Single(t => t.Id.Value == "drill").ChangeSeconds * 1000);

    private Vehicle Vehicle(VehicleId id) => _farm.Vehicles.Single(v => v.Id == id);

    private void Do(Command command) => Assert.Null(_farm.Apply(command));

    private void AdvanceUntil(Func<bool> isSo)
    {
        for (var second = 0; !isSo(); second++)
        {
            Assert.True(second < 24 * 3600, "It never happened.");
            _farm.AdvanceTo(_farm.NowMs + 1000);
        }
    }

    [Fact]
    public void Everything_starts_parked()
    {
        Assert.All(_farm.Vehicles, v => Assert.Same(_farm.Farmyards[0], v.ParkedIn));
        Assert.Same(_farm.Farmyards[0], _farm.FarmyardOf(_farm.Implement(DrillImplement)!));
        // Attached to a combine.
        Assert.Null(_farm.FarmyardOf(_farm.Implement(Header1)!));
    }

    [Fact]
    public void A_vehicle_is_parked_until_it_leaves_and_again_when_it_is_back()
    {
        var field = _farm.Field(new FieldId(4))!.Pixels.Pixels;
        Do(new AddDriveToSpot(Drill, new FieldId(4), field.Left + 20.5, field.Top + 20.5));
        Assert.Null(Vehicle(Drill).ParkedIn);
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 0);
        Assert.Null(Vehicle(Drill).ParkedIn);
        Do(new AddDriveToFarmyard(Drill));
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 0);
        Assert.Same(_farm.Farmyards[0], Vehicle(Drill).ParkedIn);
    }

    [Fact]
    public void A_vehicle_that_empties_its_grain_in_the_farmyard_is_not_parked_until_it_is_done()
    {
        var combine = Vehicle(Combine);
        Do(new AddJob(Combine, GrainTests.Ripe));
        AdvanceUntil(() => combine.Tank!.Grams > 3_000_000);
        Do(new AddEmptyAtFarmyard(Combine) { At = QueuePlace.Instead });
        AdvanceUntil(() => combine.Activity is Emptying);
        Assert.Null(combine.ParkedIn);
        AdvanceUntil(() => combine.Steps.Count == 0);
        Assert.Same(_farm.Farmyards[0], combine.ParkedIn);
    }

    [Fact]
    public void Attaching_and_detaching_take_a_fixed_time()
    {
        Do(new AddAttachImplement(Drill, DrillImplement, Rear));
        Assert.Equal(ChangeMs, Assert.IsType<ChangingImplement>(Vehicle(Drill).Activity).EndMs);
        Assert.NotNull(Vehicle(Drill).ParkedIn);
        _farm.AdvanceTo(ChangeMs - 1);
        Assert.Null(_farm.HolderOf(DrillImplement));
        _farm.AdvanceTo(ChangeMs);
        Assert.Equal(Drill, _farm.HolderOf(DrillImplement)?.Id);
        Assert.Empty(Vehicle(Drill).Steps);

        Do(new AddDetachImplement(Drill, DrillImplement));
        _farm.AdvanceTo(2 * ChangeMs - 1);
        Assert.NotNull(_farm.HolderOf(DrillImplement));
        _farm.AdvanceTo(2 * ChangeMs);
        Assert.Null(_farm.HolderOf(DrillImplement));
    }

    [Fact]
    public void Swapping_takes_as_long_as_attaching()
    {
        Do(new AddAttachImplement(Drill, DrillImplement, Rear));
        Do(new AddAttachImplement(Drill, Harrow, Rear));
        _farm.AdvanceTo(2 * ChangeMs - 1);
        Assert.Equal(Drill, _farm.HolderOf(DrillImplement)?.Id);
        _farm.AdvanceTo(2 * ChangeMs);
        Assert.Equal(Drill, _farm.HolderOf(Harrow)?.Id);
        Assert.NotNull(_farm.FarmyardOf(_farm.Implement(DrillImplement)!));
    }

    [Fact]
    public void Another_vehicle_waits_for_an_implement_that_is_being_attached()
    {
        Do(new AddAttachImplement(Drill, DrillImplement, Rear));
        _farm.AdvanceTo(MinuteMs);
        Do(new AddAttachImplement(Cultivator, DrillImplement, Rear));
        Assert.Equal(WaitReason.ImplementInUse, Assert.IsType<Standing>(Vehicle(Cultivator).Activity).Reason);
        _farm.AdvanceTo(HourMs);
        Assert.Equal(Drill, _farm.HolderOf(DrillImplement)?.Id);
        Assert.IsType<Standing>(Vehicle(Cultivator).Activity);
    }

    [Fact]
    public void Breaking_off_changes_nothing_and_lets_the_next_vehicle_have_the_implement()
    {
        Do(new AddAttachImplement(Drill, DrillImplement, Rear));
        Do(new AddAttachImplement(Cultivator, DrillImplement, Rear));
        _farm.AdvanceTo(2 * MinuteMs);
        Do(new RemoveStep(Drill, Vehicle(Drill).Steps[0].Id));
        Assert.Empty(Vehicle(Drill).Mounted.Items);
        Assert.IsType<ChangingImplement>(Vehicle(Cultivator).Activity);
        _farm.AdvanceTo(2 * MinuteMs + ChangeMs);
        Assert.Equal(Cultivator, _farm.HolderOf(DrillImplement)?.Id);
    }

    [Fact]
    public void The_forecast_shows_the_time_it_takes()
    {
        Do(new AddAttachImplement(Drill, DrillImplement, Rear));
        var entry = Assert.Single(Forecast.Run(_farm.Copy()).Of(Drill));
        Assert.Equal((ForecastKind.ChangeImplement, 0, ChangeMs), (entry.Kind, entry.StartMs, entry.EndMs));
    }

    [Fact]
    public void A_copy_made_in_the_middle_of_it_ends_the_same()
    {
        Do(new AddAttachImplement(Drill, DrillImplement, Rear));
        Do(new AddAttachImplement(Cultivator, DrillImplement, Rear));
        _farm.AdvanceTo(MinuteMs);
        var copy = _farm.Copy();
        Assert.Equal(_farm.StateHash(), copy.StateHash());
        _farm.AdvanceTo(HourMs);
        copy.AdvanceTo(HourMs);
        Assert.Equal(_farm.StateHash(), copy.StateHash());
        Assert.Equal(Drill, copy.HolderOf(DrillImplement)?.Id);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("1e999")]
    public void A_time_that_makes_no_sense_is_refused(string seconds)
    {
        var json = File.ReadAllText(ConfigPath).Replace("\"changeSeconds\": 30,", $"\"changeSeconds\": {seconds},");
        var error = Assert.Throws<InvalidDataException>(() => PrototypeConfig.Parse(json, "farm.json"));
        Assert.Contains("'trailer' can't have a negative 'changeSeconds'", error.Message);
    }
}
