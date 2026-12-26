# Architecture

## Decided

- **Engine:** Godot 4.8 with C#, targeting .NET 10, on the branch `godot-3d` (2026-12-26). It is a trial of the game in 3D: if it works out the branch replaces `main`, which still has the MonoGame version.
- **No editor work:** scenes, models, materials and UI are made in code and text files. The Godot editor isn't needed to build or run the game.
- **Platforms:** desktop. Windows is tested; Linux and macOS are meant to work but haven't been tried.
- **Project split** (2026-12-23): `FarmGame.Core` holds the world and simulation and doesn't reference Godot, so it runs headless. `FarmGame.Editing` holds the map editor's edits, also without Godot. `FarmGame.Client` is the Godot app (rendering, input, UI). `FarmGame.Tests` holds the tests. See the README for the layout.
- **The simulation is authoritative.** The client visualises the simulation's state and handles player input.
- **The simulation doesn't depend on rendering.** It shouldn't care whether a field is visible, zoomed out, off-screen, drawn in high detail, drawn as a simple coloured polygon, or not drawn at all. Drawing or inspecting a pixel never changes simulation state (2026-12-23).
- **Multiplayer is a requirement** (2026-12-23). The networking model is open (see 06, question 7).
- **Configuration-driven (data over code):** simulation parameters live in data files, not in code.
- **All spatial state is per pixel** (2026-12-04). See 02-world-and-map.

## Core principle

> Don't make the simulation operate at the same granularity or frequency as the renderer.

The world stores its spatial state per pixel whatever the renderer is showing. Systems don't update that state on the renderer's schedule: each runs only as often as it needs to. See 02-world-and-map for space and 03-simulation-time for time.

## Layer stack

```
Game / UI
   │
Rendering (Godot)
   │  visualises
World State   — map, per-pixel layers, fields, terrain, vehicles, buildings
   │
Simulation    — time, crops, weather, field operations, economy, machinery
```

## How the ground is drawn

- The ground layer is split into tiles of 256 × 256 pixels. Each tile has a revision that goes up when a pixel in it, or right beside it, is written.
- The client keeps one small texture per tile and sends it again only when the revision has changed, at most 24 tiles a frame.
- The terrain shader turns the pixels into blended ground colours, or into an overlay (02, Overlays). The crop shader reads the same textures, so nothing is rebuilt when crops grow or are cut.
- The ground, crop and scenery shaders share one include that decides where the overlay shows and where the real ground does.
- Noise textures and each pixel's distance from its field's edge are worked out once when a map opens.
- The depth prepass is off. With it on, models with a transform were drawn with holes (seen on an AMD RX 6750 XT; the cause isn't known).

## Running without rendering

Because the simulation is separate from rendering, it can run with no rendering at all. That helps with:

- fast-forwarding
- saving and loading
- testing and automated simulation tests
- economic balancing
- AI and farm-management systems

## Considered

### ECS (Entity Component System)

Candidates for ECS are things that exist in large numbers and need spatial or behavioural simulation: vehicles, implements, workers, animals, crops, objects and buildings.

Not everything has to be an entity. A field object holds only field-wide data (identity, ownership, contracts, its mask) and probably fits better as a conventional domain object. Its spatial state lives in the per-pixel layers, not on the object.

### Possible module split (not finalized)

```
Game
├── Simulation   — Farm, Fields, Crops, Economy, Weather, Time
├── World        — Spatial data (per-pixel layers), Terrain, Map
├── Entities     — Vehicles, Equipment, Workers
└── Rendering    — Camera, Map renderer, Entity renderer, UI
```
