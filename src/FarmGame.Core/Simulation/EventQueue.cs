namespace FarmGame.Core.Simulation;

/// <summary>The systems with events, in the order their events run when they fall at the same time.</summary>
internal enum EventPhase
{
    FieldWork,
    Planning,
}

/// <summary>Which event goes first when several fall at the same time: by system, then by number within the system.</summary>
internal readonly record struct EventOrder(EventPhase Phase, int Number);

/// <summary>Something that has events. It keeps what the event is about in its own state.</summary>
internal interface IEventHandler
{
    EventOrder Order { get; }

    void Handle(long nowMs);
}

/// <summary>
/// The simulation clock (03, Clock model). Events run one at a time in time order, so each sees the state exactly as
/// all earlier ones left it. The steps the clock is advanced in never affect the result.
/// </summary>
internal sealed class EventQueue
{
    /// <summary>More events than this at one instant means they keep scheduling each other without time passing.</summary>
    private const int MaxEventsPerInstant = 1_000_000;

    /// <summary>The scheduling order comes last, so it only decides between events of the same handler.</summary>
    private readonly record struct Key(long TimeMs, EventOrder Order, long Sequence) : IComparable<Key>
    {
        public int CompareTo(Key other)
        {
            var byTime = TimeMs.CompareTo(other.TimeMs);
            if (byTime != 0) return byTime;
            var byPhase = ((int)Order.Phase).CompareTo((int)other.Order.Phase);
            if (byPhase != 0) return byPhase;
            var byNumber = Order.Number.CompareTo(other.Order.Number);
            return byNumber != 0 ? byNumber : Sequence.CompareTo(other.Sequence);
        }
    }

    private readonly PriorityQueue<IEventHandler, Key> _events = new();
    private long _scheduled;
    private int _eventsAtNow;

    public long NowMs { get; private set; }

    /// <summary>Schedules an event at a time that isn't over yet. One at the current time still runs in the same advance.</summary>
    public void Schedule(long timeMs, IEventHandler handler)
    {
        if (timeMs < NowMs) throw new InvalidOperationException($"{handler} scheduled an event at {timeMs} ms, but it is already {NowMs} ms.");
        _events.Enqueue(handler, new Key(timeMs, handler.Order, _scheduled++));
    }

    /// <summary>Runs every event up to and including <paramref name="ms"/>.</summary>
    public void AdvanceTo(long ms)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ms, NowMs);
        while (_events.TryPeek(out var handler, out var key) && key.TimeMs <= ms)
        {
            _events.Dequeue();
            MoveTo(key.TimeMs);
            if (++_eventsAtNow > MaxEventsPerInstant)
                throw new InvalidOperationException($"More than {MaxEventsPerInstant} events at {NowMs} ms; the last was for {handler}.");
            handler.Handle(NowMs);
        }
        MoveTo(ms);
    }

    private void MoveTo(long ms)
    {
        if (ms == NowMs) return;
        NowMs = ms;
        _eventsAtNow = 0;
    }
}
