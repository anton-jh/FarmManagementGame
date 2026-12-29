# Crops

**Status: Considered (written 2026-12-29, for review),** except that yield has no ceiling (§2), which is decided. Overview in 04-farming-model.

The numbers are starting points for tuning (12). `clamp` and `ramp` are defined in 09. Leaf area is m² of leaf per m² of ground.

## 1. One model for every plant

Everything green on a pixel follows the same rules: the crop, weeds, undersown grass and clover. A plant is a set of numbers in a data file (§2.6).

Cereals, leys and root crops look very different, but they differ in only four ways:

| | Grain | Ley | Root |
|---|---|---|---|
| **What is harvested** | Seed, made in a limited period | Leaves and stems | Root or tuber |
| **When growth ends** | At ripeness | Never. It regrows after each cut | At harvest. It has no ripe stage |
| **What harvest leaves** | Nothing alive | The plants, which regrow | Loosened, bare soil and leafy tops |
| **What the harvest date decides** | Moisture and losses | Amount against feed value | Amount against soil damage and frost |

An undersown crop is a second crop on the same ground, waiting for the first one to go (§8).

### 1.1 Stored for each pixel

For each kind of plant that grows there. There are at most five: the main crop, grass, clover and the two weed groups (§6).

| Value | Unit | Notes |
|---|---|---|
| Plants | per m² | |
| Leaf area | m²/m² | |
| Green mass | t/ha dry | Leaves and stems |
| Reserves | t/ha dry | Sugar saved for later. Not for weeds |
| Nitrogen in the plant | kg/ha | |
| Root depth | cm | |
| Grain or root | t/ha dry | Main crop only |
| Room for grain | t/ha dry | Cereals only. Set before flowering |

Once for each pixel:

| Value | Notes |
|---|---|
| Days waterlogged | Fades when it dries |
| Leaf disease | Share of the leaves, 0–1. Wheat only for now |
| Days of spray protection left | |
| Fallen | Share of the crop lying down, 0–1 |
| Season record | Days with each cause that held growth back (§2.4) |

What the crop *is* belongs to the field. How it is doing belongs to the pixel.

## 2. Growth

**Decided (2026-12-29): there is no perfect yield.** The harvest is what the plants managed to build. The rules hold no ideal date and no loss percentages. Weeds and undersown crops cost yield only because they take light, water and nitrogen.

### 2.1 Light

```
caught = 1 − exp(−0.55 × all leaf area on the pixel)
```

- The plants share it by **leaf area × height.** Height follows the growth stage, so a tall crop shades what grows below.
- A crop that has fallen over catches up to 45% less.

### 2.2 The scarcest thing sets the pace

```
growth = sunlight × share caught × efficiency × ramp(temperature) × the lowest of water, nitrogen and air
```

- **Water:** what the roots get, divided by what the leaves need (§4.2).
- **Nitrogen:** 0.25 with none in the plant, rising to 1 when it has what it needs (§5).
- **Air:** 1 for the first 6 days of standing water, then falling to 0.25 after 40 days. It matters less in cold soil.

### 2.3 What growth is spent on

In this order:

1. **Leaves,** as fast as warmth allows, while the plant is in its leafy stage. One plant only gets so big, so a thin stand never closes completely.
2. **Grain or root.** Cereals make room for grain in the last 330 degree days before flowering, by how well they grow then. After flowering they fill that room from growth and reserves. Beet sends more and more to the root.
3. **Reserves and stems.**

Leaves die from age, shade, drought, hunger, disease and frost. Shade starts to kill them above a leaf area of 5.

**Good things have a price.** A big leaf area catches more light, but it drinks the subsoil dry earlier, keeps disease going, and goes down in heavy rain.

### 2.4 The season record

Each day, each pixel notes what held the main crop back most:

| Cause | When |
|---|---|
| Cold | Temperature gives less than about a third of full growth |
| Too dry | Water is scarcest, and there is none within the soil the roots could reach |
| Too dry, with water below the roots | Water is scarcest, but the subsoil still holds some |
| Short of nitrogen | Nitrogen is scarcest |
| Waterlogged | Air is scarcest |
| Nothing | None of them takes more than about 7% |

