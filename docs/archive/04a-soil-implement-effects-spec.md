# Soil State & Implement Effects — Design Specification

> **Archived 2026-12-29.** Replaced by 04 and 08–12. References to other docs are as they were then.

A parameterised model where every implement and weather event is a **transfer function** over a soil state vector, rather than a state assignment.

All numeric values are **tunable starting points** chosen to be directionally correct against real agronomy and to produce interesting decisions. Treat them as a first calibration pass, not truth.

---

## 1. Soil state vector

### 1.1 Depth layers

| Layer | Depth | Role |
|---|---|---|
| `L0` | 0–5 cm | Surface / seedbed skin. Capping, evaporation, weed germination zone. |
| `L1` | 5–15 cm | Seedbed & rooting zone. Most drill depths land here. |
| `L2` | 15–35 cm | Plough / pan layer. Where traffic pans and plough pans live. |
| `L3` | 35–60 cm | Subsoil. Only subsoilers and heavy axle loads reach it. |

Four layers is enough. Continuous profiles cost far more and buy almost nothing in gameplay terms.

### 1.2 Per-layer variables

```
struct SoilLayer {
    float moisture;          // volumetric, m3/m3
    float relDensity;        // RD = bulkDensity / maxBulkDensity, 0..1
    float aggregateSize;     // mean clod diameter, mm
    float finesFraction;     // 0..1, proportion < 1mm — capping risk
    float cementation;       // 0..1, "clods formed wet then dried" hardness
    float organicMatter;     // %, very slow
    float residue;           // t/ha dry matter in this layer
    float nitrateN;          // kg/ha, mobile
    float ammoniumN;         // kg/ha
    float structuralFragility;// 0..1, decays over time; high right after deep loosening
    float[] weedSeeds;       // kg or count per species
    float[] rhizomeFragments;// per perennial species
}
```

### 1.3 Whole-cell (non-layered) variables

```
struct SoilCell {
    SoilLayer[4] layers;
    float sand, silt, clay;     // texture, fixed per cell — modulates everything
    float stoniness;            // fixed
    float surfaceRoughness;     // mm RMS, levelness
    float surfaceCap;           // 0..1, crust strength
    float ridgeDirection;       // for ploughed/ridged surfaces, drainage & rendering
    float pH, phosphorusIdx, potassiumIdx;
    float slope, aspect;        // from your heightmap
    float drainageClass;        // affects how fast moisture leaves
    int   lastUpdatedTick;      // for lazy integration
}
```

### 1.4 Derived values (never stored, computed on demand)

```
fieldCapacity   = f(clay, silt, organicMatter)
wiltingPoint    = f(clay, organicMatter)
θrel            = (moisture - wiltingPoint) / (fieldCapacity - wiltingPoint)
plasticLimit    = f(clay, organicMatter)          // in θrel terms, ~0.65 on clay, ~0.75 on sand
trafficability  = f(θrel, relDensity, stoniness, slope)
seedbedQuality  = f(aggregateSize, finesFraction, relDensity[L1], surfaceRoughness)
penetrationRes  = f(relDensity, θrel, clay)       // what a penetrometer would read
```

`seedbedQuality` should be a **hump function**, not monotonic. Peak at ~8–15 mm mean aggregate with < 25% fines. Dust is as bad as bricks.

---

## 2. The universal effect primitives

Every implement is expressed as a combination of ten primitives. Adding a new machine means filling in a parameter row, not writing new code.

| # | Primitive | What it changes |
|---|---|---|
| 1 | **Depth translocation** | Moves material between layers (seeds, residue, surface-applied nutrients) |
| 2 | **Fragmentation** | Pulls `aggregateSize` toward an implement-characteristic target |
| 3 | **Fines generation** | Raises `finesFraction` (capping risk) |
| 4 | **Loosening** | Lowers `relDensity` within worked depth |
| 5 | **Pan formation** | Raises `relDensity` at the working-depth boundary |
| 6 | **Consolidation** | Raises `relDensity` in L0/L1 without loosening (rollers, packers) |
| 7 | **Levelling** | Lowers `surfaceRoughness` |
| 8 | **Residue handling** | Sizing + burial |
| 9 | **Biological disturbance** | Dormancy break, seedling kill, rhizome chopping |
| 10 | **Cost** | Draft, fuel, wear, time, plus wheeling compaction from the tractor |

