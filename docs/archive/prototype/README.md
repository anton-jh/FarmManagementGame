# Farming prototype

The throwaway program behind the results in `docs/12-evidence.md`. It is kept so that they can be rerun.

- **It is not game code.** It isn't in `FarmGame.sln`, and nothing may depend on it. It is dense, untidy and unoptimised. Write the game's model from 08–10, not from this.
- **The docs win** where they and the prototype differ.
- **Its prices and costs are invented.**
- Each field is one pixel.

## Running it

From the repository root, with one or more test names:

```
dotnet run --project docs/archive/prototype -c Release -- yield new
```

Add `Name=value` to change a number for that run:

```
dotnet run --project docs/archive/prototype -c Release -- eyes12-WWB KillG=.8
```

- Most tests take under a minute on four cores. The habit searches take a few minutes each.
- The same numbers come out of every run on one machine. Other platforms may differ slightly, because it uses the ordinary `MathF` functions.

## Files

| File | Holds |
|---|---|
| `Weather.cs` | Daily weather |
| `Model.cs` | Plant data, the daily step, implements, wheels, sowing and harvest |
| `Farm.cs` | The farm of eight fields, prices, habits, the attentive farmer, and the search for the best habit |
| `Program.cs` | The tests |

## Tests

| Section in 12 | Tests |
|---|---|
| §3 Yields and nitrogen | `yield`, `n`, `new` |
| §3 Drilling day | `drill` |
| §3 Weeds against published figures | `mult`, `comp` |
| §3 Leys, catch crops, leaf disease | `ley`, `late`, `t7`, `epi` |
| §4 It holds together | `long`, `mixlong` |
| §4 Attention pays, 12 years | `habit12-1`, `habit12-2`, `habit12-3` |
| §4 Attention pays, 36 years | `habit36-1` |
| §4 What each detail is worth | `eyes12-WWB`, `eyes12-WPWB`, `eyes12-WMWB`, `eyes12-WPSB` |
| §4 Both sides of a choice | `value0`, `value1`, `value2`, `value3` |
| §4 It behaves as intended | `t1`, `t4`, `t5`, `t11`, `t12`, `t14`, `t16`, `t18`–`t21`, `blightwet`, `deep`, `fail`, `stand`, `under`, `rots` |
| §4 The same without sick ground | `rots SickHarm=0` |
| §4 Weeds give a warning | `warn`, `weeds` |
| 09, §5 Computing time | `speed` |
| 11, §4 The example season | `story 12 13` |

- Rotations are written as letters: W wheat, B barley, S sugar beet, P potatoes, M maize.
- `Program.cs` also holds smaller tests that were used while tuning.

## Numbers that can be changed on the command line

| Name | Means | Now |
|---|---|---|
| `GEm`, `BEm` | Share of grass and broadleaf weed seeds that emerge per day, at most | 0.0082, 0.0028 |
| `Mult`, `BSeed` | How many seeds the weeds shed | 0.05, 0.016 |
| `KillG` | Share of small grass weeds that one spray kills | 0.5 |
| `Wet` | Harm from working wet ground | 3 |
| `WetFrom`, `WetKill` | Days of standing water before plants die, and the share lost per day after that | 14, 0.018 |
| `DisRate`, `Blight` | How fast leaf spots and blight spread per day, at most | 0.6, 1.1 |
| `SickHarm` | Harm from sick ground. 0 turns it off for beet and potatoes | 1 |
| `TakeHarm` | The same for wheat, and half of it for barley | 0.5 |
| `Rough`, `Seeds0` | How much fields differ at the start, and their weed seeds | 1, 1500 |
| `JobDays` | Days each machine job takes on the farm | 4 |

Prices, costs and plant data are changed in `Farm.cs` and `Model.cs`.
