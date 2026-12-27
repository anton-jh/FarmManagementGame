# Implement types

Evidence labels and proposal numbers are explained in README. Source codes are in sources.md. "Spec" means 04a §3 and §4.

## Primary tillage

### Mouldboard plough

| Effect | Evidence | Spec |
|---|---|---|
| Residue buried | 95% cereal, 98% fragile [A: WEPP9] | 90% |
| Fresh seed buried | 95% [A: AHDB-SEED] | 85% to L2, 10% to L1 |
| Old seed brought up | 35% [A: AHDB-SEED] | 70% of L2, 15% of L1 |
| Roughness left | 43 mm, the highest of any implement listed [A: WEPP7] | "−0.9 (worse)" |
| Draft at 25 cm, 7 km/h | 22.5 kN/m clay, 10.1 sand [C from D497] | Not set; fuel 22 l/ha |

- Draft grows with the square of speed; tines and discs grow linearly. [A: D497]
- Seedlings usually emerge only from the top 5 cm, which is why burial controls weeds. [A: AHDB-SEED]
- AHDB advises ploughing occasionally, once in five years or more: ploughing again brings buried seed back up. [A: AHDB-SEED] This supports the spec's rescue plough.

### Deep tine cultivator (chisel plough)

| Point type | Residue buried, cereal / fragile [A: WEPP9] | Roughness [A: WEPP7] |
|---|---|---|
| Sweeps | 25% / 45% | 23 mm |
| Straight points | 30% / 50% | 23 mm |
| Twisted points | 40% / 65% | 26 mm |
| Spec | 55% | |

- The point type matters more than the frame. Points could be a choice on one machine. [C]
- Adding leading discs raises burial (twisted points: 60% / 75%). [A: WEPP9]
- Surface seeds stay mainly in the top 6 cm, even when working at 23 cm. [A: SEEDCH] The spec mixes them too evenly (P4).
- Seeds from below collected at one depth, about 12 cm, probably by falling into the slot behind the tine. [A: SEEDCH]

### Subsoiler

- Set the wing 2–3 cm below the compacted layer. [A: AHDB-LOOSE] This supports the spec's rule on depth and pan depth.
- Shallow leading tines reduce the lift the deep tines need. Wing lift height sets the degree of loosening. [A: AHDB-LOOSE]
- The aim is vertical cracks. A compressed channel means it failed. [A: AHDB-LOOSE] This is a good thing to show in a soil pit.
- An extra 5 cm of depth can double fuel use. [A: AHDB-LOOSE] D497 has draft growing only in proportion to depth, so the two disagree.
- Loosening fades. On a loamy sand after five years, density at 22.5 cm in untrafficked rows was: [A: RAPER]

| Subsoiling | g/cm³ |
|---|---|
| None | 1.65 |
| Once, at the start | 1.61 |
| Every year | 1.53 |

- Low-disturbance legs bury 15% / 20% of residue and V-rippers 20% / 30%. [A: WEPP9] The spec has 5–10%.

## Secondary tillage

### Disc harrow

| Type | Residue buried, cereal / fragile [A: WEPP9] | Spec |
|---|---|---|
| Tandem, light, on stubble | 25% / 55% | |
| Tandem, finishing | 50% / 70% | Compact: 45% |
| Tandem, heavy | 65% / 85% | |
| Offset, heavy | 60% / 85% | Heavy: 60% |

- Offset discs leave a rough surface (38 mm), close to a plough. Tandem discs leave 26 mm. [A: WEPP7]
- Discs can cut or compress clods, but smear and compact when they press on plastic soil. [A: AHDB-LOOSE] This supports the spec's high smear value.
- A disc working at 11 cm disturbed only shallow seeds. [A: SEEDCH]

### Shallow tine cultivator

- Buries 15–40% of cereal residue with sweeps, and 35–55% with duckfoot points. [A: WEPP9] The spec's 35% fits.
- Leaves 15 mm roughness. [A: WEPP7]
- At 5–10 cm, few old seeds come up and few fresh seeds go below germination depth. [A: AHDB-SEED] This supports the stale seedbed mechanic.

### Harrows (spring, spike, flexible tine)

| Type | Residue buried, cereal / fragile [A: WEPP9] | Roughness [A: WEPP7] | Draft [A: D497] |
|---|---|---|---|
| Spring tooth | 15% / 25% (coil tine) | 15 mm | 2.0 kN/m |
| Spike tooth | 20% / 30% | 15 mm | 0.6 kN/m |
| Flexible / coil tine | 20% / 25% (flex tine) | 18 mm | 0.25 kN/m (coil tine) |

- The three sources name types differently, so the rows are approximate matches. [C]
- Draft in D497 doesn't depend on texture, speed or depth for these. [A]
- The spec buries 10%, slightly low.

### Power harrow

The best single study found: 3 m machine with packer roller, 150 mm deep, silty clay loam ploughed at 250 mm. [A: VARANI]

