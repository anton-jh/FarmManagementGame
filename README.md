# Farm Management Game

A 3D farm management game in C# on Godot. Design docs are in [docs/](docs/00-index.md).

There is no map editor yet (docs/05).

## Requirements

- .NET SDK 10 or newer (the projects target `net10.0`)
- Godot 4.8, the .NET version ([download](https://godotengine.org/download)). There is nothing to install: unpack it
  anywhere, name the executable `godot` and put its folder on your `PATH`.
- Tested on Windows only. Linux and macOS haven't been tried.

## Run

Make the placeholder map once:

```powershell
dotnet run --project tools/FarmGame.MapGen -c Release
```

Build and start the game:

```powershell
dotnet run --project src/FarmGame.Client
```

The game doesn't start if the build fails. Only the Debug configuration can be run this way.

It opens with the main menu, in windowed full screen: a window without borders that fills the screen. Alt+F4 closes it on Windows. If the farm isn't saved, it asks first.

## Controls

| Input | Action |
|---|---|
| WASD / arrow keys | Pan (hold Shift to pan faster) |
| Right-drag | Pan |
| Middle-drag | Turn the view sideways, and tilt it up or down |
| Backspace | Turn back to the starting direction |
| Mouse wheel | Zoom at the cursor; over the timeline, change how much time it shows |
| Right-drag, or drag the row of times, in the planning view | Look further ahead |
| Right-drag up or down in the timeline or the planning view | See the vehicles there is no room for |
| "Add vehicle" and "Add implement" in the farmyard's window | Choose what to add to the farm |
| Left click | Select the vehicle or implement under the cursor, which is outlined and then shown on a card in the bottom right corner, or open the window of the farmyard or field. Cards in a farmyard and rows in the timeline select too. On empty ground: deselect |
| Double click, or "Details" on the card | Open the window of the vehicle or implement |
| Right click | Open the menu of the vehicle under the cursor, also on its label, its card in a farmyard or its row in the timeline. The keys for orders below count while choosing. In the planning view, orders go where you clicked. On a field, farmyard or implement on the map: the same as dragging the selected vehicle there |
| P, or "Plan" beside the timeline | Open or close the planning view. In it, click a step to see the vehicle after it, drag a step along its row or to another vehicle's, and drag fields and implements into a row to plan them there |
| Drag a vehicle or implement | Give it an order at the field, farmyard, vehicle or implement it is dropped on. It can be dragged from the map, its label, its card in a farmyard, the picture in a vehicle's window or, for vehicles, its name in the timeline. By its name in the planning view, that goes to the end of its queue. Ctrl and Shift keep it in hand for the next place. Esc: put it back |
| Drag a field | Copy its jobs to the field it is dropped on. A menu asks first. In the planning view, it can also be dropped into a row |
| In a menu of orders | Click a button, or anywhere close to the middle in its direction. Under the pointer, a button about a job shows its result in the timeline above. A click in the middle or outside, a right click or Esc: close |
| Keys for orders | None: do it now, instead of everything else. Ctrl: do it first, then the rest. Shift: do it last. If work would be lost, a dialog asks, with the same keys and Enter |
| Hold the left button | With an overlay on, see the real ground around the cursor |
| Drag a window's title | Move the window, which pins it. A pinned window stays open when another opens |
| Esc | Stop a skip. Otherwise, close the windows that aren't pinned, and deselect. Twice quickly: close the pinned windows too. With nothing open or selected: open the menu, to save or leave the farm |
| Home | Send the selected vehicle to the farmyard. The keys for orders count |
| M | Show the whole map |
| F | Go to the next vehicle, or to the farmyard it is parked in |
| Space | Pause and resume, or stop a skip |
| 1 to 4 | Game speed: 1×, 10×, 1 min/s, 10 min/s. Stops a skip |
| T, or "Skip…" beside the speeds | Choose a time to skip to |
| Click or right click on the timeline's times | Open a menu to skip to that time |
| Tab | Next overlay: none, ground cover, height |

## Development options

Options go after `--`, for example `dotnet run --project src/FarmGame.Client -- --speed 0`. With any of them, the game skips the main menu:

| Option | Effect |
|---|---|
| `--map <map.json>` | Opens this map instead of the placeholder |
| `--load <file.farm>` | Opens this save instead of starting a new farm |
| `--config <file>` | Uses this prototype farm instead of `data/prototype-farm.json` |
| `--fill-queues <n>` | Attaches an implement to every vehicle without one and gives every vehicle that has one up to n fields to work. Without it the farm stands still until the player fills a queue |
| `--hours <h>` | Advances the simulation this far before showing it |
| `--speed <n>` | Starting speed in simulated seconds per second, up to 600; 0 is paused |
| `--skip <h>` | Starts with a skip this many hours ahead |
| `--view <metres>` | How much ground the view shows from top to bottom |
| `--direction <yaw,pitch>` | Which way the view looks, in degrees. It starts at 30,48; the pitch goes from 15 to 85 |
| `--at <x,y>`, `--vehicle <n>` | Looks at a map pixel, or at a vehicle counted from 0 |
| `--overlay <name>` | `None`, `GroundCover` or `Height` |
| `--lens <x,y>` | Keeps the round window onto the ground open at this screen position (needs an overlay) |
| `--hover <x,y>` | Marks what is at this screen position, as if the pointer were there |
| `--input "<steps>"` | Clicks, points and presses keys before the picture is taken, to show menus. The steps are separated by spaces: `left:x,y` and `right:x,y` click, `double:x,y` clicks twice, `drag:x,y` and `drop:x,y` press and let go of the left button, `turn:x,y` drags that far with the middle button, `point:x,y` moves the pointer, `hold:Shift` and `release:Shift` do that with a key |
| `--open-field <number>`, `--open-farmyard <number>`, `--open-vehicle <n>` | Opens the window of a field, of a farmyard, or of a vehicle counted from 0, and pins it |
| `--capture <file.png>` | Saves a picture, then quits |
| `--benchmark <seconds>` | Measures frame times without vsync and without pausing for alerts, prints them, then quits |

## Maps

Maps live in the player's maps folder, one folder per map:

- Windows: `%LOCALAPPDATA%\FarmGame\Maps`
- Linux and macOS: the folder .NET returns for `LocalApplicationData`, plus `FarmGame/Maps`

A map folder holds a `map.json`, an image and, if the map has hills, a height file. What a map holds and the rules it must
meet are in docs/02. The format:

```json
{
  "formatVersion": 1,
  "name": "Example",
  "image": "map.png",
  "metresPerPixel": 1.0,
  "fields": [
    { "id": 1, "name": "North", "parts": [
      { "outer": [[100, 100], [400, 100], [400, 300], [100, 300]], "islands": [[[200, 150], [240, 150], [240, 190]]] }
    ] }
  ],
  "roadNodes": [ { "id": 1, "position": [50, 306] }, { "id": 2, "position": [405, 306] } ],
  "roadSegments": [ { "id": 1, "from": 1, "to": 2 } ],
  "entrances": [
    { "kind": "section", "id": 1, "field": 1, "segments": [1], "startMetres": 60, "endMetres": 340 },
    { "kind": "point", "id": 2, "field": 1, "node": 2 }
  ],
  "boundaries": [ { "id": 1, "points": [[100, 100], [400, 100]] } ],
  "farmyards": [ { "id": 1, "name": "Home farm", "node": 1, "outline": [[20, 302], [90, 302], [90, 350], [20, 350]] } ],
  "woods": [ { "id": 1, "outline": [[420, 20], [480, 20], [480, 90]] } ],
  "watercourses": [ { "id": 1, "points": [[500, 0], [520, 400]], "widthMetres": 20 } ],
  "buildings": [ { "id": 1, "kind": "barn", "corner": [40, 320], "widthPx": 31, "depthPx": 18, "heightMetres": 7 } ],
  "heights": { "file": "heights.r16", "spacingPx": 8, "baseMetres": 0, "metresPerUnit": 0.01 }
}
```

- `formatVersion` must be the version the game reads (now 1); any other map is refused with a message.
- Points are `[x, y]` on pixel corners: `[0, 0]` is the image's top-left corner, `[width, height]` its bottom-right.
- IDs are positive and unique per kind. Every reference must exist.
- A farmyard's `outline` is a closed ring of at least 3 points around its road node.
- A section entrance runs along a chain of connected `segments`, from `startMetres` to `endMetres` measured from the
  chain's start: the end of the first segment that isn't shared with the second (for one segment, its `from` node).
- `image` is relative to `map.json`. It is decoded with StbImageSharp; PNG and BMP have been tested, JPEG hasn't.
- Images up to 268,435,456 pixels (16384 × 16384) load. Larger ones are refused at load with a message.
- `woods`, `watercourses`, `buildings` (`barn` or `silo`) and `heights` may be left out.
- The height file is a grid of little-endian 16-bit values, row by row from the top-left. A height is
  `baseMetres + value × metresPerUnit`. Grid points are `spacingPx` pixels apart and cover the whole map, edges included.
- `metresPerPixel` is the ground size of one map pixel; leave it out while the scale isn't set. All spatial
  simulation state is per pixel, and the real pixel size is still open (docs/06, question 2).

Only maps without problems can be played. Failures are written to Godot's log (on Windows
`%APPDATA%\Godot\app_userdata\Farm Management Game\logs`).

## Saves

Each save is one file, named after the save, in the player's saves folder:

- Windows: `%LOCALAPPDATA%\FarmGame\Saves`
- Linux and macOS: the folder .NET returns for `LocalApplicationData`, plus `FarmGame/Saves`

To play a farm on another computer, copy its `.farm` file to the saves folder there. It brings its own map. What is in the
file is in docs/13.

## The placeholder map (development only)

The game ships no maps. For development, `tools/FarmGame.MapGen` generates a procedural map (fields, tramlines,
hedges, woodland, a river, hills, roads and a farmyard with buildings) into the maps folder as `placeholder-3d`. It also writes the map's
content: fields traced from its field grid, a main road with side roads, the farmyard, hedges as boundaries and section entrances along
the main road. It opens hedges, and leaves out fields nothing leads to, until the map is playable. The output is the
same every time for the same seed:

```powershell
dotnet run --project tools/FarmGame.MapGen -c Release
```

```powershell
dotnet run --project tools/FarmGame.MapGen -c Release -- --size 4096 --seed 20261223 --out <folder>
```

## Layout

| Project | Role |
|---|---|
| `src/FarmGame.Core` | World, map files and content (`Maps`), the ground (`Ground`), field passes (`FieldWork`), simulation and saved farms (`Saves`). Doesn't reference Godot, so it runs headless (docs/01). |
| `src/FarmGame.Editing` | The map editor's edits, without a user interface. Uses Clipper2 for field shapes. |
| `src/FarmGame.Client` | The Godot app, grouped by feature: `Menus` (main menu, game menu), `Saves` (loading and saving farms), `Terrain`, `Crops`, `Scenery`, `Vehicles`, `Camera`, `Hud` (panels, windows, timeline and labels), `Orders` (the player's commands and the forecast), `Overlays`, `Marks` (lines on the map), `Time` (game speed), `Shapes` (builds the models), `Style` (colours), `Dev` (development options). `data` holds the prototype farm. The font is IBM Plex Sans Condensed (SIL Open Font License, in `Hud/Fonts`). |
| `tests/FarmGame.Tests` | xUnit tests for Core and the editor's edits |
| `tools/FarmGame.MapGen` | Generates the placeholder map (development only) |
| `tools/FarmGame.Bench` | Measures how fast the simulation and saving are on the placeholder map: `dotnet run --project tools/FarmGame.Bench -c Release`. Goal and results are in docs/05 (development only) |

```powershell
dotnet test
```