### 2.1 Primitive 1: the depth transfer matrix

**This is the core abstraction and it's worth getting right, because one matrix handles seeds, residue, lime, incorporated fertiliser and organic matter simultaneously.**

Each implement carries a 4×4 matrix `M` where `M[dest][src]` is the fraction of layer `src` material that ends up in layer `dest`. Only rows/columns within working depth are touched; deeper layers pass through as identity.

**Mouldboard plough at 25 cm** (near-perfect inversion of L0–L2, with blur):

```
        from L0   L1   L2   L3
to L0 [ 0.05  0.15  0.70  0.00 ]
to L1 [ 0.10  0.60  0.25  0.00 ]
to L2 [ 0.85  0.25  0.05  0.00 ]
to L3 [ 0.00  0.00  0.00  1.00 ]
```

**Disc harrow at 8 cm** (mixes L0 and top of L1, little true inversion):

```
to L0 [ 0.55  0.35  0  0 ]
to L1 [ 0.45  0.65  0  0 ]
```

**Vertical tillage at 4 cm** (near identity):

```
to L0 [ 0.92  0.06  0  0 ]
to L1 [ 0.08  0.94  0  0 ]
```

**Deep tine cultivator at 25 cm** (heavy mixing, no inversion):

```
to L0 [ 0.40  0.30  0.20  0 ]
to L1 [ 0.35  0.40  0.30  0 ]
to L2 [ 0.25  0.30  0.50  0 ]
```

Weed seedbank depth position falls out of this for free, which is the whole point.

### 2.2 The moisture workability curve

Every effect is scaled by a workability multiplier. Define per implement an optimum band `[θlo, θhi]` in `θrel` terms and a smear sensitivity `S`.

```
W_effect(θ) = clamp01( bell(θ, θopt, width) )         // how well it does its job
W_smear(θ)  = S * smoothstep(plasticLimit, 1.0, θ)    // damage it does instead
W_draft(θ)  = 1 + Kdry * max(0, 0.35 - θrel) * 3      // dry soil = huge draft
```

Then for any pass:

```
effectiveFragmentation = baseFragmentation * W_effect(θ) * (1 - cementation)
effectiveLoosening     = baseLoosening     * W_effect(θ)
panIncrement           = basePan + smearPan * W_smear(θ)
cementationCreated     = W_smear(θ)        // clods made wet, set hard on drying
finesCreated           = baseFines * dryness(θ)   // dry, over-worked soil powders
```

**The single most important consequence:** working above the plastic limit produces *negative* net structural change. You get a pan, you get cemented clods, and the fragmentation you paid fuel for doesn't happen. This is what makes timing a skill.

### 2.3 Cementation

When tillage occurs above the plastic limit, the aggregates produced get `cementation` set high. Cemented clods:

- resist further fragmentation (multiply all future `W_effect` by `1 - cementation`)
- are **only** broken down by freeze–thaw or long wet/dry weathering
- persist across the season

This is the mechanic that makes a bad autumn decision cost the player a spring.

---

## 3. Master implement parameter table

Columns: working depth (cm) · inversion · mixing · target aggregate (mm, clay soil) · fragmentation rate `k` · fines · loosening ΔRD · pan ΔRD · consolidation ΔRD(L0) · levelling · residue burial · θ optimum (θrel) · smear sensitivity · speed (km/h) · fuel (l/ha)

