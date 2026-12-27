# Status and Roadmap

## Current state

- The soil simulation spec is complete and stored in the project (04a). It includes the design, the C# configuration schema (§7) and the ten validation scenarios (§8). Issues found in review are listed in 04-soil-model.
- The overall architecture direction is agreed but not finalized (see 01-architecture).
- **Maps (2026-12-24):** maps hold fields (with islands and several parts), roads, entrances, boundaries and farmyards. The game works out each field's pixels, checks the map (02, Playable maps) and only starts maps without problems.
- **3D view (2026-12-26):** the game opens the placeholder map in 3D, with hills, roads, a river, woods, hedges and buildings. The camera pans and zooms, and overlays show ground cover and height. Fields and vehicles have windows, and a timeline shows the forecast.
- **Field work prototype (2026-12-27):** the player fills the queues of five vehicles: work on a field, attaching or detaching an implement, or a drive to the farmyard. The farm stands still until then. Vehicles find their own way there, wait at the entrance until the field is ready, and leave it when they are done. They follow timed paths and change the ground pixel by pixel, at any speed from paused to 1 day per second. A drilled field grows by itself. Each pixel holds only a ground cover (stubble, cultivated, drilled, young crop, ripe crop). This stands in for the soil and crop models and will be replaced by them. The vehicles, implements, speeds, driving weights and growing times are placeholders in `src/FarmGame.Client/data/prototype-farm.json`.
- **Not built yet:** steps 3 to 6 below, damage to crops that are driven through, splitting and joining fields during play (02), the main menu, choosing a map, and the map editor's user interface.
- Progress on the implementation phases is not recorded yet. Update this section as the phases move.

## Next steps: vehicles and jobs (decided, 2026-12-27)

In this order (design in 03, Clock model, and 07):

1. The event-queue clock, with the prototype's field work moved onto it. Built (2026-12-27).
2. Player-made queues for single vehicles, with driving between fields. Built (2026-12-27); not yet seen running.
3. Implements as separate things, which the player attaches and detaches. Built for one implement per tractor (2026-12-27); not yet seen running. Next are several implements per vehicle and combine headers that come off (07, Implements), before step 4.
4. Shared jobs, blocking and waits.
5. Following.
6. Trailers and support jobs.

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
