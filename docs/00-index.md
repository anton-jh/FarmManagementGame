# Farm Management Game — Documentation Index

A 3D farming management/tycoon game written in C# on Godot. The farm is a real simulated system, not a set of UI values:

- a large, spatially detailed world (possibly based on satellite-style imagery), with all spatial state stored per pixel
- a simulation that runs at anything from real time up to 600×, and can skip ahead at about 1 in-game day per real second
- soil modelled as continuous, layered state instead of discrete flags

The reference point is Farming Simulator, as a baseline to beat on agronomic and mechanical realism. The game is presented as a management game, not a first-person sim.

## Documents

| Doc | Covers |
|---|---|
| 01-architecture | Engine, how the simulation is separated from rendering, layer stack, ECS, headless simulation |
| 02-world-and-map | Raster world, per-pixel spatial state, field objects vs field masks, map files and content, access rules, playable maps, the map editor, large-world cost, look, overlays, interface, camera and level of detail |
| 03-simulation-time | Time scale, skipping to a time, field passes, no checks between moving vehicles, simulation clock vs render clock, how often each system updates, the event-queue clock model (driving, player commands, interrupting events, cost at high speed) |
| 04-farming-model | Overview of how weather, soil, crops and field work become yield: what is decided, the core variables, later ones, what is left out, and the acceptance tests |
| 05-roadmap | Current status, the implementation phases, eventual simulation scope |
| 06-open-questions | Unresolved design-level questions |
| 07-vehicles-and-jobs | Vehicles, implements, how the player plans jobs, driving, vehicles working together, the timeline as a forecast |
| 08-weather | Climate of southern Sweden, how daily weather is made, dew, and the forecast |
| 09-soil | Soil state for each pixel, the daily step, field work, traffic, storage and cost |
| 10-crops | One model for cereals, maize, leys, root crops and weeds: sharing light, water and nitrogen, growth, disease, undersowing, cutting and harvest |
| 11-showing-the-player | What the player can see and measure, the job preview, expected yield, the season's story and *What if* |
| 12-evidence | Which numbers have sources, what the throwaway prototype showed, and where it falls short |
| 13-saves | What a saved farm holds, the file, saving and opening |

## Status at a glance

- **Engine:** decided — Godot, in 3D (01).
- **Architecture:** the direction is agreed but not finalized.
- **Multiplayer:** required (01). The networking model is open (06).
- **Simulation clock:** decided — an event queue (03). Moving vehicles are never checked against each other (03).
- **Map source:** decided — players make maps from their own imagery in the map editor (02).
- **Map content and access:** decided — fields, roads, entrances, boundaries and farmyards; vehicles reach fields from a farmyard (02).
- **Fields during play:** decided — one main crop per field plus at most one undersown crop, and the player can split and join fields (02).
- **Spatial resolution:** decided — all spatial state is per pixel (02). Pixel size and storage layout are open (06).
- **Vehicles and jobs:** decided — the player dispatches every job, there are no drivers, and vehicles work through queues and can share, follow and support each other's work (07).
- **Saves:** decided — one portable file per named save (13).
- **Farming model:** specified for review (04, 08–12). Decided: no perfect yield, attention must beat routine, and which variables are in the core (04). The main open points are prices, how hard standing water should be, and computing time (06, question 4).
- **Implementation:** five phases are proposed. None has started. Field work that the player plans runs as a prototype without a soil model (05).
- **Not specified yet:** prices and the rest of the economy.

## Conventions

- Every topic lives in exactly one doc. Other docs link to it and don't repeat it.
- Items are labelled **Decided**, **Considered** (discussed but not committed) or **Open** (see 06).
- `archive/` holds replaced docs: the first soil spec (04, 04a) and the variables proposal (08). They are history, and the other docs win. It also holds the farming prototype behind 12 (`archive/prototype`), which isn't game code.
- "Summary of previous discussions" is the original source for 01–03 and 05. Its content has been moved into these docs. Where the docs and the summary disagree, the docs win (for example, the summary describes a 2D game on MonoGame with field-level state).