| Implement | Depth | Inv | Mix | AggTgt | k | Fines | Loosen | Pan | Consol | Level | Res.bury | θ opt | Smear | Speed | Fuel |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Mouldboard plough | 18–35 | 0.90 | 0.15 | 65 | 0.70 | 0.05 | −0.18 | +0.10 | 0 | −0.9 (worse) | 0.90 | 0.45–0.60 | 0.9 | 7 | 22 |
| Subsoiler (low-dist. leg) | 30–55 | 0.02 | 0.05 | 90 | 0.30 | 0.02 | −0.15 (L2/L3) | 0 | 0 | −0.2 | 0.05 | 0.20–0.40 | 1.0 | 6 | 24 |
| Subsoiler (winged) | 30–50 | 0.05 | 0.15 | 80 | 0.40 | 0.03 | −0.20 (L2/L3) | 0 | 0 | −0.5 | 0.10 | 0.20–0.40 | 1.0 | 5.5 | 28 |
| Deep tine cultivator | 15–30 | 0.15 | 0.65 | 35 | 0.55 | 0.08 | −0.12 | +0.03 | +0.03 | 0.2 | 0.55 | 0.35–0.60 | 0.6 | 10 | 12 |
| Shallow tine cultivator | 4–10 | 0.08 | 0.45 | 20 | 0.45 | 0.10 | −0.06 (L0) | +0.01 | 0 | 0.3 | 0.35 | 0.30–0.65 | 0.4 | 14 | 5 |
| Disc harrow (compact) | 5–14 | 0.25 | 0.75 | 20 | 0.60 | 0.12 | −0.08 | +0.05 | +0.04 | 0.5 | 0.45 | 0.35–0.65 | 0.8 | 13 | 8 |
| Disc harrow (offset, heavy) | 10–20 | 0.35 | 0.70 | 28 | 0.60 | 0.10 | −0.10 | +0.07 | +0.03 | 0.4 | 0.60 | 0.35–0.65 | 0.85 | 11 | 11 |
| Vertical tillage | 2–6 | 0.05 | 0.25 | 25 | 0.25 | 0.06 | −0.03 | 0 | +0.02 | 0.4 | 0.15 | 0.25–0.75 | 0.15 | 17 | 5 |
| Power harrow | 5–15 | 0.05 | 0.85 | 6 | 0.80 | 0.35 | −0.10 | +0.06 | +0.05 | 0.9 | 0.50 | 0.35–0.70 | 0.7 | 6 | 14 |
| Rotary harrow (passive) | 3–8 | 0.05 | 0.50 | 10 | 0.45 | 0.18 | −0.04 | +0.01 | +0.03 | 0.7 | 0.30 | 0.30–0.65 | 0.35 | 10 | 6 |
| Spring-tine harrow | 2–6 | 0.03 | 0.35 | 8 | 0.30 | 0.15 | −0.03 | 0 | 0 | 0.8 | 0.10 | 0.25–0.60 | 0.2 | 12 | 3 |
| Flat roller | 0–3 | 0 | 0 | — | 0.10 | 0.05 | 0 | 0 | +0.09 | 0.85 | 0 | 0.30–0.55 | 0.7 | 12 | 2 |
| Cambridge / ring roller | 0–4 | 0 | 0.05 | 22 | 0.25 | 0.03 | 0 | 0 | +0.07 | 0.65 | 0 | 0.30–0.60 | 0.5 | 12 | 2.5 |
| Crosskill / clod-crusher | 0–6 | 0 | 0.05 | 14 | 0.50\* | 0.06 | 0 | 0 | +0.06 | 0.7 | 0 | 0.25–0.50 | 0.55 | 10 | 3 |
| Rotavator | 5–20 | 0.10 | 0.95 | 3 | 0.90 | 0.55 | −0.14 | +0.12 | +0.04 | 0.95 | 0.80 | 0.35–0.65 | 0.75 | 4 | 20 |
| Strip-till unit | 20–30† | 0.10 | 0.40 | 25 | 0.55 | 0.07 | −0.14† | +0.02 | +0.05 | 0.1 | 0.50† | 0.30–0.60 | 0.6 | 9 | 10 |
| Mole plough | 45–70 | 0 | 0 | — | 0 | 0 | (drainage) | 0 | 0 | −0.3 | 0 | wet subsoil / dry topsoil | — | 4 | 18 |
| Disc drill | 2–5 | 0.05 | 0.15 | 15 | 0.20 | 0.05 | −0.01 | +0.02 | +0.04 | 0.1 | 0.10 | 0.30–0.65 | 0.8‡ | 12 | 6 |
| Tine drill | 3–8 | 0.10 | 0.40 | 15 | 0.40 | 0.10 | −0.04 | +0.02 | +0.04 | 0.3 | 0.25 | 0.30–0.60 | 0.4 | 11 | 7 |

\* Crosskill's `k` is gated by clod brittleness — see §4.12.
† Strip-till values apply only to the worked band (typically 25–30% of area). Inter-row is untouched.
‡ Disc drill smear sensitivity is about **hair-pinning** residue into the slot, not soil smearing — see §4.16.

---

## 4. Per-implement behaviour notes

Where the parameter row isn't enough, these are the special-case rules that give each machine its identity.

### 4.1 Mouldboard plough

