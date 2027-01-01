# Simulation Time and Update Model

## Time scale

- **Speeds (decided, 2027-01-01):** pause, 1×, 10×, 60× (1 min/s) and 600× (10 min/s).
- **Anything faster is a skip (decided, 2027-01-01):** it goes to a time the player chooses, at up to 1 in-game day per real second (Skipping, below).

- **Same result at every speed (decided, 2026-12-23):** a day played in real time ends in exactly the same state as the same day skipped. The simulation never uses coarser steps at higher speeds.

- **Important events pause the game (decided, 2027-01-01):** when something happens that the player may need to react to (combine full, something in the way), the game pauses at that moment, at any speed. This only affects the clock, never the simulation's result. How it works is under Clock model, Interrupting events.

## Skipping (decided, 2027-01-01)

- The player chooses a date and time, or clicks a time in the timeline and confirms it in a menu. The game skips there and pauses.
- It stops early, also paused, at any alert, and where a vehicle begins a wait that has no end in sight, such as for a trailer that never comes. It selects the vehicle and says why.
- It doesn't stop when a vehicle has finished its orders, or for problems that were there when it started.
- **Waits without an end** come from the forecast (07), as the simulation itself can't know. The skip stands still until the forecast is ready. It relies on the forecast's first half and then makes a new one, so a wait has to last at least half the forecast's length to count as endless. One that long stops the skip even if it would end later.
- The player can stop it at any time. The game then stays paused, or goes on at the speed chosen.
- After a skip, resuming goes back to the speed from before it.

## Field passes (decided, 2026-12-23)

A field pass is calculated as a path with known timing, not by moving the vehicle a little every frame.

- **Simulation:** applies the pass's soil effects along the path in the same fixed order at any speed.
- **Renderer:** works out where the vehicle is along the path at the current simulation time and draws it there. It never affects the result.

The prototype has passes of this kind: straight strips across the field's narrowest direction, with timed turns between them, applied in pieces of about 1 m of travel. Time is in integer milliseconds. The tests compare the state after advancing in very different steps.

Only one strip is planned ahead, because other vehicles claim ground too (07, Claiming ground). Each finished strip is an event that brings the field's ground up to date, claims the next strip and schedules its end. A vehicle that follows another job can work a strip more slowly, or wait before it claims the next one (07, Following). Its speed is set when it claims the strip and stays the same to the end. A turn to a strip further away than the one beside it takes longer: the extra distance is driven at the vehicle's speed on fields. When the player breaks a pass off, the vehicle stops where it is. The ground it has finished stays finished, and the rest of its strip can be claimed again.

## No checks between moving vehicles (decided, 2026-12-27)

Moving vehicles are never checked against each other. Vehicles that aren't working pass through each other and through working ones. Working vehicles stay apart because each strip belongs to one vehicle at a time.

Things standing still on a field do block work (07, Blocking). That needs no watching either: it changes only when something stops, leaves or claims a strip, and each of those is an event.

Vehicles that wait in line to unload (07, Unloading in turn) aren't checked against each other either. Their places are worked out again only when one sets off to unload, joins the line or leaves it.

This means no vehicle has to be watched continuously, so all movement can be predicted (see Clock model, Only predictable things).

## Simulation clock vs render clock

The renderer can keep running at about 60 FPS while the simulation advances a long way between frames.

```
Real time
    │
    ▼
Simulation clock
    ├── crop growth
    ├── machinery
    ├── weather
    ├── field state
    ├── contracts
    └── economy
```

The design must avoid "1 real second → thousands or millions of expensive object updates". Expensive work must not be tied to the frame rate.

## Update frequency per system

| System | Possible update frequency |
|---|---|
| Rendering | ~60 Hz |
| Player input | Every frame |
| Field passes | Calculated as a timed path; soil effects apply in a fixed order along it, one strip per event (Clock model) |
| Driving outside field passes | Timed path; events only at transitions such as arrival (Clock model) |
| Vehicle position on screen | Every frame, read from the path (rendering only) |
| Weather | Minutes to hours |
| Soil and crops | One step a day for each field, at midnight (Clock model, The daily step). Field work applies when it happens |
| Farm finances | Daily |
| Contracts | When events happen |
| Economic simulation | Periodic or when events happen |

This points to a **discrete-event or variable-frequency** simulation architecture, where not everything is evaluated on every tick. The clock model below is the design for it.

## Clock model (decided, 2026-12-27)

