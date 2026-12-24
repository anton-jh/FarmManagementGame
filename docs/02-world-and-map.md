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
 └── outline → spatial mask
```

- The **field object** answers "what is this field?": its logical and business properties.
- The **mask** answers "where is this field?": which map pixels belong to it.
- Soil properties, crop state and yield potential are **not** stored on the field object. Any field-wide figure (average yield, area worked, area) is derived from the pixels under the mask.

The outline is what the map stores (decided, 2026-12-24):

- A field has one or more parts. Each part is an outer ring with islands (ponds, copses, pylons) cut out of it.
- Ring corners lie on pixel corners, so they are whole numbers.
- The mask is worked out from the outline. A pixel belongs to a part when its centre is inside the outer ring and outside every island (even-odd rule). The field is the union of its parts.
- The maths is exact integer arithmetic, so every machine gets the same mask. Two fields that share an edge share no pixel and leave no gap between them.

## Large-world cost

A naive approach multiplies four large numbers:

```
huge map × many pixels × many simulation properties × many ticks
```

Per-pixel storage keeps the first three. The fourth is what has to be cut: pixels must not all be updated on every tick.

- **Soil:** each cell is brought up to date only when needed, using `lastUpdatedTick` (04a §1.3). What triggers the catch-up is open (06, question 3).
- **Crops:** how crop state is updated per pixel belongs to the crop model, which isn't specified yet (06, question 4).

This matters most at high time acceleration (see 03-simulation-time).

## Map files (decided, 2026-12-24)

A map is a `map.json` and an image. The image's pixel grid is the world's pixel grid. Its size sets the world size. The renderer splits the image into GPU tiles, so the map can be bigger than the largest texture the GPU allows.

`map.json` holds:

- a format version. A map in any other format is refused with a message.
- the name, the image path and the scale (metres per pixel). The scale may be unset while a map is being made. The image is never resampled.
- the fields' outlines (see Fields above)
- the road network: nodes, and straight segments between them with a width in metres
- entrances, boundaries and farmyards (see Access below)

Format details are in the README.

## Access (decided, 2026-12-24)

Vehicles reach fields from a farmyard along the road network.

- **Farmyards:** one or more per map. Each has a name and sits on a road node, which is also its position. Only roads connected to a farmyard count.
- **Entrances** are explicit, and come in two kinds:
  - a **point**: a road node close to a field's edge
  - a **section**: a stretch of road running along a field's edge, close to it
- "Close" means at most 10 m from the road's edge to the field's edge, for both kinds. The limit is a tuning value in `data/map-rules.json`.
- **Implied access** needs no entrance:
  - between two fields, across an edge they share
  - from a road into a field, where the road runs inside the field
- Roads may overlap fields.
- **Boundaries** (hedges, ditches, fences) have a single type, "Boundary". A boundary blocks implied access where it lies. It doesn't affect entrances. So boundaries matter only between touching fields and where a road runs inside a field.

## Playable maps (decided, 2026-12-24)

A map is checked when it is listed and when it is loaded. There are two levels:

- **Errors** stop the map from loading. Examples: a broken reference, a duplicate ID, a point outside the image, a section entrance whose road segments don't connect.
- **Problems** make the map unplayable, but it can still be opened in the editor and saved:
  - the scale isn't set
  - there is no farmyard, or a farmyard isn't on a road
  - an entrance isn't on a road, is too far from its field, or runs past the end of its road
  - two fields overlap, a field's edge crosses itself, or a field covers no pixels
  - a field, or part of one, can't be reached from a farmyard (see Access)

Only a map without problems can start a game.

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