The plough is the only tool that genuinely **resets** the profile, and it pays for that in three currencies: fuel, time, and pan.

- **Inversion is its unique property.** Nothing else buries 90% of surface material to the base of the furrow.
- **It creates clods, not tilth.** After ploughing, `aggregateSize` ≈ 65 mm on clay, ≈ 25 mm on sand. It always requires secondary tillage or a winter.
- **Plough pan** at exactly the working depth, from the furrow sole and the wheel running in the furrow. If the player ploughs at the same depth every year, `relDensity[L2]` accumulates toward a hard pan. **Varying ploughing depth year to year should measurably reduce this** — a nice hidden reward for players who pay attention.
- **On-land ploughing** (if you model it) removes the in-furrow wheel component: halve pan formation, but require a bigger tractor.
- **Wet ploughing** is the worst single decision available: severe furrow-wall smearing, pan ΔRD up to +0.20, and `cementation` → 0.8 on all clods produced. Those clods then survive to spring and cannot be broken by any secondary tool.
- **Dry ploughing** doesn't damage structure but the draft goes up ~60%, inversion quality drops (soil fails in slabs rather than sliding off the mouldboard), and aggregate target rises to 100 mm+.
- **Autumn ploughing on clay is a strategy, not a mistake:** leave the rough furrow over winter and let freeze–thaw do the fragmentation for free (§6.1). Model this properly and it becomes one of the most satisfying decisions in the game.

### 4.2 Subsoiler / deep loosener

- **Gate on depth vs pan depth.** If working depth ≤ pan depth, benefit ≈ 0 but cost is full. Players who subsoil at 30 cm when the pan is at 33 cm should get nothing. Make this discoverable via a soil-pit or penetrometer tool.
- **Gate hard on moisture.** Above the plastic limit the leg cuts a slot and closes it again — set effectiveness to near zero. Below ~0.40 θrel, the soil shatters in a wide wedge and you get full effect. This is a genuinely narrow, late-summer window.
- **Disturbance geometry:** effect is a wedge spreading upward and outward from the leg at ~45°, not a uniform slab. At wide leg spacing on wet soil the wedges don't intersect and you get untreated ribbons between them. Worth modelling if you're at pixel resolution — it produces visible striping in the following yield map.
- **Fragility.** Set `structuralFragility[L2,L3] = 0.9` after a pass, decaying over ~12–18 months. While fragile, any traffic event does **2–3× normal compaction**. Subsoiling and then running a loaded grain trailer over the field should leave it worse than before. This is real and it teaches sequencing.
- Winged shares lift and shatter more (better loosening, more surface disturbance, more draft); low-disturbance legs preserve a min-till surface.

### 4.3 Deep tine cultivator

The workhorse compromise. Most of the plough's loosening, none of the inversion, at 60% of the fuel and 40% more work rate.

- Mixes rather than inverts: the weed seedbank **homogenises** over the worked depth. Surface seed is diluted but a substantial fraction stays in the germination zone. Over successive years of non-inversion, surface seed accumulates — which is exactly the real-world blackgrass trap.
- Leading discs (if fitted) add residue sizing; rear packer adds consolidation.
- Tolerates a wider moisture band than the plough but still smears at depth.

### 4.4 Shallow cultivator / stubble cultivator

Cheap, fast, and strategically the most interesting tool in the shed because it does three different jobs depending on when you use it.

- **Stale seedbed:** disturbing the top 4–8 cm breaks dormancy on a fraction of the surface seedbank and triggers a germination flush 5–12 days later (moisture and temperature dependent). Kill that flush with glyphosate or a second pass, and you've removed those seeds from the bank permanently. This costs a weather window and delays drilling — a genuine trade-off, and no farming game currently models it.
- **Moisture conservation:** a shallow pass severs the capillary connection between the moist seedbed and the atmosphere, cutting evaporation from L1. In a dry spring this is worth real yield. It's also directly opposed to what a roller does (§4.10) — a nice tension.
- **Rhizome desiccation:** repeated shallow passes in dry, hot weather drag couch/quackgrass rhizomes to the surface where they dry out and die. Effective only when `θrel < 0.3` and no rain follows.

### 4.5 Disc harrow