A discrete-event clock. The queue, player commands, driving, cancelling and re-planning are built. Trips have a constant speed on each surface so far, and driving across a field doesn't change its ground yet. Interrupting events are built, apart from fuel and breakdowns. Numbers in this section are suggested starting points, not decisions (06, question 1).

### Events and time

- The simulation keeps a **priority queue of events**, each stamped with an exact simulation time.
- **Time is an integer:** a `long` counting milliseconds, never a floating-point number. Results must be identical on every run and every machine (multiplayer, 06 question 7).
- **There are no global ticks.** Events are processed one at a time, in time order. Each event sees the world exactly as all earlier events left it.
- **Events at the same time** are ordered by a fixed tie-break: system order, then the number of the field or vehicle. The order is arbitrary but always the same.
- **A field or vehicle has at most one event waiting.** Scheduling another replaces it, so a changed plan leaves no old events behind. That also makes the simulation easy to copy, which the forecast relies on (07).
- **Each system's resolution is fixed in simulation time:** for example weather hourly, soil and crops daily, finances daily, a field pass in pieces of about 1 m. Recurring work is a recurring event. Speed never changes how often a system runs.
- **Between events, state is a function of time.** A vehicle's position is `path.PositionAt(t)`. Fuel is `fuel0 − rate × (t − t0)`. Values that other events read, such as a tank level, are stored this way (value at t0 plus a rate), so a read at any time gives the right answer.

### Advancing each frame

Each frame, the client asks the simulation to advance to a target time, in slices of simulation time. The client watches the frame budget between slices; the simulation never reads the wall clock:

```csharp
// Simulation:
public bool AdvanceToAlert(long target)
{
    isStopRequested = false;
    while (queue.TryPeek(out var e, out var key) && key.Time <= target)
    {
        if (isStopRequested && key.Time > Now) return true;  // everything at this moment is done
        queue.Dequeue();
        if (e.IsReplaced) continue;
        Now = key.Time;
        e.Execute(this);                                     // raising an alert requests a stop
    }
    if (isStopRequested) return true;
    Now = target;
    return false;
}

// Client, each frame:
long target = Math.Min(simulation.Now + (long)(realDtMs * speed), skip?.Reach ?? long.MaxValue);
while (simulation.Now < target && !frame.IsOverBudget) // fall behind, never coarsen
{
    if (!simulation.AdvanceToAlert(Math.Min(target, simulation.Now + slice))) continue;
    Pause();
    break;
}
```

- Advancing to a time where no event falls changes no state. Where the frame boundaries fall therefore has no effect on the result, which is what makes the result the same at every speed.
- Between frames the simulation is always stopped at one consistent instant, `Now`, with no half-finished events.

### Player commands

1. The frame's player commands are applied at `Now`, before advancing.
2. A command that causes something instantly schedules an event at `Now`.
3. The advance then runs that event first: after everything already done at `Now`, before anything later.

- An event can schedule further events at the same instant, and they run in the same advance. A guard is needed against endless chains of zero-time events.
- The simulation time a click lands at depends on the speed. That's expected: the player acted at a different moment of the game. Commands are recorded with their simulation time, so a replay reproduces the result.
- In multiplayer, each command is stamped slightly in the future (`Now` plus network delay) so every machine applies it at the same simulation time.

### Interrupting events

These are the events that pause the game (Time scale, above). Each raises an alert: a full tank without a trailer, something in the way for more than a few minutes, leaving a field with grain, and a wait that only the player can end, such as for a missing implement.

- **Predicted, not polled.** For a constant rate (fuel burn while driving), the crossing time is solved when the activity starts and the event is scheduled there. For a rate that varies in space (yield as a combine moves), each pass piece is computed at its start. A machine stops after the last piece whose grain still fits into its tank, and the event is scheduled there. Pieces are never cut in two.
- **Stopping.** The advance returns once all events at the moment of the interrupting one have run. Nothing later has been applied, so there's nothing to roll back or rerun. A command given at the stop comes after everything at that moment, as it does in a replay.
- **Alerts that a command causes at once** don't pause the game. The player is acting already.
- **Random events** (breakdowns) roll their randomness when they're scheduled. They're then predictable too, and stay deterministic.
- **Every alert pauses the game.** It doesn't go on by itself, and the reason stays on screen until the player goes on.
- **Cancelling.** When a plan changes (the player reroutes, a machine stops), its predicted event is replaced by the new plan's.

### Driving

Movement is never stepped.

