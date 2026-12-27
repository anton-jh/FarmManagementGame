using FarmGame.Core.Simulation;

namespace FarmGame.Tests.Simulation;

public sealed class EventQueueTests
{
    private sealed class Handler(string name, EventOrder order, Action<string, long> onEvent) : IEventHandler
    {
        public EventOrder Order => order;

        public void Handle(long nowMs) => onEvent(name, nowMs);

        public override string ToString() => name;
    }

    private readonly EventQueue _events = new();
    private readonly List<(string Name, long Ms)> _ran = [];

    private Handler Logger(string name, EventPhase phase = EventPhase.FieldWork, int number = 0) => new(name, new EventOrder(phase, number), (n, ms) => _ran.Add((n, ms)));

    [Fact]
    public void Events_run_in_time_order_at_their_own_time()
    {
        var handler = Logger("a");
        foreach (var ms in new long[] { 30, 10, 20 }) _events.Schedule(ms, handler);
        _events.AdvanceTo(100);
        Assert.Equal([("a", 10), ("a", 20), ("a", 30)], _ran);
        Assert.Equal(100, _events.NowMs);
    }

    [Fact]
    public void An_advance_includes_its_end_and_nothing_later()
    {
        var handler = Logger("a");
        _events.Schedule(10, handler);
        _events.Schedule(11, handler);
        _events.AdvanceTo(10);
        Assert.Equal([("a", 10)], _ran);
    }

    [Fact]
    public void Events_at_the_same_time_run_by_system_then_number_whatever_order_they_were_scheduled_in()
    {
        var handlers = new[] { Logger("field 1", number: 1), Logger("field 2", number: 2), Logger("planner", EventPhase.Planning) };
        foreach (var order in new int[][] { [0, 1, 2], [2, 1, 0], [1, 2, 0] })
        {
            _ran.Clear();
            var at = _events.NowMs + 5;
            foreach (var i in order) _events.Schedule(at, handlers[i]);
            _events.AdvanceTo(at);
            Assert.Equal(["field 1", "field 2", "planner"], _ran.Select(r => r.Name));
        }
    }

    [Fact]
    public void An_event_scheduled_at_the_current_time_runs_in_the_same_advance()
    {
        var second = Logger("second", EventPhase.Planning);
        _events.Schedule(10, new Handler("first", new EventOrder(EventPhase.FieldWork, 0), (_, ms) => _events.Schedule(ms, second)));
        _events.AdvanceTo(10);
        Assert.Equal([("second", 10)], _ran);
    }

    [Fact]
    public void An_event_in_the_past_is_refused()
    {
        _events.AdvanceTo(10);
        var error = Assert.Throws<InvalidOperationException>(() => _events.Schedule(9, Logger("a")));
        Assert.Equal("a scheduled an event at 9 ms, but it is already 10 ms.", error.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => _events.AdvanceTo(9));
    }

    [Fact]
    public void Events_that_never_let_time_pass_are_stopped()
    {
        Handler? handler = null;
        handler = new Handler("loop", new EventOrder(EventPhase.FieldWork, 0), (_, ms) => _events.Schedule(ms, handler!));
        _events.Schedule(5, handler);
        Assert.Contains("at 5 ms; the last was for loop", Assert.Throws<InvalidOperationException>(() => _events.AdvanceTo(5)).Message);
    }
}