- **Superb residue incorporation** — the discs cut and chop rather than dragging, so heavy straw that would block a tine cultivator passes fine.
- **Smears readily.** The disc face applies horizontal shear at the working depth boundary; wet discing produces a shallow, dense, glazed layer that stops root penetration in exactly the wrong place. Set `smearSensitivity = 0.8`.
- **Multiplies rhizomatous perennials.** Chopping couch rhizomes creates fragments that each regrow. Model as `rhizomeFragments *= 1.4` per pass unless followed by desiccation or burial. This gives discs a real downside and gives the plough a job that nothing else can do.
- Offset/heavy discs go deeper and bury more; compact/short discs are shallower, faster and better at seedbed prep.

### 4.6 Vertical tillage

The point of VT is what it *doesn't* do. Near-vertical coulters produce minimal horizontal shear, so no pan and almost no smearing even at moisture levels that would ruin a disc pass.

- Sizes residue and blackens the surface to warm and dry it in spring — its main legitimate use.
- **Doesn't fix compaction, doesn't kill established weeds** (it slices vertically without severing roots laterally). Players who buy a VT expecting it to replace tillage should be disappointed, and correctly so.
- Very high work rate, low fuel — so it's the right answer when the constraint is *time*, not soil.

### 4.7 Power harrow

The rescue tool. It will produce a seedbed out of almost anything, at a price.

- `k = 0.80` with a target of 6 mm means it overrides whatever went before. Bad ploughing? Power harrow fixes it.
- **The price is fines.** `finesGeneration = 0.35` is the highest of any non-rotavator tool. High fines + low OM + heavy rain → surface capping (§6.3) → emergence failure. Over-working is the trap, and it's the specific counter to "just run every implement twice."
- Creates its own smeared pan at the tine tips. A power-harrow pan at 12 cm is shallow enough to genuinely restrict early rooting.
- Slow, PTO-hungry, and wearing parts are expensive — model tine wear as a consumable.
- Combination drills (power harrow + drill in one pass) should get a work-rate bonus but inherit all the fines and pan behaviour.

### 4.8 Rotary harrow (passive)

Gentler cousin of the power harrow. Levelling and moderate fragmentation without the PTO cost or the fines penalty. Good default secondary tool on light land.

### 4.9 Spring-tine harrow

- Only effective on **already loose** soil. Against `aggregateSize > 30 mm` or `relDensity > 0.75` it rides over the top — set effectiveness to near zero. Players who try to use it as primary tillage get nothing.
- **Weed harrowing:** kills weed seedlings at the white-thread / cotyledon stage with high efficacy (70–90%), dropping sharply once weeds have 2+ true leaves. This gives mechanical weeding a real timing window.
- Can be used post-emergence in cereals with crop damage as a function of crop growth stage — risky, cheap, chemical-free.

### 4.10 Roller (flat)

- Pure consolidation. No loosening, no fragmentation of any consequence.
- **Restores capillarity**, pulling moisture up into the seedbed — the exact opposite of a shallow cultivator. Good for germination in a dry spring, bad for evaporation loss afterwards.
- Improves seed–soil contact → faster, more even emergence. Model as a direct germination-rate multiplier.
- Pushes stones down — reduces combine/mower damage risk later. A real reason to roll.
- **Rolling wet is a classic error:** severe capping and surface smearing. Gate it on `θrel < 0.6`.
- Also stimulates weed germination via the same seed–soil contact improvement. Rolling a stale seedbed is a legitimate tactic.

### 4.11 Cambridge / ring roller

Ribbed profile leaves a corrugated surface: consolidates below while leaving surface micro-relief. Substantially **less capping risk** than a flat roll and some clod-crushing. On capping-prone silt soils this should be clearly the better choice — a small, discoverable equipment decision.

### 4.12 Crosskill / clod-crusher

- Gate on **clod brittleness**, which is the interesting bit:
  - `cementation > 0.5` (clods formed wet, dried hard) → effectiveness ~0.15. Nothing crushes concrete.
  - `θrel` in 0.25–0.45 and low cementation → full effect, clods shatter cleanly.
  - `θrel > 0.6` → clods deform and get pressed in rather than crushed; you smear and cap instead.
- This makes it a genuine rescue tool for cloddy ploughing, but *only if the player got the ploughing moisture right in the first place*. The consequences chain.

### 4.13 Rotavator

Designed as a trap. Produces a perfect seedbed instantly, and destroys the soil over time.