- **A trip is planned once:** a path of segments (lines, arcs) with cumulative distances, plus a speed profile (accelerate, cruise, slow for corners, stop) that gives each segment a start time.
- **`PositionAt(t)`** finds the segment by binary search on the start times and computes the position inside it. The renderer calls it every frame. Events call it when they need a position. At high speed the vehicle jumps across the map between frames, which is purely visual.
- **Events only at meaningful transitions:** arrival; predicted crossings such as running out of fuel, which ends the trip if it comes before arrival; and boundaries where something has to happen, such as entering a field. A two-hour road trip can be just two events: depart and arrive.
- **Pieces only where the machine writes to the world.** Road driving writes nothing, so it has no pieces. Field work writes per-pixel soil state, so it's processed in pieces. Driving across a field without working gets pieces too, because wheel traffic compacts the soil (09, §3.3). The pieces apply the ground effects. Position is still a function of time.
- **In field work, each strip schedules the next one,** so timing is planned one strip ahead. Soil-dependent speed (06, question 1) fits this: the timing of a strip's pieces is worked out from the soil ahead when the strip starts. A road trip planned hours ahead can't react like that and is re-planned instead.
- **Pieces aren't events (decided, 2026-12-27).** The ground of a field under work is a function of time, like a vehicle's position. The field applies its finished pieces, in order, when a strip ends, at the end of every advance, and before anything else reads or changes its ground. An event per piece gave the same result but took about five times as long with 50 machines.
- **Re-planning.** Whatever changes a plan (a player command, a breakdown, weather making the field unworkable) is itself an event. It cancels the trip's event, takes `PositionAt(Now)` as the new start, plans a new path and schedules its event.
- **A piece changes the ground once the machine has passed its end.** A machine that stops never changes ground it hasn't reached. The ground under an unfinished piece changes a fraction of a second late. No other machine works there: following jobs claim only strips that are finished (07, Following).

### The daily step (decided, 2026-12-31)

Every field takes its daily step of soil and crops (04, The day) at midnight, but the computing is spread out. Not built yet.

- **The step belongs to midnight.** It closes the day that just ended, using that day's whole weather. It comes after all field work finished by then and before anything else that happens at midnight.
- **Computed over the following frames,** field by field, so midnight never freezes the game.
- **Computed at once where it's needed:** before anything in the simulation reads or changes the field's ground, before the field's next step, and before the state is saved, copied or hashed. Views follow the usual rule: they never trigger it, and compute current values on a copy.
- **The result is the same whenever it's computed.** The day's weather is fixed by midnight, no pixel depends on its neighbours (04), and nothing touches the field in between.
- This spreads the work, but doesn't reduce it. During a skip it still has to fit (09, §5).

### Machines working together

A joint activity, such as a combine unloading into a grain cart, is a segment of its own: "transfer from A to B at X kg/s, starting at t". Both machines refer to it. Its end (cart full or combine empty, whichever comes first) is predicted and scheduled like any other event. The amount moved so far is worked out from the start time, in whole grams, so grain is neither lost nor made. Several combines can fill one trailer together. When one of them starts or stops, or the trailer comes or goes, all the ends are worked out again.

### Only predictable things

The model works only for things that can be predicted. Anything that needs constant watching, such as checking moving vehicles against each other, would fall back to small fixed steps: deterministic, but expensive at high speed. Moving vehicles aren't checked against each other (decided, above), which removes the main case.

### Cost at high speed

- **The total work in one game day is the same at every speed.** To skip a day per second, that work has to fit into one real second. The event queue removes per-frame overhead, not that work.
- **The heaviest expected load** is the per-pixel soil effects of field passes. As a rough figure, one 6 m implement working 10 hours on 0.5 m pixels touches a few million pixels a day. Several machines working at once during a skip will saturate the CPU.
- **Frame budget.** If the advance can't reach its target within the budget (for example 10 ms of a frame), the client stops asking and the next frame continues from `Now`. The effective speed drops; the resolution never does. The UI says when the game runs behind, and shows how far a skip has come. A skip's day per second is a ceiling, not a promise: on a busy farm, about 12 in-game hours per real second is probably enough (2026-12-27).
- **Nothing expensive loops over all entities each frame.** An advance ends with a quick check of each worked field for finished pieces. Idle machines, idle fields and untouched soil cost nothing until an event reaches them. The daily step of soil and crops is the exception: it visits every pixel in a field once a day (09, §5).
