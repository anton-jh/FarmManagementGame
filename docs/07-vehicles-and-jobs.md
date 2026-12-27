# Vehicles and Jobs

How the player gets field work done: vehicles, implements, jobs and the timeline. None of this is built yet; the prototype plans its own jobs (03, Prototype jobs).

## Principles (decided, 2026-12-27)

- **The player plans and dispatches every job.** This is the core of what the player does. Automation may come later if it's needed.
- **There are no drivers.** Nobody has to be hired, assigned or rested.
- **Implements are separate from tractors.** While attached, an implement counts as part of its tractor, both on the map and in the timeline.
- **Changing implements** is instant. Driving to the implement (at the farmyard or parked elsewhere) and back takes time.
- **Self-propelled machines,** such as combines, are the same kind of vehicle and are planned the same way.
- **The timeline is a forecast,** not a guarantee. What actually happens is still deterministic.
- **Waiting is an entry in the timeline,** like any other work.
- **Wet ground:** each job has a setting for what its vehicles do when the ground becomes unworkable: stop or carry on. It has a default.
- **Field-level conditions,** such as "dry enough", are met when a certain share of the field's area meets them.

## Working together (decided, 2026-12-27)

All of these must be possible, in any combination:

1. **Shared job:** several vehicles with similar implements work on the same job.
2. **Following:** vehicles on different jobs work the same field one after another. The later job may only claim ground the earlier one has finished.
3. **Waiting for completion:** a vehicle waits, as an entry in its timeline, until another job is completely finished before it starts in the same field.

For example, two cultivators share a job, a drill follows them, and a roller waits until the drill is done.

## Queue and jobs (considered, 2026-12-27)

- **Each vehicle owns an ordered queue of steps.** The queue is its row in the timeline.
- **A job belongs to a field.** It holds the work to do, its settings (such as working depth) and the ground that is left. A work step is one vehicle's part in a job.
- **The job outlives its vehicles.** If a vehicle breaks down or is sent elsewhere, the remaining ground stays in the job.

| Step | Ends when |
|---|---|
| Work | No ground is left to claim, and none can become available |
| Change implement | The vehicle has reached the implement and swapped |
| Wait | Its condition is met |
| Drive | The vehicle arrives |

- **Joining:** queueing the same work on another vehicle adds it to the existing job. If the job is finished before a vehicle arrives, the vehicle goes on to its next step.
- **Derived steps:** the player queues the work. The driving and implement changes it needs are worked out from the queue, and again whenever the queue changes.
- **Shared implements:** if two vehicles need the same implement at overlapping times, the later one waits. The timeline shows the clash while planning.
- **Quick to use:** selecting a vehicle and clicking several fields should fill its queue.

### Claiming ground

- A vehicle claims one strip at a time and takes the next when it finishes. Vehicles can join and leave at any time, and different speeds even out.
- Claims happen at simulation events in a fixed order, so the result is deterministic.
- A following vehicle that catches up with the earlier job pauses until more ground is finished.
- Possible first version: only vehicles with the same working width can share a job.

### Waiting

- Conditions can be a time, the state of a field, or a job being finished.
- A waiting vehicle is blocked, even if other work is queued behind the wait.
- A wait can have a time limit, and the player is alerted when it runs out.
- Vehicles can end up waiting for each other. The game warns about this while planning.

### Forecast

- The queues and the work under way are simulation state. Future start and finish times are worked out from them and never stored as truth.
- The forecast uses only what the player could know: the weather forecast, not the coming weather, and no breakdowns the simulation has already rolled.
- Making the forecast never changes simulation state.

### Autonomous vehicles

The vehicles could be autonomous in the game's world. That explains the missing drivers and night work, and sensors would explain how a vehicle knows that a field is dry enough.

## Open

The undecided points are in 06, question 8.
