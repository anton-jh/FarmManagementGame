namespace FarmGame.Core.Simulation;

/// <summary>The systems with events, in the order their events run when they fall at the same time.</summary>
internal enum EventPhase
{
    Fields,
    Vehicles,
}

/// <summary>Which event goes first when several fall at the same time: by system, then by number within the system. No two handlers share one.</summary>
internal readonly record struct EventOrder(EventPhase Phase, int Number);

/// <summary>Something that has events. It keeps what its next event is about in its own state.</summary>
internal interface IEventHandler
{
    EventOrder Order { get; }

    void Handle(long nowMs);
}

/// <summary>
/// The simulation clock (03, Clock model). Events run one at a time in time order, so each sees the state exactly as
/// all earlier ones left it. The steps the clock is advanced in never affect the result. A handler has at most one
/// event waiting: scheduling another replaces it, so a changed plan leaves nothing behind.
/// </summary>
internal sealed class EventQueue(long nowMs = 0)
{
    /// <summary>More events than this at one instant means they keep scheduling each other without time passing.</summary>
    private const int MaxEventsPerInstant = 1_000_000;

    /// <summary>The ticket tells an event that still counts from one that was replaced or cancelled.</summary>
    private readonly record struct Key(long TimeMs, EventOrder Order, long Ticket) : IComparable<Key>
    {
        public int CompareTo(Key other)
        {
            var byTime = TimeMs.CompareTo(other.TimeMs);
            if (byTime != 0) return byTime;
            var byPhase = ((int)Order.Phase).CompareTo((int)other.Order.Phase);
            if (byPhase != 0) return byPhase;
            var byNumber = Order.Number.CompareTo(other.Order.Number);
            return byNumber != 0 ? byNumber : Ticket.CompareTo(other.Ticket);
        }
    }

    private readonly PriorityQueue<IEventHandler, Key> _events = new();
    private readonly Dictionary<IEventHandler, Key> _next = [];
    private long _tickets;
    private int _eventsAtNow;
    private bool _isStopRequested;

    public long NowMs { get; private set; } = nowMs;

    /// <summary>When the handler's event is, or null if it has none.</summary>
    public long? NextMs(IEventHandler handler) => _next.TryGetValue(handler, out var key) ? key.TimeMs : null;

    /// <summary>Schedules the handler's event at a time that isn't over yet. One at the current time still runs in the same advance.</summary>
    public void Schedule(long timeMs, IEventHandler handler)
    {
        if (timeMs < NowMs) throw new InvalidOperationException($"{handler} scheduled an event at {timeMs} ms, but it is already {NowMs} ms.");
        var key = new Key(timeMs, handler.Order, _tickets++);
        _next[handler] = key;
        _events.Enqueue(handler, key);
    }

    public void Cancel(IEventHandler handler) => _next.Remove(handler);

    /// <summary>Runs every event up to and including <paramref name="ms"/>.</summary>
    public void AdvanceTo(long ms) => Advance(ms, canStop: false);

    /// <summary>
    /// The same, but if an event requests a stop, time stands still once all events of that moment have run. A command
    /// given then comes after all of them, as it does when it is replayed.
    /// </summary>
    /// <returns>Whether it stopped for that.</returns>
    public bool AdvanceToStop(long ms) => Advance(ms, canStop: true);

    /// <summary>Called by an event that <see cref="AdvanceToStop"/> is to stop for.</summary>
    public void RequestStop() => _isStopRequested = true;

    private bool Advance(long ms, bool canStop)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ms, NowMs);
        _isStopRequested = false;
        while (_events.TryPeek(out var handler, out var key) && key.TimeMs <= ms)
        {
            if (canStop && _isStopRequested && key.TimeMs > NowMs) return true;
            _events.Dequeue();
            if (!_next.TryGetValue(handler, out var next) || next.Ticket != key.Ticket) continue;
            _next.Remove(handler);
            MoveTo(key.TimeMs);
            if (++_eventsAtNow > MaxEventsPerInstant)
                throw new InvalidOperationException($"More than {MaxEventsPerInstant} events at {NowMs} ms; the last was for {handler}.");
            handler.Handle(NowMs);
        }
        if (canStop && _isStopRequested) return true;
        MoveTo(ms);
        return false;
    }

    private void MoveTo(long ms)
    {
        if (ms == NowMs) return;
        NowMs = ms;
        _eventsAtNow = 0;
    }
}
