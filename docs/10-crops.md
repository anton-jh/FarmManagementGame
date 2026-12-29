# Crops

**Status: Considered (written 2026-12-29, for review).** Overview in 04-farming-model.

The numbers are starting points for tuning (12). `clamp` and `ramp` are defined in 09.

## 1. One model for every crop

Cereals, leys and root crops look very different, but they differ in only four ways. Each is data:

| | Grain | Ley | Root |
|---|---|---|---|
| **What is harvested** | Seed, made in a limited period | Leaves and stems | Root or tuber |
| **When growth ends** | At ripeness | Never. It regrows after each cut | At harvest. It has no ripe stage |
| **What harvest leaves** | Nothing alive | The plants, which regrow | Loosened, bare soil and leafy tops |
| **What the harvest date decides** | Moisture and losses | Amount against feed value | Amount against soil damage and frost |

An undersown crop is a second crop on the same ground, waiting for the first one to go (§8).

### 1.1 Stored for each pixel while a crop stands

| Value | Notes |
|---|---|
| Start day | Day drilled, or day of the last cut |
| Stand | Plants per m². For a ley, 0–1, where 1 is full |
| Root depth | cm |
| Nitrogen in the crop | kg/ha, including the roots of a ley |
| Growth so far | t/ha that can be harvested |
| Possible growth so far | t/ha |
| Losses so far | One account for each brake |
| Days waterlogged | Fades when it dries |
| Clover share | Leys only |
| Undersown stand | 0–1 |
| Which crop is on top | The main one or the undersown one. During harvest a field has both |

What the crop *is* belongs to the field. How it is doing belongs to the pixel.

## 2. Growth and brakes

### 2.1 A perfect day

```
possible = sunlight × efficiency × cover × ramp(temperature)
```

- It is the growth of a perfect crop: same crop, same weather, same cutting and harvest days, drilled on the ideal date, lacking nothing.
- `cover` is the share of sunlight the leaves catch, from the growth stage (§3).
- It counts only while the harvested part grows: from stem growth to ripeness for grain, from when the root starts to swell for beet, and always for a ley.

### 2.2 The brakes

Applied in this order. Each takes its share of what is left, and books it.

| | Brake | Share taken |
|---|---|---|
| 1 | Late start | Per day after the ideal date: 0.3% wheat, 0.45% barley. For beet, the leaf cover it is behind |
| 2 | Thin stand | §4.1 |
| 3 | Undersown crop | Up to 7%, by how strong the undersown crop is |
| 4 | Weeds | §6 |
| 5 | **Only the worst of these three each day:** | They limit the same growth |
| | – Too dry, or blocked roots | §4.2 |
| | – Short of nitrogen | §5 |
| | – Waterlogged | Nothing for the first 8 days of standing water, then rising to 65% after 60 days |
| 6 | Harvest losses | Booked at harvest (§11) |

- **Possible minus losses is exactly what is harvested.**
- Later brakes (leaf disease, soil-borne disease, lodging) go between 4 and 5.
- **Each brake stores its main reason** for the field, with a link to the pass or the weather behind it: *thin stand: cloddy seedbed, harrowed 28 September while too wet*.
- For a ley the accounts run for one year, from spring to winter, over all its cuts.

## 3. Growth stage

Worked out, never stored: the sum of daily temperatures since the start day, read from the farm's table (08, §3).

| Crop | Counted from | Key points, in degree days |
|---|---|---|
| Winter wheat | 1 March, above 0 °C | Grain counts from 250 to 1,650. Ripe at about 1,820 |
| Spring barley | Drilling, above 0 °C | Leaf cover from 130 to 560. Grain counts from 380 to 1,430. Ripe at about 1,620 |
| Sugar beet | Drilling, above 0 °C | Leaf cover from 250 to 900. The root swells from 550 |
| Ley | 16 March or the last cut, above 5 °C | Full cover after 150 in spring and 230 after a cut |

## 4. Stand, roots and water

### 4.1 Stand