- It also notes how much of the light weeds and undersown plants caught.
- Events go in the field diary: frost kill, a disease outbreak, a crop falling over.
- This feeds the season's story (11, §4). It is a record only, and nothing in the simulation reads it.

### 2.5 Dying back

- **A plant that gains less than it needs to live** uses its reserves first. Then its plants die off. This is how deep shade kills an undersown ley.
- **Dead leaves** fall as residue, with their nitrogen.

### 2.6 Plant data

| | Wheat | Barley | Beet | Grass | Clover | Grass weeds | Broadleaves |
|---|---|---|---|---|---|---|---|
| Growth, kg/ha per MJ/m² caught | 13.8 | 13.0 | 16.5 | 12.5 | 11.5 | 13.0 | 12.5 |
| Grows from / fully at, °C | 1 / 13 | 1 / 13 | 3 / 14 | 3 / 13 | 5 / 16 | 1 / 13 | 3 / 14 |
| Leaf growth per warm day, at most | 11% | 17% | 19% | 15% | 14% | 12% | 20% |
| Height, relative | 0.85 | 0.75 | 0.5 | 0.6 | 0.45 | 1.05 | 0.95 |
| Deepest roots, cm | 120 | 95 | 120 | 100 | 100 | 80 | 70 |
| Roots per warm day, cm | 1.0 | 1.3 | 1.2 | 0.45 | 0.55 | 0.7 | 0.9 |
| Harm from acid soil (§4.2) | 0.38 | 0.62 | 0.75 | 0.25 | 0.70 | 0.10 | 0.10 |

## 3. Growth stage

Worked out, never stored: the sum of daily temperatures since the start day, read from the farm's table (08, §3).

| Crop | Counted from | Key points, in degree days above 0 °C |
|---|---|---|
| Winter wheat | 1 March after drilling. A warm autumn puts it a little ahead | Stems from 230, flowers at 930, ripe at 1,820 |
| Spring barley | Drilling | Stems from 400, flowers at 850, ripe at 1,620 |
| Sugar beet | Drilling | The root swells from about 350, and takes most of the growth from about 1,300 |

- **Leys** have no stage in the growth rules. Feed value needs one (§9.1).
- **Weeds** follow the calendar. They grow tall from late March to early June, and shed their seed in early August.

## 4. Stand, roots and water

### 4.1 Stand

```
plants per m² = seeds × best emergence × tilth × moisture × residue
tilth    = 1 − 1.7 × (distance from 0.6, beyond 0.1)
moisture = 0.45 + 0.55 × clamp(seedbed wetness / 0.45)
residue  = up to −12%
```

- A thin stand starts with less leaf, so it catches less light and leaves more to the weeds. Cereals make up for much of it. Beet in wide rows makes up for less.
- **Before winter** a well-grown crop is more at risk: hard frost without snow thins plants with a leaf area above 1.6.
- **Standing water** for more than about 20 days kills young plants, by about 1% a day.

### 4.2 Roots and water

- **Roots grow** down each warm day. Compacted topsoil slows them by up to 70%, and standing water by 60%.
- **Deep compaction limits how deep they get:** `25 + (deepest − 25) × (1 − 0.95 × clamp((deep compaction − 0.12) / 0.75))` cm. A little does no harm.
- **Need:** the day's evaporation × the light share the plant catches.
- **Supply:** at most 7.5% a day of the water within reach. Compacted topsoil lowers it by up to 62%. In the subsoil, only water above the root tips counts.
- **Acid soil** makes roots take up less water and nitrogen: `1 − harm × clamp((6.3 − pH) / 1.2)`. Above pH 7.1 every plant loses up to 12%.

## 5. Nitrogen

- **Need** rises with the size of the plant, but more slowly than its mass:

```
need, kg/ha = 10 × a × mass^(1 − b)      with at least 1.2 t/ha in the falling part
```

| | Wheat | Barley | Beet | Grass | Clover | Weeds |
|---|---|---|---|---|---|---|
| a | 5.3 | 4.8 | 4.5 | 4.2 | 4.8 | 5.0 |
| b | 0.44 | 0.44 | 0.40 | 0.33 | 0.33 | 0.44 |

