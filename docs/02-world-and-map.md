# World and Map

## Raster world (considered)

The world would be built on a satellite-image-style map. It would be one large rasterised world instead of a conventional grid with a handful of discrete tiles:

```
World
 ├── terrain
 ├── fields
 ├── roads
 ├── boundaries
 ├── vegetation
 └── other spatial information
```

This gives very high resolution without making every visible thing an individual game entity. It suits agriculture, where much of the state is spatial:

- field boundaries
- crop coverage and growth stages
- soil state
- cultivated and harvested areas
- field work
- terrain

Instead of storing "field #7 is 63% cultivated", the game stores *where* the cultivation has happened.

## Spatial state is per pixel (decided, 2026-12-04)

All spatial simulation state — soil, crop, field work — is stored per pixel. Nothing spatial is collapsed to a single value for the whole field.

- In the soil spec, one `SoilCell` (04a §1.3) is one pixel.
- Pixel-resolution mechanics in the spec (subsoiler striping §4.2, headland compaction §5.3, tramlines §5) depend on this.

Earlier notes ("Summary of previous discussions") considered keeping field-level state plus masks, with raster work only when needed, to keep costs down. That option is rejected. The cost concern is handled by *when* pixels are updated, not by storing less per pixel (see Large-world cost below).

Still open: the size of a pixel in metres, and how the per-pixel data is laid out in memory (see 06, question 2).

## Fields: what a field is vs where it is

A field is still a simulation object, but it holds only what belongs to the field as a whole. Everything spatial lives in the per-pixel layers.

```
Field
 ├── identity (name, ID)
 ├── ownership / rental, contracts
 └── spatial mask
```

- The **field object** answers "what is this field?": its logical and business properties.
- The **mask** answers "where is this field?": which map pixels belong to it.
- Soil properties, crop state and yield potential are **not** stored on the field object. Any field-wide figure (average yield, area worked) is derived from the pixels under the mask.

## Large-world cost

A naive approach multiplies four large numbers:

```
huge map × many pixels × many simulation properties × many ticks
```

Per-pixel storage keeps the first three. The fourth is what has to be cut: pixels must not all be updated on every tick.

- **Soil:** each cell is brought up to date only when needed, using `lastUpdatedTick` (04a §1.3). What triggers the catch-up is open (06, question 3).
- **Crops:** how crop state is updated per pixel belongs to the crop model, which isn't specified yet (06, question 4).

This matters most at high time acceleration (see 03-simulation-time).

## Map files (2026-12-23)

A map is a `map.json` (name, image path, `metresPerPixel`) and an image. The image's pixel grid is the world's pixel grid. Its size sets the world size. The renderer splits the image into GPU tiles, so the map can be bigger than the largest texture the GPU allows. Format details are in the README.

## Map source (decided, 2026-12-24)

Maps are made by players from their own imagery, in the map editor. The game ships no maps and has no generated maps. Each player's maps live in a per-user maps folder, one folder per map (README). The procedurally generated placeholder map is a development tool only.

## Camera and level of detail

The player moves around a large map while the simulation keeps running underneath. The renderer asks "what part of the world is visible?" and draws only that part.

Detail can change with zoom level:

| Zoom | Shows |
|---|---|
| Far | Simple field colours and boundaries |
| Medium | Crop and field information |
| Close | Detailed terrain, machinery, field work |

Level of detail is a rendering choice only. The simulation keeps full per-pixel state whatever the zoom.