```
stand = seed rate × best emergence × tilth × moisture × residue
tilth    = 1 − 1.7 × (distance from 0.6, beyond 0.1)
moisture = 0.45 + 0.55 × clamp(seedbed wetness / 0.45)
residue  = up to −12%
```

A thin stand takes `1 − (1 + h/t) × s / (s + h)`, where s is the stand, t the target and h the crop's ability to fill gaps:

| Crop | Target t | h | Loss at half the target |
|---|---|---|---|
| Winter wheat | 250/m² | 28 | 9% |
| Spring barley | 280/m² | 55 | 14% |
| Sugar beet | 9.5/m² | 2.2 | 16% |
| Ley | 1 | 0.35 | 21% |

- **Winter** thins wheat in hard frost without snow, and by standing water.
- Beet and potatoes stand in wide rows, so gaps stay gaps for longer, and weeds get more light (§6).

### 4.2 Roots and water

- Roots grow down each warm day, more slowly in compacted topsoil. Deep compaction limits how deep they get: `25 + (crop's maximum − 25) × (1 − 0.85 × deep compaction)` cm.
- **Need:** the day's evaporation × the crop's leaf cover.
- **Supply:** at most 7.5% a day of the water within reach, less with compacted topsoil. The subsoil counts by the share of it the roots reach.
- **Shortage splits in two on the day it happens.** What deeper roots would have got is booked to *blocked roots*. The rest is *too dry*, which is the weather's doing.

## 5. Nitrogen

- Each crop needs a rising amount as it grows: wheat up to 220 kg/ha, barley 140, beet 190 (both of the latter including leaves).
- **A ley** needs 24 kg for each tonne grown, plus up to 95 kg/ha for its roots.
- It takes up to 10% a day from the topsoil and 5% from the part of the subsoil it reaches. Dry or cold soil slows this.
- *Short of nitrogen* is the gap to 94% of the need.
- **Clover** makes its own: up to 2.6 kg/ha a day at 45% clover or more. This goes to the ley, not to the soil. The soil gets it when the ley is ploughed in.
- Harvest carries nitrogen away. Straw, tops and roots return theirs to the ground.

**Too much** already costs money and leaches in winter. Lodging and lower sugar content come later.

## 6. Weeds

Two groups, because each crop season favours one of them:

| | Autumn grasses (black-grass type) | Spring broadleaves |
|---|---|---|
| Emerge | Mostly mid-August to November, a few in spring | Late March to mid-June |
| Loss of wheat yield | 5% at 12 plants/m² | 5% at about 27 plants/m² |
| Hurt by | Spring crops, late drilling, ploughing, leys | Dense crops, hoeing, spraying |

- **Stored:** seeds in the top 5 cm, buried seeds, and plants, for each group.
- **Seeds die off.** Grass seeds: about 75% a year at any depth. Broadleaf seeds: about 45% near the surface and 35% when buried.
- Only surface seeds emerge, and more of them in open, moist ground.
- **Crops differ:** the same weeds cost beet 3.5 times as much as wheat, barley 0.8 times and a ley 0.25 times.
- Plants that survive until harvest **shed seed**: up to 600 per grass plant and 210 per broadleaf, less in a dense crop and when there are very many. Cutting a ley stops most of them.
- **A few seeds always blow in** from outside the field (suggested: 5 per m² a year). Otherwise a clean field stays clean for ever.

## 7. Grain

- **Grain moisture** is worked out, not stored. It falls after ripeness and rises again with rain and night dew. Most days have a dry window from late morning to evening.
- **Waiting** costs grain that falls out. **Hurrying** costs drying.
- **Straw** is chopped, or left in rows to bale. Chopped, it returns its nitrogen and organic matter. Baled, it is income, and the undersown crop gets light.

## 8. Undersowing (insådd)

A ley or catch crop is sown into the main crop, usually spring barley on the same day. It lives in the shade below, and takes over when the main crop is harvested.

**Needs a changed rule.** 02 says one crop per field. This spec needs *one main crop, plus at most one undersown crop* (06, question 10).