- **Uptake:** up to 10% a day from the topsoil and 5% from the part of the subsoil the roots reach. Dry or cold soil slows it. Plants take up to 25% more than they need if they can.
- **Clover makes its own:** up to 2.8 kg/ha a day, and it covers most of its need that way. This stays in the clover. The soil gets it when leaves fall and when the ley is ploughed in.
- **Fields differ** in how much the soil releases by itself (09, §2.3). So the same rate is too much on one field and too little on the next. The player learns it from a soil test, the crop's colour or an unfertilised square.
- Harvest carries nitrogen away. Straw, tops and roots return theirs to the ground.
- **Too much** costs money, leaches in winter, makes cereals fall over (§7.2) and slowly turns the soil acid (09, §2.4). Lower sugar content comes later.

## 6. Weeds

Two groups, because each crop season favours one of them:

| | Autumn grasses (black-grass type) | Spring broadleaves |
|---|---|---|
| Emerge | Mid-August to October, a few in spring | Late March to mid-June |
| Hurt by | Spring crops, late drilling, ploughing, leys | Dense crops, hoeing, spraying |

- **Stored:** seeds in the top 5 cm and buried seeds, for each group. The plants are stored like any other plant (§1.1).
- **They have no loss percentage.** They grow by §2 and take what they take. A few in a dense crop hardly matter. The same number in a thin crop or in beet costs much more.
- **Seeds die off.** Grass seeds: about 75% a year at any depth. Broadleaf seeds: about 45% near the surface and 35% when buried.
- **Emergence:** up to 0.62% of the grass seeds near the surface a day, in open, moist, warm ground. It fades from late September to 10% in November, and is 5% in spring. Broadleaves: up to 0.45% a day. About half of what emerges survives.
- **Seed shed** in early August follows the size of the plants, so weeds that were shaded or sprayed leave little.
- **A few seeds always blow in** from outside the field (suggested: 5 grass seeds and 8 broadleaf seeds per m² a year). Otherwise a clean field stays clean for ever.
- **Ploughing** buries nearly all surface seeds, and brings up about a quarter of the buried ones.
- **Spraying** kills about 95% of small weeds, and under half of big ones. So a late spray is a poor one.
- **They must be seen in time.** Unsprayed and unploughed, grass weeds should grow about 2–4 times in a year. When they grew 15 times, the first visible plants already meant a lost field (12, §4).

## 7. Cereals

### 7.1 Leaf disease

Wheat only for now. It is what makes one spring different from the next.

- It starts from a trace at drilling. A mild, wet autumn and winter build it up, most in early-drilled, leafy crops.
- **In spring,** rain above 1 mm splashes it upwards. It spreads by up to 60% a day in warm, heavy rain and a dense crop, and hardly at all when dry.
- **It kills leaves** by up to 13% a day, slowly at first: twice the disease does four times the harm.
- **Fungicide** removes 40% of it, and slows it by 85% for 25 days. In a dry spring it is wasted.
- **The sign** is spots on the leaves, together with rain in the forecast.

### 7.2 Falling over

- From just before flowering, more than 8 mm of rain in a day can lay the crop flat.
- The risk grows with the crop's weight, how dense it stands and how much nitrogen it holds.
- A fallen crop catches less light, and up to a quarter of the grain is lost at harvest.

### 7.3 Ripeness and straw

- **Grain moisture** is worked out, not stored. It falls after ripeness and rises again with rain and night dew. Most days have a dry window from late morning to evening.
- **Waiting** costs grain that falls out. **Hurrying** costs drying.
- **Straw** is chopped, or left in rows to bale. Chopped, it returns its nitrogen and organic matter. Baled, it is income, and the undersown crop gets light.

## 8. Undersowing

A ley or catch crop is sown into the main crop, usually spring barley on the same day. It lives in the shade below, and takes over when the main crop is harvested. **It has no rules of its own.** What happens follows from §2:

