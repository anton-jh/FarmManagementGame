# Open Questions

These are design-level questions the material raises but doesn't answer. Issues inside the soil spec itself (broken references, contradictions, gaps) are listed in 04-soil-model.

## 1. Simulating across the whole speed range

Decided (2026-12-23), all in 03-simulation-time: the game runs at anything from real time up to a maximum of about 1 in-game day per real second, the result is the same at every speed, and a field pass is calculated as a path with known timing. What remains open:

- **Speed control:** fixed steps or a continuous setting? If steps, which ones?
- **Events in the middle of a tick:** how does the simulation stop at the right moment when something happens that the player may need to act on or know about (combine full, machine out of fuel)? Options:
  - rerun the tick from its start up to the event;
  - process everything within a tick in time order and stop at the event, so nothing after it has been applied.
- **Events that lower time acceleration (03):** which events count, what speed does the game drop to, does it speed up again by itself, and whose events count in multiplayer (question 7)?
- **Soil-dependent speed (possible later addition):** the vehicle slows down in heavy or wet soil. Until then, timing comes from vehicle and implement data alone.
- **Granularity:** how long is one piece of a pass, the unit whose soil effects are applied together?
- **Movement outside field passes:** does road transport and other driving use timed paths too?

(03-simulation-time)

## 2. Pixel size and per-pixel storage

Decided (2026-12-04): all spatial state is per pixel, and one `SoilCell` is one pixel (02-world-and-map). What remains open:

- **Pixel size in metres.** This sets both memory use and how fine effects like subsoiler striping (§4.2) and tramlines can be.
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

Will an ECS be used at all? If so, which library (MonoGame.Extended or another), and which systems will be entities?

(01-architecture)

## 6. Map source

"Satellite-image-style" could mean derived from real satellite imagery or procedurally generated to look like it. Which is intended?

(02-world-and-map)

## 7. Multiplayer networking model

Multiplayer is a requirement (01-architecture), but how it works isn't decided.

- **What is synchronised:** player commands, with every machine running the same simulation, or simulation state sent from a host? Sending only commands requires bit-identical results on every machine. Sending state has to cope with the per-pixel data sizes in question 2.
- **Session shape:** co-op on one farm, separate farms in one world, or both? How many players?
- **Time control:** who sets the game speed, anywhere from real time to the maximum (question 1)?
- **Joining and reconnecting:** how does a player get the current world state?