- `finesGeneration = 0.55` and `mixing = 0.95` — total structural destruction of the worked layer.
- Strong pan at working depth.
- **Long-term OM penalty:** apply `organicMatter *= 0.98` per pass. Over ten seasons this compounds into visibly worse water holding, worse resilience and lower yield potential, with no obvious single cause. Reward players who read the soil report.
- Chops rhizomes aggressively (`rhizomeFragments *= 1.6`).
- Legitimate niche: vegetable ground, small areas, incorporating heavy green manure.

### 4.14 Strip-till

Apply all effects to a band of `bandWidth / rowSpacing` of the cell area only. Inter-row keeps its residue cover, its structure, its earthworm channels and its untouched seedbank. Model the cell as two sub-states or as an area-weighted blend — the blend is cheaper and adequate.

Rewards precision: the drill must follow the same band, so this pairs naturally with a GPS/RTK equipment upgrade.

### 4.15 Mole plough

Doesn't fit the tillage model — treat as drainage infrastructure. Pulls a channel at 45–70 cm that persists 3–7 years, raising `drainageClass` for the cell.

- **Requires the opposite of every other tool:** the subsoil must be *plastic* (wet) so the channel holds its shape, while the topsoil must be dry enough to carry the tractor. That narrow, contradictory window is a genuinely distinctive scheduling puzzle.
- Only works on clay (needs ≥ 30–35% clay). Fails silently on sand.

### 4.16 Drills

Worth modelling because the drill inherits everything upstream.

- **Disc drill:** minimal disturbance, so minimal weed flush — a real advantage on a bad seedbank. But **hair-pinning**: in wet conditions with surface residue, the disc pushes straw into the slot instead of cutting it, and the seed sits on straw instead of soil. Model as an emergence penalty scaling with `residue[L0] × θrel`.
- **Tine drill:** more disturbance, better in wet or residue-heavy conditions, but triggers a weed flush in the row.
- Both need `seedbedQuality` above a threshold for consistent depth. Drilling into 60 mm clods gives seeds at wildly varying depths → staggered, patchy emergence that stays visible in the field all season and hurts at harvest.

---

## 5. Traffic and non-tillage machinery

Most compaction in a real farming year comes from things that aren't tillage implements at all. This deserves first-class modelling because it's where the plough pan's rival — the traffic pan — comes from.

### 5.1 The compaction model

Split by depth, because the physics differs:

```
// Topsoil (L0, L1): governed by ground contact pressure ≈ tyre inflation pressure
ΔRD_topsoil = Kt * (contactPressure / refPressure)
            * wetnessFactor(θrel)
            * (1 - RD/RDmax)                    // diminishing returns
            * (1 + structuralFragility)         // recently loosened = vulnerable

// Subsoil (L2, L3): governed by total axle load, largely independent of tyre pressure
ΔRD_subsoil = Ka * (axleLoad / refLoad)^1.5
            * wetnessFactor(θrel)
            * (1 - RD/RDmax)
            * (1 + structuralFragility)

wetnessFactor(θ) = 0.15 + 2.5 * smoothstep(0.5, 0.95, θrel)
```

The consequence — and it's a real and underappreciated one — is that **subsoil compaction cannot be fixed by lowering tyre pressure**. Only reducing axle load or staying off wet fields works. Meanwhile topsoil compaction responds strongly to tyre pressure. Give the player a CTIS/tyre-pressure-control upgrade and a set of axle-load figures, and you have a genuine equipment strategy.

### 5.2 Typical offenders

| Machine | Axle load | Typical timing | Notes |
|---|---|---|---|
| Combine (full tank) | Very high | Autumn, often wet | Largest single subsoil compaction source |
| Grain/chaser trailer | Very high | Autumn, often wet | Worse than the combine if run on the field rather than the headland |
| Slurry tanker | Very high | Spring/autumn, wet | Umbilical systems avoid this entirely — worth an upgrade path |
| Loaded fert spreader | Moderate | Spring, variable | |
| Sprayer | Low–moderate | Frequent, all season | Low load but many passes; tramlines concentrate it |
| Tractor + tillage | Moderate | During the pass itself | Every tillage pass carries its own compaction penalty |

### 5.3 Headlands and tramlines

Headlands take 5–15× the passes of the field interior. If you're at pixel resolution this is nearly free to model and produces a visibly compacted, lower-yielding headland band — instantly recognisable to anyone who's seen a real yield map, and a strong argument for the whole spatial approach.