- **Sowing:** the undersown stand starts at the share that emerges, from the same seedbed as the main crop.
- **Under the main crop** each day:
  - it loses up to 0.85% when the shade is above 55%, by how deep the shade is. A thin or hungry main crop shades less
  - it loses 1.2% while the seedbed is very dry and the main crop is still open
  - it takes up to 7% of the main crop's growth
- **At harvest,** pixel by pixel, the undersown crop becomes the crop on top. When the last pixel is harvested, it becomes the field's main crop.
- **Under straw** it loses about 2% a day, so bale soon. Chopped straw costs about 14% at once.
- **If the main crop dies,** the undersown crop takes over there.

| The player wants | So they | And give up |
|---|---|---|
| A good ley | Cut the barley's seed rate by a third, feed it less, bale quickly | Some barley |
| Full barley | Drill and feed it as usual | A thinner ley, with a real risk of gaps |
| A first cut the same autumn | Mow in September | Some of next year's first cut |
| Nitrogen kept over winter | Undersow a grass catch crop, plough it in late | The chance to clean the field in autumn |

- **A catch crop** is the same thing with another ending: it is ploughed in before or after winter, and never cut.
- **Seed can also be spread into an existing ley** to fill gaps. It follows the same rules, with the ley as the shade.
- **Whole crop:** the main crop can be cut green in July as forage. The ley gets light earlier.

## 9. Leys

A ley is sown once and cut two to four times a year, for several years.

### 9.1 Between cuts

- After a cut, little leaf is left. Growth starts slowly and reaches full speed after about three warm weeks.
- **Feed value** falls as stems form: up to about half a unit of digestibility a day after heading (12, [B7], not checked at the source). More grass or better grass is the main choice of every cut.
- The Swedish Board of Agriculture's advice puts the first cut at about 250 degree days above 5 °C (12, [B5], not checked at the source).

### 9.2 Clover against nitrogen

- When nitrogen is short, clover gains ground. When the soil holds plenty, grass takes over.
- **Clover fades** by about a quarter each winter, more in wet soil or after a badly timed last cut.
- Fertiliser on a clover-rich ley is mostly wasted, and drives out the clover that replaces it.

### 9.3 Winter and the last cut

- The ley needs reserves for winter. A cut starts regrowth, which first uses them up and then refills them.
- What counts is the temperature sum between the last cut and the end of growth. Up to 20% of the plants are lost when it is about 50–230 degree days, and none when it is above 430.
- In practice, mid-August is safe and the damage grows through September. Cutting even later doesn't win it back.
- Growth left standing in autumn mostly dies back. It is booked under *harvest losses* with the reason *left for winter*.

### 9.4 When to plough it up

**No rule makes an old ley fail.** In a four-year Swedish trial, clover leys had lost about 14–20% of their first-year yield by the fourth year, fertilised grass about 18–22%, and unfertilised grass nothing (12, [S5]). The decision comes from several slow changes:

| For keeping it | For ploughing it up |
|---|---|
| No seed, no tillage, no year with less income | Clover is gone, so it needs bought nitrogen |
| Soil recovers from compaction, except under the wheels | Gaps from wheels, winters and late cuts |
| Grass weed seeds die off underneath | The next crop gets nitrogen and clean ground |
| | Topsoil pressed at every cut can only be loosened by tillage |

- **Gaps fill with wild grasses.** They yield, but their feed value is lower. So an old ley loses quality before it loses tonnes. This is inference and hasn't been tried in the prototype, where old leys decline too slowly to be worth ploughing up (06, question 4).
- Sown grass fills gaps slowly too, but slower than hard use makes them.
- **Ploughing it in** turns its roots and stubble into buried residue, with all the nitrogen in them. It feeds the next crop for a year or two. Late autumn ploughing risks losing it over winter.
- A ley also dries out the subsoil. Wheat drilled right after it starts with less water below.

## 10. Root crops

How they differ from cereals. The cells without a source in 12 are general knowledge or prototype assumptions:

