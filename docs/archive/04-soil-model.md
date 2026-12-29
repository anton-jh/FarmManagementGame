# Soil Simulation Model

> **Archived 2026-12-29.** Replaced by 04 and 08–12. References to other docs are as they were then.

**A new soil and crop spec will replace 04a** (decided, 2026-12-29). It will be based on 08-variables-proposal.

The full spec is **04a-soil-implement-effects-spec**. This doc is a guide to it and a list of issues found when reviewing it. Edits made to the spec after upload are logged at the bottom.

The spec's numbers are tuning starting points, not measured values (spec intro).

## Design intent

- Replace discrete soil flags with a **continuous, multi-variable soil state**.
- Implements and weather events are **transfer functions** over that state. They don't simply set values.
- Make timing and awareness of soil condition real player skills.
- Get realistic emergent behaviour without scripting, such as the stale seedbed, frost tilth and the blackgrass trap.

> Store soil state, not action history.

## Where to find things in the spec

| Topic | Spec § |
|---|---|
| Soil state: 4 layers (L0 0–5, L1 5–15, L2 15–35, L3 35–60 cm), per-layer and per-cell variables, derived values | 1 |
| The ten effect primitives, depth transfer matrix, moisture workability curve, cementation | 2 |
| Parameter table for 19 implements | 3 |
| Special-case rules for each implement | 4 |
| Traffic compaction (topsoil depends on tyre pressure, subsoil on axle load), headlands, tramlines, controlled traffic farming | 5 |
| Natural events: freeze–thaw, wet–dry cycling, rainfall, biological loosening, residue decomposition | 6 |
| C# configuration schema (`ImplementSoilProfile`) | 7 |
| Ten validation scenarios | 8 |
| Implementation phases | 9 (tracked in 05-roadmap) |

## Load-bearing mechanics

1. **Depth transfer matrix.** One matrix moves seeds, residue, lime, fertiliser and organic matter between layers (§2.1).
2. **Moisture workability curve.** Working the soil above its plastic limit makes the structure worse overall (§2.2).
3. **Cementation.** Clods formed in wet soil persist, and only freeze–thaw or wet–dry weathering breaks them (§2.3, §6.1, §6.2).

Seedbed quality is a hump function: it peaks at an average aggregate size of about 8–15 mm with less than 25% fines (§1.4). Capping is what punishes over-working the seedbed (§6.3).

**Correction to earlier notes:** they counted the workability curve and cementation among the ten primitives. In the spec, those two are separate mechanics that scale the primitives. The ten primitives are listed in the §2 table.

## Open issues in the spec

### Contradictions

- **What Phase 1 can produce.** §9 says Phase 1 alone produces scenarios 1, 3 and 5. But:
  - Scenario 1 needs cementation and freeze–thaw, which are both Phase 3.
  - Scenario 5 needs capping (`finesFraction`, `surfaceCap`, the rainfall rules), and none of those are in Phase 1's list.
  - Scenario 3 needs waterlogging, rooting depth and drought stress, which are in no phase.
- **Workability band vs bell curve.** §2.2 defines an optimum *band* `[θlo, θhi]`, matching `ThetaOptLow/High` in the schema. The formula then uses `bell(θ, θopt, width)`. The spec doesn't say how the band becomes a centre and a width.

### Gaps (from review; not stated in the spec)

- **Transfer matrix vs layer thickness.**
  - I checked that every column in the four example matrices sums to 1. So totals are conserved for anything stored as an amount per layer: seeds, residue in t/ha, N in kg/ha.
  - The layers are 5, 10, 20 and 25 cm thick, so the matrix can't describe moving the bulk soil itself. In the plough matrix, L0 (5 cm thick) would receive soil from about 15.75 cm of profile (0.05×5 + 0.15×10 + 0.70×20).
  - Values stored as concentrations (`organicMatter` in %, `moisture` in m³/m³) need converting to amounts, using layer thickness and bulk density, before they go through the matrix.
  - The spec doesn't say what inversion does to the structure variables (`relDensity`, `aggregateSize`).
- **Partly worked layers.** A plough at 25 cm works only half of L2 (15–35 cm). `restrictToWorkingDepth` (§7) doesn't say how a partly worked layer is handled.
- **Generated vs hand-written matrices.** §7 builds the matrix from `Inversion` and `Mixing`, but `MixingMatrix` and `ReversalMatrix` aren't defined. It also isn't stated whether the generated matrix should reproduce the hand-written ones in §2.1.
- **Variables used but not stored.**
  - Earthworm population: §6.4 calls it a cell variable, but it isn't in `SoilCell`.
  - `residueCover`: used in the §6.3 capping formula but never defined.
  - Soil temperature: needed for residue decay (§6.5) and germination timing (§4.4). It might come from weather.
- **Crop model.** Emergence, rooting or yield appear in most validation scenarios (1, 3, 5, 6, 7, 8), but no doc in the project specifies them (see 06).

## Change log for 04a

**2026-12-03:**

- Fixed five cross-references:
  - §3 footnote \*: §4.13 → §4.12
  - §3 footnote ‡: §4.17 → §4.16
  - §4.1: §5.1 → §6.1
  - §4.4: §4.11 → §4.10
  - §4.7: §5.4 → §6.3
- Changed the §6.1 code comment, which said frost is "the only thing" that breaks cemented clods. It now notes that wet–dry weathering (§6.2) also does, which matches §2.3.
