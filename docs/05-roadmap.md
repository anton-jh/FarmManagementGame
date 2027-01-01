# Status and Roadmap

## Current state

- The farming model is specified for review (04, 08–12, 2026-12-29): weather, soil, cereals, maize, leys, undersowing, beet, potatoes, and how it is shown to the player. It replaces the first soil spec, which is in `archive/`. A throwaway prototype has checked its rules (12). None of it is built.
- The overall architecture direction is agreed but not finalized (see 01-architecture).
- **Maps (2026-12-24):** maps hold fields (with islands and several parts), roads, entrances, boundaries and farmyards. The game works out each field's pixels, checks the map (02, Playable maps) and only starts maps without problems.
- **Saves and menus (2026-12-30):** farms are saved to named files that work on any computer (13). A main menu starts farms on the player's maps and opens saves.
- **3D view (2026-12-26):** the game shows the map in 3D, with hills, roads, a river, woods, hedges and buildings. The camera pans, zooms, turns and tilts, and overlays show ground cover and height. The light follows the time of day and the season, with lamps on vehicles and barns at night (2026-12-31). Fields, farmyards, vehicles and implements have windows, and a timeline shows the forecast.
- **Field work prototype (2026-12-27):** the farm starts with a combine, a tractor and one of each implement, and the player can add more. The player fills the vehicles' queues: work on a field, attaching or detaching an implement, a wait, a drive to the farmyard, or emptying grain there. Implements can be left on fields and fetched, and trailers can wait there with their tractor. Tractors can support a harvest, taking the grain from the combines to the farmyard. Vehicles take turns to unload there and wait in line on the road. The farm stands still until then. Several vehicles can work on the same job at once, and a job can follow another over the same field. All jobs of a field can be copied to another one, with their vehicles. Vehicles find their own way there, wait at the entrance until the field is ready, and leave it when they are done. They follow timed paths and change the ground pixel by pixel, at any speed up to 600×, or while the game skips to a time at up to 1 day per second. A drilled field grows by itself. Each pixel holds only a ground cover (stubble, cultivated, drilled, young crop, ripe crop). This stands in for the soil and crop models and will be replaced by them. A combine puts the grain it cuts into its tank and empties that into a trailer on the field. Without one it stops, with an alert. Alerts pause the game and stop a skip (03). What stands on a field blocks the work there. The yield is the same everywhere. The vehicles, implements, tanks, yield, speeds, driving weights and growing times are placeholders in `src/FarmGame.Client/data/prototype-farm.json`.
- **Not built yet:** fuel and breakdowns (03, Interrupting events), the waits listed below, damage to crops that are driven through, moving headers on trailers, splitting and joining fields during play (02), and the map editor's user interface.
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
   - Menus of orders around the pointer, with a grid and a timeline for the jobs of a field. Built (2026-12-30).

With no fixed place in this order:

- Waiting for the state of a field, once there is weather and soil moisture.
- Time limits on waits, once things can go differently from the forecast.

## Speed

Goal: about 12 in-game hours per real second is enough, also with many vehicles. That is half the speed of a skip (03), so skipping takes longer on a very busy farm.

Measured on 2026-12-29 on the development PC with `tools/FarmGame.Bench`, on the placeholder map without a soil model:

| Farm | 12 in-game hours | Longest frame while skipping | Forecast |
|---|---|---|---|
| 5 vehicles, a job each | 0.18 s | 47 ms | 0.5 s |
| 50 vehicles, a job each | 1.2 s | 270 ms | 1.2 s |
| 50 vehicles, 5 on each job | 2.8 s | 460 ms | 3.1 s |
| 50 vehicles, 2 on each job, up to 3 jobs following each other | 2.1 s | 410 ms | 2.9 s |
| 5 vehicles, 2 combines on each job and 2 tractors supporting | 0.6 s | 84 ms | 1.0 s |
| 50 vehicles, 5 on each job and 20 tractors supporting | 3.7 s | 770 ms | 3.9 s |
| The same, with others right behind the harvests | 3.6 s | 440 ms | 3.7 s |

- Without support, the combines stop once their tanks are full, so 20 of the 50 vehicles stand still most of the time.
- 50 vehicles sharing jobs miss the goal, with or without following, and most of all with support. Most of the time goes to finding routes. This is accepted until there is a soil model to measure with.
- Measure again after any change to driving, jobs or routes.

Saving, measured the same way on 2026-12-30, with 5 and with 50 vehicles at work:

| Step | Time |
|---|---|
| Capturing the farm, which holds up the game | 2.5 ms |
| Writing the file, in the background | 30 ms |
| Opening it, without building the 3D view | 0.4 s |

- The file is 0.9 MB.

## Implementation phases (considered, 2026-12-29)

These replace the four phases of the first soil spec. Each one is playable, and explained to the player from the start. The tests are the numbered acceptance tests in 04.

| Phase | Adds | Unlocks tests |
|---|---|---|
| 1. **One crop, explained** | Weather and forecast, soil water, tilth, compaction, winter wheat, the season's story, spade test, job preview | 3, 4, 6, 23 |
| 2. **Reasons to choose** | Nitrogen and how much each field releases, pH and lime, residue, weeds, leaf disease, falling over, spring barley, grain moisture and dew, cost | 1, 2, 5, 15–17 |
| 3. **Grass** | Undersowing, leys, catch crops, mowing, drying and collecting | 7–11, 14 |
| 4. **Row crops** | Sugar beet, maize and potatoes: lifting, chopping, blight, sick ground, heaps | 12, 13, 18–22 |
| 5. **Later variables** | A few at a time (04, Later variables) | – |

- Next: a plan for phase 1, with its speed measured from the start (09, §5).
- *Attention beats routine* and the two properties after it (04) can first be tested in phase 2, when there is something to notice.
- The other properties that must always hold are tested from phase 1.

## Eventual simulation scope

Beyond "plant → wait → harvest", the model is meant to eventually cover:

- different crops and crop growth
- field conditions and field productivity
- operations: cultivation, sowing, fertilizing, spraying, harvesting
- weather and time of year
- machinery
- costs, yield and farm economics

None of these phases or scope items has been placed on a schedule yet.
