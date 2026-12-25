# Farm Management Game

A 2D farm management game in C# / MonoGame (DesktopGL). Design docs are in [docs/](docs/00-index.md).

## Requirements

- .NET SDK 10 or newer (the projects target `net10.0`)
- Windows, Linux or macOS. The HUD font is Consolas, so on Linux or macOS change `FontName` in
  `src/FarmGame.Desktop/Content/Fonts/Hud.spritefont` to a font you have installed.

The MonoGame content builder is a local dotnet tool and restores on the first build (`dotnet tool restore`).

## Run

```powershell
dotnet run --project src/FarmGame.Desktop
```

The game opens on the main menu:

- **New game** lists the maps in the maps folder (see Maps below). Choose one to open it. There is no simulation yet,
  so a new game is the map view.
- **Map editor** lists the maps, including ones with problems, and opens the chosen one in the editor.
- **New map from image...** asks for an image (PNG, JPEG or BMP) and a name, copies the image into a new map folder
  and opens it in the editor, starting with the Scale tool.

## Controls

Menus: click, or Up/Down to select, Enter to choose, Delete to delete a map (asks first), Esc to go back.
Esc on the main menu quits.

Map view:

| Input | Action |
|---|---|
| WASD / arrow keys | Pan (hold Shift to pan faster) |
| Right- or middle-drag | Pan |
| Mouse wheel | Zoom at the cursor |
| Q / E (also PageDown/PageUp, -/+) | Zoom out / in |
| Home | Fit the whole map in view |
| F11 | Borderless fullscreen |
| Tab | Show or hide the map content (fields, roads, entrances, boundaries, farmyards) |
| F1 | Show or hide the controls help |
| Esc | Back to the main menu |

Map editor (F1 shows these keys in the editor). The camera keys above work too, except Tab, Esc and F1, which are
listed here.

| Input | Action |
|---|---|
| V F I C R N B M K | Tools: Select, Field, Island, Split, Road, Entrance, Boundary, Farmyard, Scale |
| Click | Select tool: select. Drawing tools: add a point |
| Shift+click | Add to or take from the selection |
| Drag | Select tool: move a corner, boundary point or junction. Dragging an edge or road adds a point there |
| Alt (held) | Don't snap; a dragged corner leaves the corners that share its place |
| Enter, double-click | Finish drawing (or click the first corner of an outline) |
| Backspace | Take back the last point |
| J | Join the selected fields |
| Delete | Delete the selection |
| Ctrl+Z, Ctrl+Y (or Ctrl+Shift+Z) | Undo, redo |
| Ctrl+S, Ctrl+Shift+S | Save, save as a new map (also buttons in the toolbar) |
| Tab | Show or hide the map content |
| O | Dim the image |
| F1 | Show or hide the keys |
| Esc | Cancel drawing, then clear the selection, then close the editor (asks first if there are unsaved changes) |

## Maps

Maps live in the player's maps folder, one folder per map:

- Windows: `%LOCALAPPDATA%\FarmGame\Maps`
- Linux and macOS: the folder .NET returns for `LocalApplicationData`, plus `FarmGame/Maps`

The menu shows the full path. A map folder holds a `map.json` and an image. What a map holds and the rules it must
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
  "roadSegments": [ { "id": 1, "from": 1, "to": 2, "widthMetres": 6 } ],
  "entrances": [
    { "kind": "section", "id": 1, "field": 1, "segments": [1], "startMetres": 60, "endMetres": 340 },
    { "kind": "point", "id": 2, "field": 1, "node": 2 }
  ],
  "boundaries": [ { "id": 1, "points": [[100, 100], [400, 100]] } ],
  "farmyards": [ { "id": 1, "name": "Home farm", "node": 1 } ]
}
```

- `formatVersion` must be the version the game reads (now 1); any other map is refused with a message.
- Points are `[x, y]` on pixel corners: `[0, 0]` is the image's top-left corner, `[width, height]` its bottom-right.
- IDs are positive and unique per kind. Every reference must exist.
- A section entrance runs along a chain of connected `segments`, from `startMetres` to `endMetres` measured from the
  chain's start: the end of the first segment that isn't shared with the second (for one segment, its `from` node).
- `image` is relative to `map.json`. It is decoded with StbImageSharp; PNG and BMP have been tested, JPEG hasn't.
- The editor's file dialog is NativeFileDialogs.Net. It has only been tried on Windows; on Linux it may need GTK
  (not checked).
- Images up to 268,435,456 pixels (16384 × 16384) load. Larger ones are refused at load with a message.
- The renderer cuts the image into 1024×1024 GPU tiles and draws only the tiles in view, so the map can be larger
  than the GPU's texture size limit. Tiles are prepared on a background thread while a progress bar shows.
- `metresPerPixel` is the ground size of one map pixel; leave it out while the scale isn't set. All spatial
  simulation state is per pixel, and the real pixel size is still open (docs/06, question 2).

The menu lists each map as Ready, with its number of problems (the first is shown under the list), or with the reason
it can't be read. Only Ready maps can be started. Failures are written in full to `farmgame.log` next to the
executable.

Tuning values for these checks, such as how far an entrance may be from its field, are in `data/map-rules.json`.
The build copies `data/` next to the executable.

### The placeholder map (development only)

The game ships no maps. For development, `tools/FarmGame.MapGen` generates a procedural map (fields, tramlines,
hedges, woodland, a river, roads and a farmyard) into the maps folder as `placeholder`. It also writes the map's
content: fields traced from its field grid, the roads, the farmyard, hedges as boundaries and section entrances along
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
| `src/FarmGame.Core` | World, map files and content (`Maps`: format, field pixels, checks) and simulation. Doesn't reference MonoGame, so it runs headless (docs/01). |
| `src/FarmGame.Desktop` | The MonoGame app, grouped by feature: `Screens` (screen stack), `Menu`, `Map` (loading, map view and `Overlays` for map content), `Editor` (the map editor: `Model` holds the edits, without MonoGame; `Tools` the editor tools), `Camera`, `Hud`, `Input`, `Errors`, `Ui` (shared style and controls). Uses Clipper2 for field shapes in the editor and NativeFileDialogs.Net for the image picker. |
| `data` | Tuning values read at startup, copied next to the executable |
| `tests/FarmGame.Tests` | xUnit tests for Core, the editor's edits and the camera maths |
| `tools/FarmGame.MapGen` | Generates the placeholder map (development only) |

```powershell
dotnet test
```