- **Sowing:** it emerges from the same seedbed as the main crop.
- **Under the main crop** it gets the light that is left, and shares water and nitrogen. In deep shade it gains less than it needs to live, and gets thinner. It costs the main crop what it takes.
- **At harvest,** pixel by pixel, the undersown crop becomes the crop on top. When the last pixel is harvested, it becomes the field's main crop.
- **Straw lying on it** takes its light, like any other shade. So bale soon. This hasn't been tried in the current prototype.
- **If the main crop dies,** the undersown crop takes over there.

| The player wants | So they | And give up |
|---|---|---|
| A good ley | Cut the barley's seed rate by a third, bale quickly | Some barley |
| Full barley | Drill and feed it as usual | A thinner ley, with a real risk of gaps |
| A first cut the same autumn | Mow in September | Some of next year's first cut |
| Nitrogen kept over winter | Undersow a grass catch crop, plough it in late | The chance to clean the field in autumn |

- **A catch crop** is the same thing with another ending: it is ploughed in before or after winter, and never cut.
- **Seed can also be spread into an existing ley** to fill gaps. It follows the same rules, with the ley as the shade.
- **Whole crop:** the main crop can be cut green in July as forage. The ley gets light earlier.

## 9. Leys

A ley is sown once and cut two to four times a year, for several years. Grass and clover are two plants on the same ground.

### 9.1 Between cuts

- A cut takes everything above about 0.55 t/ha of stubble for each plant, with nearly all the leaves.
- **Regrowth starts from reserves,** about 6% of them a day, until the leaves carry themselves.
- **Reserves** get about 16% of the spare growth in summer, and half of it from August.
- **Feed value** falls as stems form: up to about half a unit of digestibility a day after heading (12, [B7], not checked at the source). More grass or better grass is the main choice of every cut.
- The Swedish Board of Agriculture's advice puts the first cut at about 250 degree days above 5 °C (12, [B5], not checked at the source).

### 9.2 Clover against nitrogen

- There is no rule for the clover share. Clover makes its own nitrogen but grows more slowly and stays lower. When nitrogen is short, it wins. When there is plenty, the grass shades it out.
- Fertiliser on a clover-rich ley is mostly wasted, and drives out the clover that replaces it.

### 9.3 Winter and the last cut

- **Every winter** takes about 5% of the grass plants and 20% of the clover plants.
- **Low reserves** cost up to 30% more of the grass and 12% more of the clover, and next spring starts with fewer leaves.
- A cut starts regrowth, which first uses reserves up and then refills them. So the time between the last cut and the end of growth decides. Mid-August is safe, and September is not.
- Growth left standing in autumn mostly dies back and becomes residue.

### 9.4 When to plough it up

**No rule makes an old ley fail.** In a four-year Swedish trial, clover leys had lost about 14–20% of their first-year yield by the fourth year, fertilised grass about 18–22%, and unfertilised grass nothing (12, [S5]). The decision comes from several slow changes:

| For keeping it | For ploughing it up |
|---|---|
| No seed, no tillage, no year with less income | Clover is gone, so it needs bought nitrogen |
| Soil recovers from compaction, except under the wheels | Gaps from wheels, winters and late cuts |
| Grass weed seeds die off underneath | The next crop gets nitrogen and clean ground |
| | Topsoil pressed at every cut can only be loosened by tillage |

- **Weeds move into the gaps** by the rules in §6 and lower the yield. Sown grass fills gaps too, but slower than hard use makes them.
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

- **Growing on** is the central choice. In the prototype on loam, beet gained about 4 t/ha in the second half of September, 2 t in the first half of October, 2 t in the second, and nothing in November.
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
  - Rain on cut grass costs dry matter and feed value.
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
  "bestEmergence": 0.85,
  "growthKgPerHaPerMegajoule": 13.0, "growsFromCelsius": 1, "growsFullyAtCelsius": 13,
  "leafGrowthPerDay": 0.165, "leafAreaPerPlantMax": 0.032, "relativeHeight": 0.75,
  "maxRootCm": 95, "rootCmPerWarmDay": 1.3,
  "stemsAtDegreeDays": 400, "flowersAtDegreeDays": 850, "ripeAtDegreeDays": 1620,
  "nitrogenNeed": { "a": 4.8, "b": 0.44 }, "harmFromAcidSoil": 0.62
}
```
