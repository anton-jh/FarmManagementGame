# Farm Management Game — Documentation Index

A 3D farming management/tycoon game written in C# on Godot, seen from a fixed direction. The farm is a real simulated system, not a set of UI values:

- a large, spatially detailed world (possibly based on satellite-style imagery), with all spatial state stored per pixel
- a simulation that runs at anything from real time up to about 1 in-game day per real second
- soil modelled as continuous, layered state instead of discrete flags

The reference point is Farming Simulator, as a baseline to beat on agronomic and mechanical realism. The game is presented as a management game, not a first-person sim.

## Documents

| Doc | Covers |
|---|---|
| 01-architecture | Engine, how the simulation is separated from rendering, layer stack, ECS, headless simulation |
| 02-world-and-map | Raster world, per-pixel spatial state, field objects vs field masks, map files and content, access rules, playable maps, the map editor, large-world cost, look, overlays, interface, camera and level of detail |
| 03-simulation-time | Time scale, field passes, no checks between moving vehicles, simulation clock vs render clock, how often each system updates, the event-queue clock model (driving, player commands, interrupting events, cost at high speed) |
| 04-soil-model | Guide to the soil spec, its load-bearing mechanics, open issues, and a change log for 04a |
| 04a-soil-implement-effects-spec | The full soil spec: state vector, primitives, 19 implements, traffic, natural events, C# schema, validation scenarios, phases |
| 05-roadmap | Current status, the four implementation phases, eventual simulation scope |
| 06-open-questions | Unresolved design-level questions |
| 07-vehicles-and-jobs | Vehicles, implements, how the player plans jobs, driving, vehicles working together, the timeline as a forecast |
| 08-variables-proposal | Basis for the spec that will replace 04a. Mostly a proposal, with some points decided: which soil, crop, weed, disease and weather variables belong in the game, which don't, and how yield is explained to the player |

## Status at a glance

- **Engine:** decided — Godot, in 3D (01).
- **Architecture:** the direction is agreed but not finalized.
- **Multiplayer:** required (01). The networking model is open (06).
- **Simulation clock:** decided — an event queue (03). Moving vehicles are never checked against each other (03).
- **Map source:** decided — players make maps from their own imagery in the map editor (02).
- **Map content and access:** decided — fields, roads, entrances, boundaries and farmyards; vehicles reach fields from a farmyard (02).
- **Fields during play:** decided — one crop per field, and the player can split and join fields (02).
- **Spatial resolution:** decided — all spatial state is per pixel (02). Pixel size and storage layout are open (06).
- **Vehicles and jobs:** decided — the player dispatches every job, there are no drivers, and vehicles work through queues and can share, follow and support each other's work (07).
- **Soil model:** the spec is complete and stored in the project (04a). Open review issues are listed in 04.
- **Implementation:** four phases are planned. None has started. Field work that the player plans runs as a prototype without a soil model (05).
- **Not specified yet:** the crop model (see 06). 08 proposes one, along with changes to the soil model.

## Conventions

- Every topic lives in exactly one doc. Other docs link to it and don't repeat it.
- Items are labelled **Decided**, **Considered** (discussed but not committed) or **Open** (see 06).
- Every edit to 04a is recorded in the change log at the bottom of 04.
- "Summary of previous discussions" is the original source for 01–03 and 05. Its content has been moved into these docs. Where the docs and the summary disagree, the docs win (for example, the summary describes a 2D game on MonoGame with field-level state).
