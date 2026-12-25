# Status and Roadmap

## Current state

- The soil simulation spec is complete and stored in the project (04a). It includes the design, the C# configuration schema (§7) and the ten validation scenarios (§8). Issues found in review are listed in 04-soil-model.
- The overall architecture direction is agreed but not finalized (see 01-architecture).
- **Boilerplate (2026-12-23):** the game launches, loads a map (`map.json` + image) and lets the player pan and zoom around it. There is no simulation code yet.
- **Main menu (2026-12-24):** the game opens on a main menu. New game lists the maps in the user maps folder and opens the chosen one in the map view, loading it in the background with a progress bar. Shared UI controls: button, label, list, progress bar, dialog.
- **Map content (2026-12-24):** maps hold fields (with islands and several parts), roads, entrances, boundaries and farmyards. The game works out each field's pixels, checks the map (02, Playable maps) and only starts maps without problems. The map view draws the content over the imagery (Tab hides it) and shows the field under the cursor with its area. The placeholder map generator writes this content too.
- **Map editor (2026-12-24):** players make maps in the game: new maps from an image, or edits to existing ones. It covers scale, fields with islands, split and join, roads, entrances, boundaries and farmyards, with snapping, undo and redo, and live problem checks (02, Map editor). New UI controls: text field, label/value list, toggle buttons and a text prompt dialog.
- Progress on the implementation phases is not recorded yet. Update this section as the phases move.

## Implementation phases (spec §9)

1. **The spine.**
   - Systems: moisture, `relDensity` (L0–L2), `aggregateSize`, the transfer matrix, the workability curve.
   - Implements: plough, disc, power harrow, roller, drill.
2. **Biology.**
   - Systems: weed seedbank by depth, dormancy break, residue pools, nitrogen.
   - Adds the stale-seedbed loop.
3. **Long game.** Organic matter, earthworms, cementation, freeze–thaw, structural fragility, controlled traffic farming.
4. **Information economy.** Soil sampling, penetrometer, yield maps, variable-rate application.

Which validation scenarios each phase unlocks:

- The spec says Phase 1 unlocks scenarios 1, 3 and 5, and Phase 2 adds scenarios 2 and 6.
- The Phase 1 claim doesn't hold as written (see 04-soil-model, Contradictions).

The spec's phase list differs from the earlier notes in three ways:

- Cementation and earthworms are in Phase 3.
- The penetrometer is in Phase 4.
- Phase 1 names a starter set of implements.

## Eventual simulation scope

Beyond "plant → wait → harvest", the model is meant to eventually cover:

- different crops and crop growth
- field conditions and field productivity
- operations: cultivation, sowing, fertilizing, spraying, harvesting
- weather and time of year
- machinery
- costs, yield and farm economics

None of these phases or scope items has been placed on a schedule yet.