| | Cereals | Sugar beet | Potatoes (later) |
|---|---|---|---|
| Seedbed | Forgiving | Fine and level, for small seeds | Deep and free of clods and stones, in ridges |
| Plants per m² | Hundreds, fill gaps by tillering | About 10, in wide rows | A few, in ridges |
| Full leaf cover | May to early June | Late June | Early summer |
| Weeds | One or two treatments | About three, or hoeing between the rows | Hoeing and ridging |
| Harvest date | Fixed by ripeness | The player's choice, September to November | After the tops are killed off |
| Harvest | On dry ground in August | Moves the soil, with the heaviest machines, on wet autumn ground | Moves the most soil. Tubers bruise |
| Leaves behind | Stubble and straw | Bare, loose ground and leafy tops rich in nitrogen | Bare, sieved ground |
| Water | Deep roots | Deep roots | Shallow roots, often irrigated |
| Years between | Can follow themselves, at a cost | Several | Even more |
| After harvest | Store dry | Loses sugar in the heap | Cool storage |

### 10.1 Sugar beet

- **Growing on** is the central choice. In the prototype on loam, beet gained about 5 t/ha in the second half of September, 3 t in the first half of October, 2 t in the second, and nothing in November.
- **Waiting costs** in wet ground: deep compaction, more loss and more soil on the beet. From about the end of October there is rarely time to drill winter wheat.
- **Lifting is a pass.** It loosens the top, moves the tilth towards raw soil, and carries the heaviest wheel loads of the year: the prototype uses 9 t per wheel for a loaded lifter and 5 t for trailers.
- **Losses at lifting:** 4%, rising to 9% on wet ground.
- **Soil on the beet** is deducted from the payment. It grows with clay and wetness.
- **Tops** stay on the field: about 4.5 t/ha, with the nitrogen that wasn't sold. They break down fast and leach unless something is growing.
- **Frost:** beet freezes at about −2 to −4 °C (12, [S4]). Soil and leaves protect it in the ground, so a light frost does no harm.
- **In the heap** it loses about 0.1% of its sugar a day in good conditions, more in the first week and when warm, bruised or dirty (12, [S4]).

## 11. Harvest and crop lying on the ground

- **Grain** is cut and threshed in one pass. Losses are about 3%, more when overripe or driven fast.
- **Grass and straw** lie on the ground before they are collected. Each pixel then holds an amount, its moisture and its feed value.
  - It dries with sun and wind and gets wet again from rain and dew. Raking speeds up drying.
  - Rain on cut grass costs dry matter and feed value, booked to *harvest losses*.
  - **Silage** needs about a day of drying, **hay** several dry days in a row. That makes hay a bet on the forecast.
  - What lies too long smothers the plants below (§8).
- **Forage is sold,** as there is no livestock. The price follows feed value and dryness.
- **Roots** are lifted straight into a tank or trailer.

## 12. Later crops

- **Oilseed rape:** drilled in August, so it clashes with the wheat harvest. Kills grass weeds with other sprays, and gives wheat a good start.
- **Beans:** need no nitrogen and leave some behind. Low and uncertain income.
- **Winter barley and rye:** ripe earlier, which spreads the harvest.
- **Potatoes:** need stone and clod separation, ridging, weekly blight sprays, tops killed before lifting, irrigation and cool storage. The model carries them, but the machines and storage are a large step.
- **Cover crops** sown after harvest: a crop without a harvest, with the same rules as a catch crop.

## 13. Data

```jsonc
{
  "id": "springBarley", "harvests": "grain",
  "idealDrilling": "04-05", "lateLossPerDay": 0.0045,
  "standTarget": 280, "gapFilling": 55, "bestEmergence": 0.85,
  "maxRootCm": 95, "rootCmPerDay": 1.25,
  "coverDegreeDays": [130, 560], "harvestedGrowthDegreeDays": [380, 1430], "ripeDegreeDays": 1620,
  "tonnesPerMegajoule": 0.0072, "nitrogenNeedKgPerHa": 140, "weedSensitivity": 0.8
}
```