Tramlines likewise: permanent wheelings that compact, and that concentrate runoff on slopes.

### 5.4 Controlled traffic farming

If the player commits to matched working widths and RTK, confine all traffic to fixed lanes. The untrafficked 70–80% of the field then improves year on year. Expensive to set up, slow to pay back, and a satisfying long-term goal.

---

## 6. Natural events

These matter as much as the implements. Half of good soil management is knowing what the weather will do for you for free.

### 6.1 Freeze–thaw ("frost tilth")

The single most valuable free process in the model.

```
if (θrel[L0] > 0.6 && crossesFreezingPoint) {
    fragmentationEvent(
        strength = 0.10 * clayFactor * min(1, θrel),
        target   = 12mm
    );
    cementation *= 0.85;    // frost breaks even cemented clods (the other route is wet–dry weathering, §6.2)
    relDensity  -= 0.02;
}
```

- Requires **wet soil**. Dry frozen soil does nothing. This is why the rough autumn furrow is left open — maximum surface area exposed, water held between the clods.
- Effect scales strongly with clay content. On sand it's negligible.
- Only penetrates ~5–15 cm depending on frost severity.
- Accumulate across many cycles: 20 frost cycles on wet clay turn 65 mm plough clods into a natural seedbed with zero fuel burned.

### 6.2 Wet–dry cycling (shrink–swell)

On clays (> 30%), drying below ~0.35 θrel opens shrinkage cracks; rewetting closes them. Each full cycle:

```
aggregateSize -= 0.05 * clayFactor
relDensity    -= 0.015 * clayFactor      // self-loosening
cementation   -= 0.03
```

Gives heavy land a genuine self-repair capability that sandy soils lack — a real and interesting asymmetry between soil types on the same map. Sand needs OM and roots instead.

### 6.3 Rainfall

| Effect | Rule |
|---|---|
| Infiltration | Rate limited by `relDensity[L0]` and `surfaceCap`; excess becomes runoff |
| Runoff/erosion | Scales with slope, low residue cover, high fines. Removes OM and nutrients from the cell and can deposit downslope — visible over years as lighter hilltops and darker hollows |
| Capping | `ΔsurfaceCap = rainIntensity × finesFraction × (1 − residueCover) × (1 − OM/8)` — this is the punishment for over-cultivating |
| Slumping | Over-fine seedbeds settle: `relDensity[L0] += 0.05`, `aggregateSize -= 20%` |
| Leaching | `nitrateN` moves down with drainage water and eventually out of the profile. Autumn-applied N on light land should largely disappear by spring |

**Capping is the mechanic that makes seedbed quality a hump function.** A dusty, over-worked seedbed plus 20 mm of hard rain equals a crust the crop cannot push through, and a visible patchy field for the rest of the year.

### 6.4 Biological loosening

Slow, cheap, and worth making genuinely competitive with steel:

- **Roots:** deep-rooting crops (oilseed rape, lucerne, fodder radish, chicory) reduce `relDensity[L2]` by 0.01–0.03 per season and leave channels that improve future infiltration.
- **Earthworms:** population as a slow cell variable, boosted by residue and OM, suppressed by intensive tillage (especially the rotavator and the plough) and by waterlogging. Contributes ongoing structural regeneration and residue incorporation.
- **Grass leys:** 2–3 years of grass should measurably rebuild OM and structure. Gives crop rotation a soil-based justification beyond disease breaks.
- **Cover crops:** biomass → OM, roots → structure, uptake → holds N over winter against leaching, canopy → protects against capping and erosion. Costs seed and a establishment window.

### 6.5 Residue decomposition

```
decayRate = f(temperature, moisture, C:N ratio, contactWithSoil)
```

- Surface residue decays much slower than incorporated residue — that's the whole point of leaving it.
- **N immobilisation:** decomposing high-C:N straw temporarily locks up soil N. Incorporating a big straw load then drilling immediately should cause visible early-season N deficiency. Fixes: more N, or delay, or bale the straw (and lose the OM).
- Residue cover protects against capping and erosion, but slows spring warming and drying — a genuine trade-off in a cold, wet spring.

---

## 7. Suggested configuration schema

Keep every number above in data, not code, so you can rebalance without recompiling.

