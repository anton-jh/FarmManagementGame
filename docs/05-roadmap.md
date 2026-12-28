# Status and Roadmap

## Current state

- The soil simulation spec is complete and stored in the project (04a). It includes the design, the C# configuration schema (§7) and the ten validation scenarios (§8). Issues found in review are listed in 04-soil-model.
- The overall architecture direction is agreed but not finalized (see 01-architecture).
- **Maps (2026-12-24):** maps hold fields (with islands and several parts), roads, entrances, boundaries and farmyards. The game works out each field's pixels, checks the map (02, Playable maps) and only starts maps without problems.
- **3D view (2026-12-26):** the game opens the placeholder map in 3D, with hills, roads, a river, woods, hedges and buildings. The camera pans and zooms, and overlays show ground cover and height. Fields, farmyards, vehicles and implements have windows, and a timeline shows the forecast.
- **Field work prototype (2026-12-27):** the farm starts with a combine, a tractor and one of each implement, and the player can add more. The player fills the vehicles' queues: work on a field, attaching or detaching an implement, a wait, a drive to the farmyard, or emptying grain there. Implements can be left on fields and fetched, and trailers can wait there with their tractor. Tractors can support a harvest, taking the grain from the combines to the farmyard. The farm stands still until then. Several vehicles can work on the same job at once, and a job can follow another over the same field. Vehicles find their own way there, wait at the entrance until the field is ready, and leave it when they are done. They follow timed paths and change the ground pixel by pixel, at any speed from paused to 1 day per second. A drilled field grows by itself. Each pixel holds only a ground cover (stubble, cultivated, drilled, young crop, ripe crop). This stands in for the soil and crop models and will be replaced by them. A combine puts the grain it cuts into its tank and empties that into a trailer on the field. Without one it stops, with an alert. What stands on a field blocks the work there. The yield is the same everywhere. The vehicles, implements, tanks, yield, speeds, driving weights and growing times are placeholders in `src/FarmGame.Client/data/prototype-farm.json`.
- **Not built yet:** slowing the game down when something happens (03, Interrupting events), the waits listed there, damage to crops that are driven through, moving headers on trailers, splitting and joining fields during play (02), the main menu, choosing a map, and the map editor's user interface.
- Progress on the implementation phases is not recorded yet. Update this section as the phases move.

## Next steps: vehicles and jobs (decided, 2026-12-27)

In this order (design in 03, Clock model, and 07):

1. The event-queue clock, with the prototype's field work moved onto it. Built (2026-12-27).
2. Player-made queues for single vehicles, with driving between fields. Built (2026-12-27).
3. Implements as separate things, which the player attaches and detaches. Several per vehicle, combine headers, and jobs as single passes over a field. Built (2026-12-27).
4. Shared jobs, and waits for a time or a job. Built (2026-12-28).
5. Following. Built (2026-12-28).
6. Trailers, support jobs and blocking, in three parts:
   - Grain, tanks and emptying at the farmyard. Built (2026-12-28).
   - Trailers on fields, and blocking. Built (2026-12-28).
   - Support jobs. Built (2026-12-28).
7. Giving orders (02):
   - Orders that replace the queue or go first or last, and leaving any implement on a field, in the simulation. Built (2026-12-28).
   - Field labels, and one right-click menu for vehicles. Built (2026-12-28).
   - The 3D preview in the vehicle's window. Built (2026-12-28).
   - Dragging vehicles and implements. Built (2026-12-28).
   - The planning view, which replaces the queue's controls in the vehicle's window. Built (2026-12-28).

With no fixed place in this order:

- Waiting for the state of a field, once there is weather and soil moisture.
- Time limits on waits, once things can go differently from the forecast.

## Speed

Goal: about 12 in-game hours per real second is enough, also with many vehicles. That is half the highest game speed (03), so a very busy farm may fall behind there.

Measured on 2026-12-29 on the development PC with `tools/FarmGame.Bench`, on the placeholder map without a soil model and with the game open:

| Farm | 12 in-game hours | Longest frame at 1 day per second | Forecast |
|---|---|---|---|
| 5 vehicles, a job each | 0.16 s | 39 ms | 0.4 s |
| 50 vehicles, a job each | 0.95 s | 205 ms | 1.0 s |
| 50 vehicles, 5 on each job | 2.1 s | 370 ms | 2.3 s |
| 50 vehicles, 2 on each job, up to 3 jobs following each other | 1.6 s | 285 ms | 2.1 s |
| 5 vehicles, 2 combines on each job and 2 tractors supporting | 0.6 s | 69 ms | 0.9 s |
| 50 vehicles, 5 on each job and 20 tractors supporting | 3.2 s | 600 ms | 3.5 s |
| The same, with others right behind the harvests | 3.4 s | 620 ms | 3.5 s |

- Without support, the combines stop once their tanks are full, so 20 of the 50 vehicles stand still most of the time.
- 50 vehicles sharing jobs miss the goal, with or without following, and most of all with support. Most of the time goes to finding routes. This is accepted until there is a soil model to measure with.
- Measure again after any change to driving, jobs or routes.

## Implementation phases (spec §9)

1. **The spine.**
   - Systems: moisture, `relDensity` (L0–L2), `aggregateSize`, the transfer matrix, the workability curve.
   - Implements: plough, disc, power harrow, roller, drill.
2. **Biology.**
   - Systems: weed seedbank by depth, dormancy break, residue pools, nitrogen.
   - Adds the stale-seedbed loop.
3. **Long game.** Organic matter, earthworms, cementation, freeze–thaw, structural fragility, controlled traffic farming.
4. **Information economy.** Soil sampling, penetrometer, yield maps, variable-rate application.

Which validation scenarios each phase unlocks:

- The spec says Phase 1 unlocks scenarios 1, 3 and 5, and Phase 2 adds scenarios 2 and 6.
- The Phase 1 claim doesn't hold as written (see 04-soil-model, Contradictions).

The spec's phase list differs from the earlier notes in three ways:

- Cementation and earthworms are in Phase 3.
- The penetrometer is in Phase 4.
- Phase 1 names a starter set of implements.

## Eventual simulation scope

Beyond "plant → wait → harvest", the model is meant to eventually cover:

- different crops and crop growth
- field conditions and field productivity
- operations: cultivation, sowing, fertilizing, spraying, harvesting
- weather and time of year
- machinery
- costs, yield and farm economics

None of these phases or scope items has been placed on a schedule yet.
