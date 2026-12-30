# Saves

How a farm is saved, and what makes a save work on any computer.

## Principles (decided, 2026-12-30)

- **Named saves,** not slots. The player gives a save a name, and can have as many as they like.
- **Portable:** a save is one file that has everything the farm needs. It can be copied to any computer and opened by any player who has the same version of the game.
- **The state is saved, not the way to it.** Work under way is saved exactly, so a farm that is saved and opened goes on just like one that never was.
- **The game's own rules aren't in the save.** Every farm goes by the rules of the game it is opened in, so changes to vehicles, implements and prices reach farms that are under way.
- **The map's image isn't in the save.** The 3D view doesn't use it.
- **No autosave** for now.

## The file

- A save is a file `<name>.farm` in the player's saves folder (README). The file's name is the save's name, so renaming or copying the file renames or copies the save.
- **Names** follow one rule on every system: at most 60 characters, none that Windows, Linux or macOS refuses, and no difference between upper and lower case. The same rule holds for map folders.
- It is a zip file with these parts:

| Part | Holds |
|---|---|
| `save.json` | Format version, the map's name and size, the farm's date, when it was saved (UTC) and a checksum of everything |
| `map.json` | The farm's own copy of the map (02), as in a map folder |
| `heights.r16` | The map's heights, if it has any |
| `state.json` | The simulation's state apart from the ground: time, fields, jobs, passes, vehicles, implements, grain |
| `ground.bin` | The ground cover, one byte per pixel, row by row. Soil layers will be further parts like it |

- What can be worked out from the map or the rules isn't saved: the fields' pixels, the road graph, names, capacities.
- Nothing in it tells anything about the computer or the player. There are no folders, user names or local times.
- **The format version stays at 1 until the first release** (05). Until then a save can stop working whenever the game changes.

## Saving

- The state is captured between two frames, and written in the background while the game goes on.
- It is written to a temporary file, which then takes the old one's place. A save that fails leaves the old one as it was.

## Opening

- A save can come from anyone, so nothing in it is trusted. Only the known parts are read, each up to a size limit, and nothing is unpacked to disk.
- It is refused with a short message if it is damaged, in another format version, or doesn't fit the rules of this version of the game. For example, a tank that is now smaller than the grain in it.

## In code

- `FarmSnapshot` is the only list of what the simulation's state is. Copies for the forecast are made from it too, so a copy and a save can't differ in what they keep.
- The types that own the state check it when it is restored.
