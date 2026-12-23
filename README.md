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

The game opens on the main menu. **New game** lists the maps in the maps folder (see Maps below); choose one to
open it. There is no simulation yet, so a new game is the map view.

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
| F1 | Show or hide the controls help |
| Esc | Back to the main menu |

## Maps

Maps live in the player's maps folder, one folder per map:

- Windows: `%LOCALAPPDATA%\FarmGame\Maps`
- Linux and macOS: the folder .NET returns for `LocalApplicationData`, plus `FarmGame/Maps`

The menu shows the full path. A map folder holds a `map.json` and an image:

```json
{
  "name": "Placeholder Farm",
  "image": "map.png",
  "metresPerPixel": 1.0
}
```

- `image` is relative to `map.json`. It is decoded with StbImageSharp; PNG and BMP have been tested.
- Images up to 268,435,456 pixels (16384 × 16384) load. Larger ones are refused at load with a message.
- The renderer cuts the image into 1024×1024 GPU tiles and draws only the tiles in view, so the map can be larger
  than the GPU's texture size limit. Tiles are prepared on a background thread while a progress bar shows.
- `metresPerPixel` is the ground size of one map pixel. All spatial simulation state is per pixel, and the
  real pixel size is still open (docs/06, question 2).

A map that can't be read is listed with the reason and can't be started. Failures are written in full to
`farmgame.log` next to the executable.

### The placeholder map (development only)

The game ships no maps. For development, `tools/FarmGame.MapGen` generates a procedural map (fields, tramlines,
hedges, woodland, a river, roads and a farmyard) into the maps folder as `placeholder`. The output is the same every
time for the same seed:

```powershell
dotnet run --project tools/FarmGame.MapGen -c Release
```

```powershell
dotnet run --project tools/FarmGame.MapGen -c Release -- --size 4096 --seed 20261223 --out <folder>
```

## Layout

| Project | Role |
|---|---|
| `src/FarmGame.Core` | World, map files and simulation. Doesn't reference MonoGame, so it runs headless (docs/01). |
| `src/FarmGame.Desktop` | The MonoGame app, grouped by feature: `Screens` (screen stack), `Menu`, `Map` (loading and map view), `Camera`, `Hud`, `Input`, `Errors`, `Ui` (shared style and controls) |
| `tests/FarmGame.Tests` | xUnit tests for Core and for the camera maths |
| `tools/FarmGame.MapGen` | Generates the placeholder map (development only) |

```powershell
dotnet test
```
