# Data tables

Published values next to the spec's (04a §3). Labels and proposal numbers are explained in README. Source codes are in sources.md.

## 1. Residue buried in one pass

Fraction of surface residue cover buried. [A: WEPP9 table 9.5.1]

- **Cereal** = the source's non-fragile class (wheat, oats, rye, maize).
- **Fragile** = oilseed rape, soya, vegetables, autumn-sown cover crops. [A: AY280]

| Implement (source's name) | Cereal | Fragile | Spec implement | Spec |
|---|---|---|---|---|
| Plough, mouldboard, 8" deep | 0.95 | 0.98 | Mouldboard plough | 0.90 |
| Paratill/paraplow | 0.15 | 0.20 | Subsoiler, low disturbance | 0.05 |
| Subsoiler, V ripper | 0.20 | 0.30 | Subsoiler, winged | 0.10 |
| Chisel plough, sweeps | 0.25 | 0.45 | Deep tine | 0.55 |
| Chisel plough, straight points | 0.30 | 0.50 | Deep tine | 0.55 |
| Chisel plough, twisted points | 0.40 | 0.65 | Deep tine | 0.55 |
| Disk chisel plough, twisted points | 0.60 | 0.75 | Deep tine with leading discs | 0.55 |
| Field cultivator, primary, 6–12" sweeps | 0.40 | 0.50 | Shallow tine | 0.35 |
| Field cultivator, secondary, 6–12" sweeps | 0.25 | 0.45 | Shallow tine | 0.35 |
| Disk, tandem, finishing | 0.50 | 0.70 | Disc harrow, compact | 0.45 |
| Disk, offset, heavy | 0.60 | 0.85 | Disc harrow, heavy | 0.60 |
| Harrow, spring tooth (coil tine) | 0.15 | 0.25 | Spring-tine harrow | 0.10 |
| Rotary tiller, 6" deep | 0.75 | 0.90 | Rotavator | 0.80 |
| Rotary tiller, 3" deep | 0.50 | 0.70 | Rotavator | 0.80 |
| Packer roller | 0.05 | 0.10 | Flat roller | 0 |
| Roller harrow (cultipacker) | 0.30 | 0.40 | No clear match | |
| Drill, single disk, conventional | 0.10 | 0.20 | Disc drill | 0.10 |
| Drill, double disk | 0.10 | 0.30 | Disc drill | 0.10 |
| Drill, no-till, smooth coulters, standing stubble | 0.10 | 0.25 | Disc drill | 0.10 |
| Drill, no-till, smooth coulters, flat residue | 0.25 | 0.40 | Disc drill | 0.10 |
| Drill, hoe opener | 0.35 | 0.50 | Tine drill | 0.25 |
| Planter, strip-till, row cleaners | 0.30 | 0.45 | Strip-till | 0.50 in band |

- The pairing of names is a judgement. [C]
- AY280 gives ranges for the same machines, often 20–30 points wide, because speed, depth and moisture matter. It is not independent evidence: it credits some of the same authors.
- Residue comes back up too: field cultivators can return as much as 20% of what earlier passes buried. [A: AY280]

## 2. Surface roughness and disturbed area

[A: WEPP7 table 7.5.1]

| Implement | Roughness left (mm) | Surface disturbed |
|---|---|---|
| Mouldboard plough | 43 | 1.0 † |
| Offset disc | 38 | 1.0 |
| Tandem disc | 26 | 1.0 |
| Chisel plough, twisted points | 26 | 1.0 |
| Chisel plough, sweeps or straight points | 23 | 1.0 |
| Harrow, flexible tine | 18 | 1.0 |
| Field cultivator | 15 | 1.0 |
| Harrow, spring or spike | 15 | 1.0 |
| Rotary tiller | 15 | 1.0 |
| Subsoiler, V ripper | 15 | 0.2 |
| Strip-till planter | 13 | 0.3–0.4 |
| Drill, conventional disc | 12 | 0.85 |
| Drill, hoe | 12 | 0.8 |
| Drill, no-till | 12 | 0.4–0.6 |
| Packer roller, roller harrow | 10 | 1.0 |
| Paraplow | 10 | 0.3 |

† The table prints 0.1 for the ordinary plough and 1.0 for a plough "with uphill furrow". The 0.1 looks like a misprint. [C]

How WEPP uses them:

- New roughness = implement roughness × disturbed fraction + old roughness × (1 − disturbed fraction). [eq. 7.5.1]
- Rain then smooths the surface. Buried residue slows that. [eq. 7.5.2–7.5.3]
- New density = old density − (old density − 0.667 × consolidated density) × disturbed fraction. [eq. 7.7.1]
- WEPP's authors say density after tillage is hard to predict, and that this is a classification scheme. [A]

### Settling after tillage

Rise in density (kg/m³) by rain since tillage, for soil loosened to 1,000 kg/m³. [C from WEPP7 eq. 7.7.9–7.7.10]

| Clay | 5 mm | 10 mm | 25 mm | 100 mm |
|---|---|---|---|---|
| 10% | 157 | 235 | 336 | 427 |
| 20% | 90 | 135 | 193 | 245 |
| 30% | 43 | 65 | 93 | 118 |
| 40% | 17 | 25 | 36 | 45 |

Light soil slumps far more than clay. This is a good reason not to loosen light land early. [C]

## 3. Draft and fuel

- Draft = texture factor × (A + B × speed + C × speed²) × width × depth. [A: D497]
- Coefficients are from the 2006 edition (D497.5). Later editions exist. Expect ±15–50%, depending on the machine. [A]
- Fuel is calculated here at full engine load, with 0.77 of PTO power reaching the drawbar, about 0.55 l per kWh. It leaves out turning and idling. [C]

| Implement and assumed setup | Draft kN/m: clay / loam / sand | Fuel l/ha: clay / loam / sand | Spec fuel |
|---|---|---|---|
| Plough, 25 cm, 7 km/h | 22.5 / 15.8 / 10.1 | 34 / 24 / 15 | 22 |
| Subsoiler, narrow, 45 cm, 6 km/h, 0.75 m legs | 17.4 / 12.2 / 7.9 | 27 / 19 / 12 | 24 |
| Subsoiler, winged, 45 cm, 5.5 km/h, 0.75 m legs | 22.0 / 15.4 / 9.9 | 34 / 23 / 15 | 28 |
| Deep tine, 20 cm, 10 km/h, 0.3 m spacing | 11.3 / 9.6 / 7.4 | 17 / 15 / 11 | 12 |
| Heavy offset disc, 15 cm, 11 km/h | 8.6 / 7.5 / 6.7 | 13 / 11 / 10 | 11 |
| Tandem disc, 10 cm, 13 km/h | 5.2 / 4.5 / 4.0 | 8 / 7 / 6 | 8 |
| Shallow tine, 7 cm, 14 km/h, 0.2 m spacing | 3.0 / 2.5 / 1.9 | 5 / 4 / 3 | 5 |

- The plough's lead over tines shrinks on sand: a deep tine at 25 cm needs 63% of the plough's draft on clay, but 91% on sand. [C] Min-till therefore saves most fuel on heavy land.
- D497 has no moisture term. The spec's `W_draft` still needs its own source.

Fixed draft, whatever the depth, speed or texture: [A: D497]

| Implement | kN/m |
|---|---|
| Coil tine harrow | 0.25 |
| Roller packer | 0.6 |
| Spike tooth harrow | 0.6 |
| Spring tooth harrow | 2.0 |
| Roller harrow | 2.6 |
| Hoe drill, secondary / primary | 2.9 / 6.1 |
| Pneumatic drill | 3.7 |

A wide grain drill needs 0.2 kN per row. A no-till drill with fluted coulters needs 0.72 kN per row on clay, falling to 79% of that on sand. [A: D497]

## 4. Wheat emergence by opener

No-till drilling. [A: FAO tables 6.1 and 6.2, Choudhary 1979]

| Opener | Dry soil, test 1 | Dry soil, test 2 | Moist soil, test 2 |
|---|---|---|---|
| Double disc | 27% | 10% | 42% |
| Hoe | 51% | 31% | 70% |
| Winged | 64% | 59% | 68% |

- **Double disc, dry:** most seeds germinated but the seedlings died before emerging (64–72%).
- **Hoe, dry:** in test 2, 47% of the seeds never germinated.
- **Moist soil:** hoe and winged openers perform the same.
- One wheat experimenter's trials, so use them for ranking, not as absolute values. [C]
