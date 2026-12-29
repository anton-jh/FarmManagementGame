# Soil

**Status: Considered (written 2026-12-29, for review).** Overview in 04-farming-model.

The numbers are starting points for tuning. 12-evidence says which rest on published figures. `clamp` limits a value to 0–1, and `ramp(x, a, b)` rises from 0 at a to 1 at b.

## 1. State

### 1.1 Fixed for each pixel

| Value | Clay | Loam | Sand |
|---|---|---|---|
| Clay share | 0.42 | 0.18 | 0.05 |
| Water the soil can hold for plants, mm per cm of depth | 1.65 | 1.55 | 0.85 |
| Drainage, share of excess water that leaves per day | 0.35 | 0.65 | 1.0 |

- Soil types are data. More can be added between these three.
- **Drainage** varies within a type. Hollows get less, from a wetness map worked out once from the ground heights.

### 1.2 Stored for each pixel

| Value | Unit | Range |
|---|---|---|
| Seedbed water, 0–5 cm | mm | 0 to capacity, more while it rains |
| Topsoil water, 5–25 cm | mm | 0–1.38 × capacity |
| Subsoil water, 25–120 cm | mm | 0 upwards. Water above capacity drains |
| Tilth | – | 0 clods, 0.6 ideal crumbs, 1 dust |
| Topsoil compaction | – | 0 loose, 1 solid |
| Deep compaction, below ploughing depth | – | 0–1 |
| Residue on the surface | t/ha | 0 upwards |
| Buried residue, and its nitrogen | t/ha, kg/ha | 0 upwards |
| Available nitrogen, topsoil and subsoil | kg/ha | 0 upwards |

Weeds are in 10, §6. A layer's **wetness** is its water divided by its capacity.

## 2. Daily step

### 2.1 Water

1. Rain fills the seedbed, and the excess goes to the topsoil.
2. What the topsoil can't hold above 1.38 × capacity runs off.
3. The topsoil passes its excess down: `excess × drainage × (1 − 0.8 × deep compaction)`. This is how a compacted layer leaves water standing above it.
4. The subsoil loses 60% of its excess per day to the drains.
5. Bare ground evaporates from the seedbed. It slows as the seedbed dries, and residue halves it at most.
6. The topsoil slowly wets the seedbed from below.

Drainage carries nitrogen with it (§2.3). Crops take water in 10, §4.

### 2.2 Structure

| Event | Effect |
|---|---|
| Frost night on wet ground | Tilth moves towards 0.62 by `0.014 × clay factor`. Topsoil compaction falls by up to 1.2% |
| More than 10 mm of rain on open ground | Fine tilth settles a little |
| Time | Topsoil compaction falls by about 10% a year, deep compaction by about 2% |
| Under a ley | About 25% and 6% a year |

`clay factor = clamp(2.5 × clay share)`. Frost improves clods but never repairs dust.

### 2.3 Residue and nitrogen

- **Humus** releases up to 0.42 kg N/ha a day in warm, moist soil. It is a fixed source until soil life is added.
- **Buried residue** decays by up to 1.1% a day in warm, moist soil.
  - Microbes keep 9 kg of nitrogen for each tonne. Straw holds about 5, so it first **ties up** nitrogen from the soil. Clover, beet tops and ploughed-in leys hold more, so they **release** it.
  - The nitrogen taken is added to the buried residue, and comes back later.
- **Surface residue** decays about four times more slowly. This is what separates leaving from burying.
- **Leaching:** drainage moves nitrogen from topsoil to subsoil and out, in proportion to the water that passes.
- **Loss as gas:** up to 1.2% a day while the topsoil is waterlogged and warm.

## 3. Field work

### 3.1 Moisture decides the result

Every implement has a range of wetness in which it works fully, `[low, high]`:

```
effect   = ramp(wetness, low − 0.2, low) × ramp(high + 0.2 − wetness, 0, 0.2)
too wet  = clamp((wetness − high) / 0.35) × smearing
```

- Below the range, the implement does less.
- Above it, it does less **and** harms the soil.
- The wetness is that of the layers it works in. A subsoiler looks at the subsoil.

### 3.2 What an implement does

In this order. Several implements on one vehicle work from front to back (07).