```csharp
public sealed class ImplementSoilProfile
{
    public string Id;
    public float MinDepthCm, MaxDepthCm;

    // Primitive 1
    public float[,] TransferMatrix;        // 4x4, generated from inversion+mixing at load

    public float Inversion;                // 0..1
    public float Mixing;                   // 0..1

    // Primitives 2-3
    public float TargetAggregateMm;        // scaled by texture at runtime
    public float FragmentationRate;        // k
    public float FinesGeneration;

    // Primitives 4-6
    public float LooseningDeltaRD;         // applied within working depth
    public float PanDeltaRD;               // at working-depth boundary
    public float SmearPanDeltaRD;          // additional, gated by W_smear
    public float ConsolidationDeltaRD;     // L0/L1

    // Primitive 7
    public float LevellingFactor;          // negative = increases roughness

    // Primitive 8
    public float ResidueBurialFraction;
    public float ResidueSizingFactor;

    // Primitive 9
    public float DormancyBreakFraction;    // of seeds moved into germination zone
    public float SeedlingKillEfficacy;     // vs weeds at white-thread stage
    public float RhizomeMultiplier;        // >1 propagates, <1 kills

    // Moisture response
    public float ThetaOptLow, ThetaOptHigh;
    public float SmearSensitivity;
    public float DryDraftPenalty;

    // Primitive 10
    public float DraftKnPerMeter;
    public float PtoKwPerMeter;            // 0 for passive implements
    public float RefSpeedKmh;
    public float FuelLitresPerHa;
    public float WearCostPerHa;

    // Gates
    public bool  RequiresDryForEffect;     // subsoiler
    public bool  RequiresLooseSoil;        // spring-tine harrow
    public float MinClayContent;           // mole plough
    public float WorkedAreaFraction;       // 1.0 normally, ~0.3 for strip-till
}
```

Generate `TransferMatrix` from `Inversion` and `Mixing` at load time rather than hand-authoring 16 numbers per implement:

```
M = lerp(Identity, MixingMatrix, Mixing)
M = lerp(M, ReversalMatrix, Inversion)
M = restrictToWorkingDepth(M, depth)
```

---

## 8. Validation scenarios

If the model is right, these should emerge without being scripted. Use them as tests.

1. **Wet autumn ploughing on clay** → cemented clods survive winter if frosts are mild → power harrow can't fix them → poor seedbed → patchy emergence → visible yield penalty at harvest, 10 months after the decision.
2. **Continuous discing, never ploughing** → surface seedbank accumulates → weed pressure climbs year on year → couch spreads via rhizome fragmentation → eventually forces a rescue plough.
3. **Same ploughing depth every year** → pan builds at 25 cm → waterlogging above it → shallow rooting → drought stress in a dry June despite adequate subsoil moisture.
4. **Subsoil in September (dry), then run loaded trailers over it in October (wet)** → worse than never subsoiling.
5. **Over-worked seedbed + heavy rain** → capping → emergence failure in the smoothest, best-looking part of the field.
6. **Stale seedbed programme** → 2–3 shallow passes with kills → seedbank drops sharply → lower herbicide spend next year, at the cost of a delayed drilling date and lower yield potential from late sowing.
7. **Five years of controlled traffic** → interior yields diverge visibly from headlands.
8. **Ten years of rotavating** → OM decline → reduced water holding → the farm becomes drought-sensitive with no single identifiable cause.
9. **Cover crop before spring cropping on light land** → retained N visible in spring soil test vs bare fallow control.
10. **Autumn plough on clay + hard winter** → spring seedbed with no secondary cultivation at all. The player who understands frost tilth saves two passes.

---

## 9. Implementation priorities

Not everything above is needed at once. Suggested order:

**Phase 1 — the spine.** Moisture, `relDensity` (L0–L2), `aggregateSize`, the transfer matrix, the workability curve. Implements: plough, disc, power harrow, roller, drill. This alone already produces scenarios 1, 3 and 5.

**Phase 2 — biology.** Weed seedbank by depth, dormancy break, residue pools, N. Adds scenarios 2 and 6 and the stale-seedbed loop.

**Phase 3 — long game.** OM, earthworms, cementation, freeze–thaw, structural fragility, CTF. Adds the multi-year consequences that make the simulation feel deep rather than fiddly.

**Phase 4 — the information economy.** Soil sampling, penetrometer, yield maps, variable-rate application. Hides the complexity behind discoverable knowledge and gives the whole system a progression arc.
