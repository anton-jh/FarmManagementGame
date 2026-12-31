# Soil

**Status: Considered (written 2026-12-29, for review),** except for water within the day (§2.1). Overview in 04-farming-model.

The numbers are starting points for tuning. 12-evidence says which rest on published figures. `clamp` limits a value to 0–1, and `ramp(x, a, b)` rises from 0 at a to 1 at b.

## 1. State

### 1.1 Fixed for each pixel

| Value | Clay | Loam | Sand |
|---|---|---|---|
| Clay share | 0.42 | 0.18 | 0.05 |
| Water the soil can hold for plants, mm per cm of depth | 1.65 | 1.55 | 0.85 |
| Drainage, share of excess water that leaves per day | 0.35 | 0.65 | 1.0 |

- Soil types are data. More can be added between these three.
- **Nitrogen release** differs from field to field and within a field, whatever the soil type: from about 0.15 to 1.0 kg N/ha a day in warm, moist soil. It stays the same through a game until soil life is added (04).
- **Drainage** varies within a type. Hollows get less, from a wetness map worked out once from the ground heights.

### 1.2 Stored for each pixel

| Value | Unit | Range |
|---|---|---|
| Seedbed water, 0–5 cm | mm | 0 to capacity |
| Topsoil water, 5–25 cm | mm | 0–1.38 × capacity |
| Subsoil water, 25–120 cm | mm | 0 upwards. Water above capacity drains |
| Tilth | – | 0 clods, 0.6 ideal crumbs, 1 dust |
| Topsoil compaction | – | 0 loose, 1 solid |
| Deep compaction, below ploughing depth | – | 0–1 |
| Residue on the surface | t/ha | 0 upwards |
| Buried residue, and its nitrogen | t/ha, kg/ha | 0 upwards |
| Available nitrogen, topsoil and subsoil | kg/ha | 0 upwards |
| pH | – | About 4.8–7.5 |
| Freshly loosened subsoil | – | 1 after subsoiling, fading towards 0 |

**Fields start different.** At the start of a game, deep compaction, weed seeds, nitrogen and pH vary between fields and within them. Attention only pays when they do (12, §4). How the starting values are spread is open (06, question 4).

Weeds are in 10, §6. A layer's **wetness** is its water divided by its capacity.

## 2. Daily step

### 2.1 Water

1. Rain fills the seedbed, and the excess goes to the topsoil.
2. What the topsoil can't hold above 1.38 × capacity runs off.
3. The topsoil passes its excess down: `excess × drainage × (1 − 0.8 × deep compaction) × (1 − 0.75 × topsoil compaction)`. This is how a compacted layer leaves water standing above it.
4. The subsoil loses 60% of its excess per day to the drains.
5. Bare ground evaporates from the seedbed. It slows as the seedbed dries, and residue halves it at most.
6. The topsoil slowly wets the seedbed from below.

Drainage carries nitrogen with it (§2.3). Crops take water in 10, §4.

**Within the day (decided, 2026-12-31),** field work and traffic meet the ground as it is at that hour:

- **Seedbed:** the stored value plus today's rain so far, minus today's drying so far.
- **Topsoil:** the stored value plus what today's rain so far has passed down, by rules 1 and 2. It doesn't dry or drain until the step.
- **Subsoil:** the stored value. It changes only in the step.
- These values are worked out, never stored. The step starts from the stored values and the whole day's weather, so no rain counts twice.

### 2.2 Structure

| Event | Effect |
|---|---|
| Frost night on wet ground | Tilth moves towards 0.62 by `0.014 × clay factor`. Topsoil compaction falls by up to 1.2% |
| More than 10 mm of rain on open ground | Fine tilth settles a little |
| Time | Topsoil compaction falls by about 10% a year, deep compaction by about 2% |
| Under a ley | About 25% and 6% a year |
| Freshly loosened subsoil | Settles by about 0.25% a day, so most of it takes a year or more |

`clay factor = clamp(2.5 × clay share)`. Frost improves clods but never repairs dust.

### 2.3 Residue and nitrogen

- **Humus** releases nitrogen every day, up to the field's own rate (§1.1) in warm, moist soil.
- **Buried residue** decays by up to 1.1% a day in warm, moist soil.
  - Microbes keep 9 kg of nitrogen for each tonne. Straw holds about 5, so it first **ties up** nitrogen from the soil. Clover, beet tops and ploughed-in leys hold more, so they **release** it.
  - The nitrogen taken is added to the buried residue, and comes back later.
- **Surface residue** decays about four times more slowly. This is what separates leaving from burying.
- **Leaching:** drainage moves nitrogen from topsoil to subsoil and out, in proportion to the water that passes.
- **Loss as gas:** up to 1.2% a day while the topsoil is waterlogged and warm.

### 2.4 Acid soil and lime

- **Fertiliser** lowers the pH by about 0.05 for 130 kg N/ha. So well-fed fields turn acid over the years.
- **One dressing of lime** raises it by about 0.7 on sand and 0.45 on heavy clay.
- **Below about 6.3** roots work worse. Beet, clover and barley suffer most, wheat less and grass least (10, §4.2). Above about 7.1 every crop loses a little.
- So lime pays well on an acid field and is wasted on a good one. Only a soil test tells them apart before the crop does.

## 3. Field work

### 3.1 Moisture decides the result

Every implement has a range of wetness in which it works fully, `[low, high]`:

```
effect   = ramp(wetness, low − 0.2, low) × ramp(high + 0.2 − wetness, 0, 0.2)
too wet  = clamp((wetness − high) / 0.35) × smearing
```

- Below the range, the implement does less.
- Above it, it does less **and** harms the soil.
- The wetness is that of the layers it works in, at that hour (§2.1). A subsoiler looks at the subsoil.

### 3.2 What an implement does

In this order. Several implements on one vehicle work from front to back (07).

1. **Turns up raw soil.** Tilth moves towards the raw state by `turnover`. Raw soil is about 0.5 on sand and down to 0.12 on heavy clay.
2. **Breaks clods.** If tilth is below the implement's target, it rises by `(target − tilth) × rate × effect × (1 − 0.5 × clay)`, where `clay = clamp(2.2 × clay share)`.
3. **Smears,** if too wet: tilth falls by up to four fifths on clay and a third on sand, and topsoil compaction rises by up to 0.9. The harm must be this large for waiting to pay (12, §4).
4. **Loosens** topsoil and deep compaction by its shares. Loosened subsoil packs again more easily (§3.3).
5. **Buries residue** by its share.
6. **Moves weed seeds** between the surface and deeper soil, by its inversion and mixing.
7. **Kills** weeds and crop by its shares.

| Implement | Range | Turnover | Target | Rate | Loosens topsoil / deep | Buries | Inversion | Kills weeds | Smearing |
|---|---|---|---|---|---|---|---|---|---|
| Plough | 0.45–0.95 | 1.0 | 0.25 | 0.30 | 85% / – | 95% | 0.95 | 98% | 0.9 |
| Cultivator | 0.35–0.95 | 0.4 | 0.45 | 0.50 | 25% / – | 40% | 0, mixes 0.15 | 85% | 0.5 |
| Power harrow | 0.35–0.95 | 0.1 | 0.66 | 0.75 | 5% / – | 20% | 0, mixes 0.05 | 90% | 0.6 |
| Subsoiler | 0–0.70 | 0 | – | – | 30% / 70% | – | – | – | 0.9 |

**Ploughing wet ground** also presses the furrow bottom, where the tractor's wheels run: up to 0.02 more deep compaction each time.

Still to be given numbers: lime spreader, roller, disc harrow, direct drill, row hoe, slurry and dung spreaders, potato planter and ridger. Lifting beet and potatoes is a pass too (10, §10).

### 3.3 Traffic

Every wheel presses the ground, whether the machine is working or only driving through.

```
topsoil: += (1 − compaction) × 0.45 × pressure × W(topsoil, 0.6, 1.1) × share
deep:    += (1 − compaction) × 0.09 × x × √x × W(subsoil, 0.6, 1.0) × share × (1 + 2.5 × freshly loosened)
x = max(0, (tonnes per wheel − 3) / 5)
W(layer, a, b) = 0.08 + 0.92 × smooth step of the layer's wetness from a to b
```

- `share` is how much of the working width runs under wheels.
- **Heaviest in the prototype,** in tonnes per wheel: 9 for a loaded lifter of beet or potatoes, 7 for chopping maize with loaded trailers, 6.5 for a combine.
- `pressure` is the tyre pressure against a hard, fully loaded tyre. It only matters near the surface. Deep damage follows from the load, so wider tyres don't prevent it.
- Wheels also break standing plants. In a ley, up to 6% of the plants under the wheels are lost on wet ground.
- Headlands and tramlines come from the vehicles' paths. Nothing is added for them.

## 4. Fit for work

- **By moisture:** each job has a wetness limit, such as about 0.95 for a spring seedbed and 0.98 for autumn drilling.
- **By weather:** no more than a little rain on the day, and calm air for spraying. Threshing and collecting hay also want the dew gone (08, §3.1).
- A field is fit when a certain share of its area is (07).
- The player may ignore this. The preview shows the damage (11).

## 5. Storage and cost

Estimated with 1–2 bytes per value:

| Group | Bytes per pixel | Held for |
|---|---|---|
| Soil type, drainage and nitrogen release | 5 | Always |
| Soil state | 26 | Always |
| Weed seeds and weed plants | 26 | Always |
| Sick ground, three crop families | 6 | Always |
| Main crop, with disease and falling over | 20 | While it grows |
| Grass and clover, undersown or as a ley | 22 | While they grow |
| Season record | 6 | While something grows |
| Crop lying on the ground | 4 | Only while it lies there |
| **Most at once** | **115** | |

- Only field pixels need this. At 1 m, 400 ha take about 250 MB bare and up to about 460 MB while everything grows.
- **Slow values need room for small steps.** Deep compaction recovers by less than 0.0001 a day. In one byte it would never move, and in two bytes the smallest steps are still lost. Such values need a finer scale, or recovery applied once a month.
- **Measured with the prototype,** on a 4-core cloud container: about 340–410 ns per pixel per day on one thread, and 140–160 ns on four. That is about 0.6 s per game day for 400 ha, without field work, vehicles or drawing. It stores plain floats (328 bytes per pixel) and nothing in it is optimised.
- **That is too slow for the highest speed.** At 1 day per second it would take about 60% of four processor cores' time. At 12 hours per second, the speed goal in 05, it would take about 30%.
- **So speed has to be designed in:** values stored apart by use, no work for plants that aren't there, and tables instead of powers and exponentials. None of this has been measured. Spreading the step over frames (03, The daily step) avoids a freeze at midnight, but doesn't reduce the work.
- One step a day means that no pixel ever has more than one day to catch up. Frost counts from the midnight after it.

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
