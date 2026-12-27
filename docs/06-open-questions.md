# Open Questions

These are design-level questions the material raises but doesn't answer. Issues inside the soil spec itself (broken references, contradictions, gaps) are listed in 04-soil-model.

## 1. Simulating across the whole speed range

Decided (2026-12-23), all in 03-simulation-time: the game runs at anything from real time up to a maximum of about 1 in-game day per real second, the result is the same at every speed, a field pass is calculated as a path with known timing, and moving vehicles are never checked against each other.

Decided (2026-12-27): a discrete-event clock (03, Clock model). It answers several questions that were open here:

- **Events in the middle of a tick:** there are no ticks. Events run one at a time in time order, and the clock stops right after an interrupting event, so nothing later has been applied. Of the two options listed earlier (rerun the tick up to the event, or process in time order and stop at it), this is the second.
- **Movement outside field passes:** road transport and other driving use timed paths too, with events only at transitions such as arrival.
- **Changes while a pass is under way:** the cause is an event, and the machine re-plans from its current position.
- **Soil-dependent speed (possible later addition):** the vehicle slows down in heavy or wet soil. Under the clock model the timing of a strip's pieces would be worked out from the soil ahead when the strip starts. Until then, timing comes from vehicle and implement data alone.

What remains open:

- **Speed control:** fixed steps or a continuous setting? Under the clock model both give the same result, so it's a UI and multiplayer choice. Steps suggested in discussion: pause, 1×, 10×, 60×, 360×, 3,600×, 86,400×.
- **Events that lower time acceleration (03):** which events count, and what each does (suggested: notify only, drop to 1×, or pause, set per event type by the player)? Does the game speed up again by itself (suggested: not by default)? Whose events count in multiplayer (question 7)?
- **Granularity:** how long is one piece of a pass, the unit whose soil effects are applied together? Suggested starting point: about 1 m of travel, or one pixel row.
- **Frame budget:** how much of each frame the simulation may use before it falls behind the requested speed. Suggested: about 10 ms.
- **Time unit:** suggested: integer milliseconds.

(03-simulation-time)

## 2. Pixel size and per-pixel storage

Decided (2026-12-04): all spatial state is per pixel, and one `SoilCell` is one pixel (02-world-and-map). What remains open:

- **Pixel size in metres.** 1 m is being tried in the prototype. This sets both memory use and how fine effects like subsoiler striping (§4.2) and tramlines can be.
- **Storage layout.** One world-wide layer, chunks/tiles, or data only under field masks? One struct per pixel, or one array per variable?

Rough scale, from the structs in spec §1.2–1.3: one cell holds 54 four-byte values (10 floats per layer × 4 layers, plus 13 cell-wide floats and the tick), which is 216 bytes. That leaves out the per-species weed seed and rhizome arrays and any object overhead, so the real figure is higher.

| Pixel size | Pixels per km² | Soil data per km² (scalar fields only) |
|---|---|---|
| 2 m | 250,000 | ~54 MB |
| 1 m | 1,000,000 | ~216 MB |
| 0.5 m | 4,000,000 | ~864 MB |

Crop state per pixel will add to this once the crop model exists (question 4).

## 3. When and how soil state is brought up to date

`SoilCell.lastUpdatedTick` (spec §1.3) points to lazy integration: each cell is brought up to date only when needed.

Decided (2026-12-23): drawing or inspecting a pixel never triggers the catch-up (01-architecture). A view that needs current values computes them on a copy. What remains open:

- What triggers the catch-up: an implement pass, soil sampling done as a player action, a daily sweep?
- Some events count individually: freeze–thaw fires on each crossing of the freezing point (§6.1), wet–dry cycling counts full cycles (§6.2), capping depends on rain intensity (§6.3). How does a lazily updated cell account for those events over the elapsed period without replaying the weather history?

## 4. Crop model

Most validation scenarios end in emergence, rooting, drought stress or yield. No doc in the project specifies crop growth or how it reads soil state.

- Is that a separate spec still to be written?
- Which soil values does the crop model consume?
- Crop state is per pixel (02). How is it brought up to date without updating every pixel every tick?

## 5. ECS adoption

Will an ECS be used at all? If so, which library, and which systems will be entities?

(01-architecture)

## 6. Map source

Decided (2026-12-24): players make maps from their own imagery in the map editor; the game has no generated maps (02-world-and-map, Map source).

## 7. Multiplayer networking model

Multiplayer is a requirement (01-architecture), but how it works isn't decided.

- **What is synchronised:** player commands, with every machine running the same simulation, or simulation state sent from a host? Sending only commands requires bit-identical results on every machine. Sending state has to cope with the per-pixel data sizes in question 2. The clock model in 03 suits sending commands: each command is stamped with a simulation time slightly in the future and enters every machine's event queue.
- **Session shape:** co-op on one farm, separate farms in one world, or both? How many players?
- **Time control:** who sets the game speed, anywhere from real time to the maximum (question 1)?
- **Joining and reconnecting:** how does a player get the current world state?

## 8. Vehicles and jobs

Decided (2026-12-27): how the player plans jobs, and how vehicles queue, share, follow and support work (07-vehicles-and-jobs). Fields hold one crop, and the player can split and join them during play (02, Fields during play). What remains open:

- **Planning in the interface:** besides selecting a vehicle and clicking fields (07), two more ideas:
  - **Field first:** select a field and choose the work. The game shows the earliest free slot in the timeline, and the player confirms or drags it.
  - **Dragging:** drag a job in the timeline to move it or give it to another vehicle.
- **Working speed:** following vehicles slow down. Does speed change what an implement does to the soil? The spec's schema has a reference speed (04a §7), but no formula uses it. This depends on which implement types are added.
- **Several implements on one tractor** (07, Implements):
  - **Order:** is "the order they are attached" the order on the tractor from front to back, or the order the player attached them in? Front to back is suggested: the ground meets them in that order.
  - **Which ones work:** does a job use every implement attached, or only those of the kinds it asks for? With a harrow and a seeder on, one pass should be able to do both.
  - **Different widths:** how far apart are the strips? Suggested: the narrowest working implement's width.
- **Wet ground (put off, 2026-12-27):** what vehicles do when the ground becomes unworkable during a job. The idea is a setting on the job with a default.
- **Share of the field** that has to meet a condition: which share?

## 9. Weather

The soil spec needs weather (04a §6), and the timeline should show a forecast. No doc specifies how weather is simulated or how sure a forecast is. The timeline shows no weather until there is a simulation behind it.