1. **Turns up raw soil.** Tilth moves towards the raw state by `turnover`. Raw soil is about 0.5 on sand and down to 0.12 on heavy clay.
2. **Breaks clods.** If tilth is below the implement's target, it rises by `(target − tilth) × rate × effect × (1 − 0.5 × clay)`, where `clay = clamp(2.2 × clay share)`.
3. **Smears,** if too wet: tilth falls by up to half, and topsoil compaction rises by up to 0.18.
4. **Loosens** topsoil and deep compaction by its shares.
5. **Buries residue** by its share.
6. **Moves weed seeds** between the surface and deeper soil, by its inversion and mixing.
7. **Kills** weeds and crop by its shares.

| Implement | Range | Turnover | Target | Rate | Loosens topsoil / deep | Buries | Inversion | Kills weeds | Smearing |
|---|---|---|---|---|---|---|---|---|---|
| Plough | 0.45–0.95 | 1.0 | 0.25 | 0.30 | 85% / – | 95% | 0.95 | 98% | 0.9 |
| Cultivator | 0.35–0.95 | 0.4 | 0.45 | 0.50 | 25% / – | 40% | 0, mixes 0.15 | 85% | 0.5 |
| Power harrow | 0.35–0.95 | 0.1 | 0.66 | 0.75 | 5% / – | 20% | 0, mixes 0.05 | 90% | 0.6 |
| Subsoiler | 0–0.62 | 0 | – | – | 30% / 65% | – | – | – | 0.9 |

Still to be given numbers: roller, disc harrow, direct drill, row hoe, slurry and dung spreaders. Lifting beet is a pass too (10, §10).

### 3.3 Traffic

Every wheel presses the ground, whether the machine is working or only driving through.

```
topsoil: += (1 − compaction) × 0.45 × pressure × W(topsoil, 0.6, 1.1) × share
deep:    += (1 − compaction) × 0.12 × x × √x × W(subsoil, 0.6, 1.0) × share
x = max(0, (tonnes per wheel − 3) / 5)
W(layer, a, b) = 0.08 + 0.92 × smooth step of the layer's wetness from a to b
```

- `share` is how much of the working width runs under wheels.
- `pressure` is the tyre pressure against a hard, fully loaded tyre. It only matters near the surface. Deep damage follows from the load, so wider tyres don't prevent it.
- Wheels also break standing plants. In a ley, up to 6% of the plants under the wheels are lost on wet ground.
- Headlands and tramlines come from the vehicles' paths. Nothing is added for them.

## 4. Fit for work

- **By moisture:** each job has a wetness limit, such as about 0.95 for a spring seedbed and 0.98 for autumn drilling.
- **By weather:** no more than a little rain on the day, and calm air for spraying.
- A field is fit when a certain share of its area is (07).
- The player may ignore this. The preview shows the damage (11).

## 5. Storage and cost

Estimated with 1–2 bytes per value:

| Group | Bytes per pixel | Held for |
|---|---|---|
| Soil type and drainage | 4 | Always |
| Soil state and weeds | 34 | Always |
| Crop | 18 | While something grows |
| Yield breakdown | 18 | While something grows |
| Crop lying on the ground | 4 | Only while it lies there |
| **Most at once** | **78** | |

- Only field pixels need this. At 1 m, 400 ha take about 150 MB bare and up to about 310 MB while everything grows.
- **Slow values need room for small steps.** Deep compaction recovers by less than 0.0001 a day. In one byte it would never move, and in two bytes the smallest steps are still lost. Such values need a finer scale, or recovery applied once a month.
- Measured with the prototype, on a 4-core cloud container: 74 ns per pixel per day on one thread, 29 ns on four. That is about 116 ms per game day for 400 ha, without field work, vehicles or drawing. The prototype stores plain floats (152 bytes per pixel), not packed values.
- **A daily pass over all field pixels is affordable,** so no pixel needs catching up later. Frost and rain are handled on the day they happen.

## 6. Data

One entry per implement. Adding an implement means adding data:

```jsonc
{
  "id": "powerHarrow",
  "soil": {
    "wetnessRange": [0.35, 0.95], "turnover": 0.1, "tilthTarget": 0.66, "tilthRate": 0.75,
    "loosensTopsoil": 0.05, "loosensDeep": 0, "buriesResidue": 0.2,
    "inversion": 0, "mixing": 0.05, "killsWeeds": 0.9, "killsCrop": 0.6, "smearing": 0.6
  },
  "wheels": { "tonnesPerWheel": 2.2, "pressure": 0.6, "shareOfWidth": 0.25 },
  "fuelLitresPerHa": 14
}
```