| Test | Forward km/h | Rotor rpm | Mean clod mm | Fuel l/ha |
|---|---|---|---|---|
| T1 | 5.5 | 222 | 18.7 | 18.6 |
| T2 | 5.5 | 345 | 14.6 | 18.9 |
| T3 | 4.0 | 251 | 17.4 | 24.9 |
| T4 | 2.5 | 184 | 17.7 | 25.0 |
| T5 | 3.7 | 352 | 17.2 | 27.6 |
| T6 | 2.2 | 488 | 15.2 | 43.6 (46.6 in the paper's text) |

- Clod size follows how hard the tines hit the soil. The link is moderate (R² 0.57).
- Fuel per hectare follows how many times the tines pass over the same soil.
- So driving fast with a fast rotor was both finest and nearly cheapest, limited by tractor power. Driving slowly wasted fuel.
- This makes a good player setting (P9). It also gives a reason to own a bigger tractor. [C]
- The spec's 14 l/ha is below all six tests, but they worked at the spec's maximum depth.
- Vertical seed movement is small (README, finding 3). Bead tests found it can carry seeds forward more than 0.5 m. [B: GRUNDY]

### Rotavator

- Buries 75% / 90% at 15 cm and 50% / 70% at 7.5 cm. [A: WEPP9] The spec's 80% suits deep work only, so burial should depend on depth.
- Leaves 15 mm roughness, no smoother than a shallow cultivator. [A: WEPP7]
- One study found the largest compaction below working depth with a rotavator, and the least with a power harrow. [B: SJAR] This fits the spec's ranking of the two.

### Vertical tillage, passive rotary harrow

No usable data found.

## Rollers

| Type | Residue buried, cereal / fragile [A: WEPP9] | Roughness [A: WEPP7] | Draft [A: D497] |
|---|---|---|---|
| Packer roller | 5% / 10% | 10 mm | 0.6 kN/m |
| Roller harrow (cultipacker) | 30% / 40% | 10 mm | 2.6 kN/m |

- Rollers leave the smoothest surface of the main implement groups. [A: WEPP7]
- The American roller harrow is probably not a match for a Cambridge roller: its draft is over four times a packer's. [C]
- **Consolidation:** three light packers barely changed density. More than doubling the weight added 0.016–0.027 g/cm³; six passes added 0.037–0.059. [A: LYLES]
- **Heavier rollers:** 196–479 kg per metre did raise density in the top 10 cm of a barley field, and improved emergence. [B: GURSOY] Weight per metre is therefore a sensible machine figure.
- **Rolling wet:** rolling at high moisture gave the lowest emergence. [B: BROWN] This supports the spec's wet-rolling penalty.
- **Rolling after drilling** is advised when seed-to-soil contact is poor. [A: AHDB-DD]
- **Packing before tillage:** denser, moister soil broke into more large clods when a tine passed through. [A: LYLES] The spec's clod target depends on texture only; compacted ground should come up cloddier. [C]

## Seeders

Opener data is in data-tables §4.

| Type | Strengths | Weaknesses |
|---|---|---|
| **Double disc** (V slot) | Little surface disturbance, handles residue | Compacts and smears the slot, hair-pins straw, slot hard to close |
| **Angled single disc** (U slot) | Handles residue without blocking, little or no smear | Hair-pins straw, slot can be hard to cover in the wet |
| **Tine / hoe** (U slot) | No hair-pinning, steady depth in heavy residue | Blocks with residue, smears wet slots, wears fast |
| **Winged** (inverted-T slot) | Closes its own slot, best emergence in dry soil | Smears the base; simple versions handle residue poorly, disc versions are costly and need more pull |
| **Powered strip** | Aerates wet soil | Compacts the base slightly, can plug in sticky soil |

All from [A: FAO], except steady hoe depth [A: MDPI-HOE]. The book says some of its authors' own work led to a commercial winged opener, Cross Slot, so the winged opener's high ranking needs independent support.

**Hair-pinning** gets worse with: [A: FAO]

- damp or fibrous straw
- soft soil (firm ground helps the disc cut)
- blunt discs
- low speed

The spec uses only residue × moisture. Soil density and speed are already known to the model and could be added cheaply. [C]

**Slot smearing** matters only if the slot stays open and dries: the smear, 1–2 mm thick, then sets into a crust that roots can't cross. [A: FAO] This is the same wet-then-dry pattern as `cementation`. [C]

**Heavy residue:** at 90% cover, emergence with a double disc fell to 60%; a hoe opener wasn't affected (maize, no-till). [A: MDPI-HOE]

**Weeds:** a drill moves surface seeds down to about 1 cm. [A: SEEDCH] The model's 5 cm top layer can't show this, so a drill's weed flush needs its own parameter. [C]

### Types still to research

- Precision planters (maize, beet)
- Power harrow and drill combinations
- Cultivator drills and air seeders
- Broadcasting, and seeding from a subsoiler

Only draft (planters, pneumatic drills) and residue burial (planters) were found for these so far.

## Strip-till

- Disturbs 30–40% of the surface. [A: WEPP7] The spec has 25–30%.
- Buries 30% / 40–45% of residue over the *whole* surface. [A: WEPP9] The spec's 50% inside the band is only about 15% overall. [C]
- Nearly all residue in the band must therefore be buried or pushed aside. [C]
