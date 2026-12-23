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

To load another map:

```powershell
dotnet run --project src/FarmGame.Desktop -- --map path/to/map.json
```

## Controls

| Input | Action |
|---|---|
| WASD / arrow keys | Pan (hold Shift to pan faster) |
| Right- or middle-drag | Pan |
| Mouse wheel | Zoom at the cursor |
| Q / E (also PageDown/PageUp, -/+) | Zoom out / in |
| Home | Fit the whole map in view |
| F11 | Borderless fullscreen |
| F1 | Show or hide the controls help |
| Esc | Quit |

## Maps

A map is a folder holding a `map.json` and an image:

```json
{
  "name": "Placeholder Farm",
  "image": "map.png",
  "metresPerPixel": 1.0
}
```

- `image` is relative to `map.json`. It is decoded with StbImageSharp; only PNG has been tested.
- Images up to 268,435,456 pixels (16384 × 16384) load. Larger ones are refused at load with a message.
- The renderer cuts the image into 1024×1024 GPU tiles and draws only the tiles in view, so the map can be larger
  than the GPU's texture size limit.
- `metresPerPixel` is the ground size of one map pixel. All spatial simulation state is per pixel, and the
  real pixel size is still open (docs/06, question 2).

Everything under `maps/` is copied next to the executable when the game is built. The game loads
`maps/placeholder/map.json` unless you pass `--map`.

If a map can't be loaded, the game shows why and writes full details to `farmgame.log` next to the executable.

### The placeholder map

`maps/placeholder` is procedurally generated: fields, tramlines, hedges, woodland, a river, roads and a farmyard.
Its `map.png` (about 30 MB) is gitignored. When it's missing, the first build of `FarmGame.Desktop` generates it,
which takes a few seconds. The output is the same every time for the same seed. To regenerate it by hand, or with
another size or seed:

```powershell
dotnet run --project tools/FarmGame.MapGen -c Release -- --size 4096 --seed 20261223 --out maps/placeholder
```

## Layout

| Project | Role |
|---|---|
| `src/FarmGame.Core` | World and simulation. Doesn't reference MonoGame, so it runs headless (docs/01). |
| `src/FarmGame.Desktop` | The MonoGame app, grouped by feature: `Map`, `Camera`, `Hud`, `Input`, `Errors`, `Ui` (shared style) |
| `tests/FarmGame.Tests` | xUnit tests for Core and for the camera maths |
| `tools/FarmGame.MapGen` | Generates the placeholder map |

```powershell
dotnet test
```
