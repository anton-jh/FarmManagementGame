# Which Farming Variables Belong in the Game

> **Archived 2026-12-29.** Replaced by 04 and 08–12. References to other docs are as they were then.

**Status: Considered (2026-12-29),** except for the points under Decided. A new soil and crop spec will be based on this and replace 04a. Until then, 04 and 04a are unchanged.

How to read the claims:

- A number in brackets, like [3], means the claim comes from a source listed at the end.
- Other agronomic statements are general knowledge and unverified. They need checking before they become numbers in the model.
- Prototype results come from a throwaway test with made-up prices. They test the design, not the agronomy.

## Decided (2026-12-29)

- **Region:** north-west Europe.
- **Rules are mostly visible to the player,** at least indirectly. The player must not be able to calculate the best strategy from them.
- **Yield breakdown:** field totals are always shown. Maps for each cause need yield mapping on the combine.
- **Measuring tools,** such as yield mapping and soil analysis, can be gated behind progression, once the game has it.
- **Length:** a typical game lasts 10–20 farm years, but the model must also hold up in much longer ones.
- **Livestock** is out of scope for now. Manure is something to buy.
- **A new soil and crop spec replaces 04a,** based on this proposal.

## Conclusion

- **The worry is justified, but the cause isn't the computing cost.** The soil spec (04a) has too many hidden values for a player to tell apart, has no crop model to turn soil into yield, and leaves explaining things to its last phase.
- **The core idea of 04a is right:** state that changes continuously, tools whose effect depends on soil moisture, and mistakes that show up months later. Keep that.
- **Build the crop model so that it explains itself.** Each day, named *brakes* slow the crop, and every kilogram lost is booked to the brake that took it. The sum is always exact, so the harvest report needs no guesswork.
- **Show the rules, but don't hand over the answer.** The player can look up what wheat needs, in words and rough ranges. What they have to find out is what is in the field, and what the weather will do.
- **Track fewer, bigger things:** 15 variables in the core, about 17 later, and a list of things to leave out on purpose.
- **Three changes to 04a matter most:** merge clod size, fines and cementation into one *tilth* value; keep structure only where it drives a decision instead of in all four layers; and replace the per-species weed arrays with two weed groups.

## Explaining yield

### Three ways to work out yield

| Approach | Good | Bad |
|---|---|---|
| **Sum of bonuses**, as in Farming Simulator (fertiliser, lime, ploughing, rolling and so on each add a percentage [1]) | Easy to explain | A checklist. Every step is always right, so there is nothing to decide |
| **Full crop simulator** (leaves, roots, organs) | Realistic interactions | Nobody can say why the yield was 7.2 t/ha, not even the developer |
| **Brakes** (recommended) | Explains itself, and causes still interact | Less detailed than a research model |

### How brakes work

1. Every day, work out what a perfect crop would have grown with that day's sunshine and warmth.
2. Apply each brake in a fixed order. Each one takes a share of what is left.
3. Add what each brake took to that pixel's account for that brake.
4. Water, waterlogging and nitrogen limit the same growth, so only the worst of the three counts on a given day.

The brakes: late start, thin stand, too dry, blocked roots, waterlogged, short of nitrogen, weeds, leaf disease, root disease, lodged (crop fallen over), poor base fertility, and harvest losses.

What this gives:

- **Possible yield minus the booked losses is exactly the actual yield,** for every pixel. A field's report is the sum of its pixels.
- **Lost and still at risk are separate.** What a brake has already taken is gone. What it will take by harvest can still be saved by releasing it: kill the weeds, add nitrogen. That tells the player whether acting now is worth it.
- **"Not my fault" is separate from "my fault".** Drought splits in two on the day it happens. If the water was there but the roots couldn't reach it, the loss is booked to *blocked roots*. If the soil was simply dry, it is booked to *too dry*.
- **Causes chain.** Each brake also stores its main reason, such as "cloddy seedbed", with a link to the pass that caused it.

Example of a harvest report, with values from the prototype:

| | t/ha |
|---|---|
| Possible this season | 13.9 |
| Thin stand | −4.3 |
| Drilled late | −1.8 |
| Short of nitrogen | −0.7 |
| Root disease | −0.6 |
| Leaf disease | −0.4 |
| Waterlogged | −0.3 |
| Weeds | −0.1 |
| Harvest losses | −0.1 |
| **Harvested** | **5.6** |

Clicking *Thin stand* would open its map and its reason, for example: "Cloddy seedbed. Cultivated 28 September while the soil was plastic."

### What the player knows, and when

**Before deciding**

- **Looking at the ground.** The free, always available source. Wet soil is dark, clods are visible, hungry crops are pale, and wheel tracks show.
- **Spade test.** Click a spot to see the soil at three depths in words: dry, crumbly, plastic, waterlogged; loose, firm, compacted. Farmers have a real version of this [2].
- **Job preview.** Before confirming a pass, show the expected before and after for the ground it covers, and the share that is too wet. It uses the same rules as the simulation, run on a copy. It describes the soil after the pass and never predicts yield or profit, so it can't be used to search for the best plan.
- **Expected yield.** A range for every growing crop, with its brakes and what is still at risk. The width of the range comes from the weather still to come. It counts only the work done so far, not planned jobs, for the same reason as the preview.
- **Forecast.** Good for a few days, vague after that. It includes a line for *when will this field be fit to work*.
- **Crop handbook.** What each crop needs, in words and rough ranges, not formulas. Always open.

**After harvest**

- **Yield breakdown** as above, per field, with a map for each cause.
- **Field diary.** Every pass, with the soil and weather at the time.
- **Money map.** Each pass books its cost to the ground it covered, so margin per hectare can be mapped like yield.
- **Comparisons** with last year, another field, or two areas the player marks.
- **Test strips.** Leave a strip untreated and compare it. Real farmers do this, and single trials can detect differences of about 0.2 t/ha [3]. The per-pixel world gives us this almost for free.
- **"What if" replay.** Rerun the season on a sample of pixels with one thing changed: a different drilling date, no fungicide. This works because the simulation is deterministic and pixels don't affect each other. At the speed measured below, 1,000 pixels for a whole season would take about 20 ms. It could be the game's signature feature.

**What is left for paid tools.** The breakdown says what went wrong, after harvest. Tools say where and how bad it is now, while something can still be done:

- soil test: nitrogen, pH, phosphorus and potassium, with a date and a margin of error
- satellite greenness map
- penetrometer survey
- yield mapping on the combine. Without it, there is only a field average from the weighbridge

### Why the best strategy can't be calculated

Open rules are safe as long as the answer depends on things the player can't know or can't do all at once:

- **Weather to come.** The forecast fades after a few days, and seasons differ in character.
- **The field itself.** Fields have traits that show only through measuring and experience, and measurements have a margin of error.
- **Competition for time.** Every field wants the same dry days. The best plan for one field is rarely the best for the farm.
- **Years that affect each other.** What pays this year can cost later, as with compaction and weeds.
- **Prices** that move after the decision.

Two tools could undo this, so they are limited:

- **The job preview** shows the soil, not the yield.
- **The "what if" replay** works only after harvest, on weather that won't come back.

This can be tested automatically: no fixed plan may come close to a plan that reacts to the weather, and the best fixed plan must differ between fields. The prototype doesn't pass yet. On heavy soil the best fixed drilling plan fell well short of choosing with hindsight, but on light soil it came within 3%, and it was the same plan on both.

### Long games

- Slow values must settle at a level that depends on how the land is farmed. They must not climb or fall for ever.
- Yield maps for every year would grow without limit. Keep maps for recent years and field totals for older ones.

## Tests a variable must pass

1. **Lever:** the player can change it, or change plans because of it.
2. **Visible:** they can see or measure it before the decision it affects.
3. **Traceable:** it reaches yield, quality, cost or time in one or two steps.
4. **Its own decision:** no other variable already asks the same question.
5. **Trade-off:** the best choice changes with the field or the year.
6. **Varies:** it differs enough between places or years to be worth checking.
7. **Right speed:** it moves within the years a player will actually play.
8. **Affordable:** a few bytes per pixel, and no pixel depends on its neighbours.

Test 5 can be automated. Run two choices over a few hundred simulated years. If one wins nearly always, it isn't a decision yet.

## Must be in

**1. Soil type.** Fixed: share of clay and sand, and how much water the ground holds.

- *Lever:* none. It is the map.
- *Seen:* from the start, by name: heavy clay, loam, silt, light sand.
- *Why:* it gives two fields different right answers. Without it, one recipe works everywhere.

**2. Soil water, at three depths.** Seedbed, topsoil, subsoil.

- *Lever:* waiting, order of fields, shallow cultivation, residue, drains.
- *Seen:* ground colour, puddles, spade test.
- *Why:* it connects the weather to every other decision. Soil is easiest to break down when it is crumbly, and working or driving on plastic soil damages it [4]. Three depths, because layers can differ a lot in moisture [4]: a field can look fit on top and be plastic underneath.

**3. Tilth.** One value for the seedbed, from clods through crumbs to dust.

- *Lever:* every cultivation tool, how wet the soil is, frost.
- *Seen:* directly on the ground.
- *Why:* it is the visible result of cultivation, with a best point in the middle. Overworking is a mistake too: AHDB warns against both cloddy and overworked seedbeds [5].

**4. Compaction, at two depths.** Topsoil, and below ploughing depth.

- *Lever:* axle load, tyres, staying off wet ground, ploughing (topsoil only), subsoiling in dry soil, deep-rooted crops.
- *Seen:* wheel tracks, standing water, spade test, stunted patches.
- *Why:* it makes harvest logistics matter for next year's crop. In a review of 51 studies, traffic cost 6–34% of yield [6]. Two depths, because the fixes differ and so does the time scale. One very heavy pass left subsoil compaction that lasted at least nine years [7].

**5. Surface residue.** Straw and stubble on top.

- *Lever:* bale or chop, plough or not, type of drill.
- *Seen:* directly.
- *Why:* it pulls both ways. It protects the soil and keeps it moist, but slows drying and shelters slugs. It is what separates ploughing from reduced tillage.

**6. Available nitrogen, at two depths.**

- *Lever:* rate, timing, splitting the dose, previous crop, cover crops.
- *Seen:* crop colour, soil test, greenness map.
- *Why:* the biggest input decision of the year, with diminishing returns and a real penalty for too much (lodging, leaching). The best rate varied by almost 80 kg/ha within one field [8]. Two depths, because rain washes it down, out of reach of shallow roots.

**7. Weeds, in two groups.** Autumn grass weeds (black-grass type) and spring broadleaved weeds. Each has seeds near the surface, buried seeds, and growing plants.

- *Lever:* ploughing, waiting for a flush and killing it, drilling later, spring crops, seed rate, herbicide, mechanical weeding.
- *Seen:* growing weeds directly, buried seeds only from last year's weed map.
- *Why:* the best multi-year story in arable farming, and the levers are well measured. For black-grass, ploughing controls 69% on average, drilling 3–4 weeks later 31%, and a spring crop 88% [9]. Seeds die off by about 75% a year, and only seeds in the top 5 cm emerge [9]. Twelve plants per m² cost about 5% of the yield [9]. Two groups, because with only one, a later or spring crop would always be right.

**8. Plant stand.** Living plants per m².

- *Lever:* seed rate, depth, date, seedbed, rolling, slug control.
- *Seen:* by counting, or by looking at the field.
- *Why:* everything done before drilling ends up in this one number, so it is the season's first report card. Typical establishment is 90% on sand and 65% on loam and clay, and it falls to about 50% by mid-November [5]. Wheat makes up for thin stands well [5], so moderate mistakes are forgiven.

**9. Growth stage.** Worked out from the drilling date and the temperature since then, not stored.

- *Lever:* drilling date, variety.
- *Seen:* directly.
- *Why:* it sets every spring deadline.

**10. Root depth.**

- *Lever:* compaction, drainage, drilling date, crop choice.
- *Seen:* spade test.
- *Why:* it makes soil care pay. By AHDB's benchmarks, 14 cm of extra rooting reaches about 20 mm more water, which supports about 1 t/ha more crop growth [5].

**11. Growth so far, and the yield breakdown.**

- *Lever:* everything.
- *Seen:* always.
- *Why:* it is the explanation. See above.

**12. Ripeness and grain moisture.**

- *Lever:* when to cut, which field first, combine capacity, dryer.
- *Seen:* crop colour, hand sample.
- *Why:* the best time pressure in the year. Cut now and pay for drying, or wait and risk rain. Grain falls from 45% to 20% moisture in about two weeks, and rain wets it again [5].

**13. Weather and forecast.** Temperature, rain, sunshine, wind.

- *Lever:* none. The player plans around it.
- *Why:* it is the opponent. It needs seasons with character (a wet autumn, a dry May), because day-to-day noise averages out.

**14. Workable time.** Hours when a field can take the work. Derived from soil water, wind and grain moisture.

- *Lever:* machine size, order of fields, drains, number of passes.
- *Seen:* in the forecast and the timeline.
- *Why:* this is the resource the player really manages. It ties the soil to the vehicles and jobs that already exist.

**15. Cost, booked to the ground.** Fuel, seed, fertiliser, spray and machine hours per pass.

- *Why:* the highest yield is often not the best result. Without cost there is no reason to skip a pass.

## Should be in, after the core works

| Variable | Lever | Seen by | Why, and what to watch |
|---|---|---|---|
| **Variety traits:** yield, disease resistance, straw strength, earliness, grain class | Choice at drilling | Catalogue | Cheap to add, as it is only data. Every strength must cost something, or one variety always wins |
| **Leaf disease,** one per crop | Variety, drilling date, fungicide timing | Spots on leaves, scouting | Severe septoria can halve wheat yield. The mid-season spray matters most, and later drilling lowers the pressure [10]. It must differ a lot between years, or spraying is routine |
| **Root disease from rotation** (take-all type), per crop family | Crop order, later drilling | Field history, so always predictable | The reason to rotate. Second wheats often yield 10–15% less [11]. Simple rule: rises with a host crop, falls without one |
| **Lodging** | Seed rate, nitrogen, variety, growth regulator, spring rolling | Flattened crop | The penalty for pushing too hard. Losses can reach 75% around ear emergence [12]. It is also very visible |
| **Grain quality:** protein and rain damage | Late nitrogen, variety, prompt harvest | Sample at sale | Gives a second goal besides tonnes. 40–80 kg/ha of extra nitrogen adds up to 1% protein (sources disagree on how much is needed) [13] |
| **Surface crust** | Avoid dusty seedbeds, ribbed roller, break it up | Directly | The punishment for overworking. It matters only between drilling and emergence |
| **Slugs** | Fine, firm seedbed, rolling, less trash, pellets | Traps, holes in leaves | Not stored: derived from tilth, residue and wetness. Fine, firm seedbeds protect the seed [14] |
| **Frost kill** | Crop, variety, drilling date and depth | Directly | An event that thins the stand. No new state |
| **Harvest loss** | Combine speed, not waiting too long | Grain on the ground, volunteers | A simple speed-against-loss choice. Lost seed grows next year |
| **Buried fresh residue and manure** | Straw choice, manure, timing | Field diary | It ties up nitrogen first and releases it later. Explain it plainly, or it feels like a bug |
| **Drainage** | Pipe drains, mole drains | Wet patches | The long-term fix for wet land. Winter waterlogging cut wheat yield by 21–24% in one experiment [15] |
| **Soil life,** one slow value for structure, organic matter and worms | Less tillage, residue, manure, leys | Spade test, worm count | The long-term reward. See *Slow variables* |
| **pH** | Lime | Soil test | Rare, simple and spatial, so good for a first variable-rate job. It changes slowly, so few decisions |
| **Phosphorus and potassium,** as one reserve | Fertiliser, manure, leaving straw | Soil test | A reserve that crops draw down. Very low levels cost about 0.75 t/ha (P) and 1.3 t/ha (K) of wheat [16]. Split it only if a crop needs that |
| **Herbicide resistance** | Mixing methods instead of only spraying | Weeds that survive, lab test | Stops "just spray" from being the answer. Widespread in reality [9] |
| **Cover crops** | Choice after harvest | Directly | A crop without a harvest, so nearly free once the crop model exists |
| **Spray and spreading conditions** | Wait for calm, dry weather | Forecast | No state. Rain or wind lowers the effect of that pass |

**Slow variables.** At the highest speed a year takes about six minutes, so a career may well be 10–20 farm years. Total organic matter takes decades to change, even under grass leys [17], so a realistic version would look like it does nothing. Track the part that reacts within a few years instead, such as soil structure and worms. Worms increase measurably 4–6 years after ploughing stops, and more after ten [18].

## Could be in, later or never

| Variable | For | Against |
|---|---|---|
| **Creeping perennials** (couch, thistle) | Gives discs a downside and ploughing a unique job | A third weed group to learn |
| **Irrigation** | Direct lever on drought | Needs pumps, water rights and pipes to be interesting |
| **Insects** (aphid virus, flea beetle) | Real reasons for or against early drilling | Another hidden risk with a spray as the answer |
| **Erosion** | Slopes would matter, and gullies look dramatic | Lasting damage builds up too slowly to notice |
| **Tyre pressure** | Cheap compared with new machines | Mostly an upgrade bought once |
| **Variable-rate application** | Makes measuring pay | Needs the measuring tools first |
| **Working speed** | Quality against time, every day | Needs speed effects for every implement |
| **Livestock and grazing** | Manure, leys, straw sales | Almost a second game |
| **Nutrient runoff score** | Gives restraint a reward | Works only with rules or subsidies behind it |
| **Hail** | Drama | No lever except insurance |

## Should not be in

| Variable | Why not |
|---|---|
| **Cementation** (04a) | A hidden memory of old mistakes. "The harrow doesn't work and I can't see why" is the exact problem to avoid. Large clods that are hard to break when dry give the same story, visibly |
| **Fines fraction** (04a) | The dusty end of tilth |
| **Structural fragility** (04a) | Freshly loosened soil can already compact more easily, because it is loose |
| **Clod size, moisture and organic matter in all four layers** (04a) | Nobody decides anything about clod size at 50 cm |
| **Surface roughness, ridge direction** (04a) | Useful for drawing. No decision depends on them |
| **Nitrate and ammonium separately** (04a) | One lever, one symptom. Let the fertiliser product decide how much is lost when spread |
| **Weed seeds and roots per species and layer** (04a) | The largest memory cost in the spec, for differences the player can't act on |
| **Soil temperature per pixel** | Derive it from the weather, with a correction for wetness and residue |
| **Sulphur, magnesium, trace elements** | Same answer as nitrogen: buy a product. No new decision |
| **CO₂** | Its variation doesn't matter within a region or season [5] |
| **Humidity as something to manage** | No lever. Use it inside drying and disease |
| **Fungi, bacteria, enzymes** | Invisible, no lever. *Soil life* stands for them |
| **Water flowing between pixels** | It ties every pixel to its neighbours, which is slow, hard to run in parallel, and stops "what if" replays. A fixed wetness map from the heights gives wet hollows without it |
| **Salinity** | Only relevant in dry, irrigated regions |
| **Individual leaves, tillers, ears** | The brakes cover their effect. Good for drawing only |
| **Row spacing** | Fixed by the drill |
| **Combine sieve and fan settings** | Busywork. Speed against loss covers it |
| **Wear of each part** | A running cost per hectare says the same |
| **Birds, deer, rabbits** | Random loss without a real answer |
| **Pollinators and helpful insects** | No clear feedback to the player |
| **Seed saving and breeding** | A different game |

## What the player can do

Every variable above is moved by something in this list.

| Action | Helps | Costs or risks |
|---|---|---|
| **Plough** | Buries weed seeds and residue, clears topsoil compaction | Slow and expensive. Brings up old weed seeds, harms soil life |
| **Subsoiler** | Breaks deep compaction, in dry soil only | Wasted without a pan or in wet soil |
| **Deep cultivator** | Loosens without turning the soil over | Leaves weed seeds near the surface |
| **Shallow cultivator** | Starts a weed flush, keeps moisture below | Another pass, a later drilling date |
| **Power harrow** | Makes a seedbed from almost anything | Slow. Dust, then crust after rain |
| **Roller** | Seed contact, moisture, fewer slugs | Crust or compaction if wet |
| **Direct drilling** | Fast and cheap, protects soil life | Weeds build up, needs good structure |
| **Mechanical weeding** | Weeds without chemicals or resistance | Works only on small weeds in dry weather |
| **Spraying** | Quick, reliable | Money, weather window, resistance |

**Using the weather**

- Wait for the soil to dry, or accept damage and be on time.
- Leave clay rough in autumn and let frost break the clods.
- Drill just before rain in a dry autumn, but not a dusty seedbed.
- Kill a flush of weeds before drilling, if the autumn is long enough.
- Spread nitrogen before light rain, not before a downpour.
- Subsoil in a dry late summer, or not at all.
- Cut damp grain ahead of a wet week.

**Planning and buying**

- Order of crops, and which field goes first.
- Variety, seed rate, drilling date.
- Half-full trailers, or keeping trailers on the headland.
- Splitting a field where the soil changes. This is already decided in 02.
- Drains, wider tyres, a dryer, a second combine, yield mapping.
- Selling straw, or returning it.

## A year as decisions

| When | Decision | Looks at | The trade-off |
|---|---|---|---|
| Late summer | Subsoil here? | Spade test, soil water | Dry window against a busy harvest |
| Late summer | Straw: sell or chop? | Price, soil test | Cash now against soil and potassium |
| Early autumn | Plough or not? | Last year's weed map, tilth, residue | Weeds against cost and soil life |
| Autumn | Drill now or wait? | Soil water, forecast, weeds | Yield and dry soil now, against fewer weeds later |
| Autumn | Seed rate? | Seedbed, date | Thin stand against lodging |
| Winter | Repair or resow? | Plant count | Cost against a stand that may recover |
| Early spring | First nitrogen? | Crop colour, soil test, forecast | Hungry crop against leaching and wheel tracks |
| Late spring | Spray for disease? | Leaves, rain so far, variety | Sure cost against likely loss |
| Early summer | Extra nitrogen for quality? | Expected yield, contract | Premium against cost and lodging |
| Harvest | Cut now or wait? | Grain moisture, forecast | Drying cost against rain damage |
| Harvest | Trailers onto wet ground? | Soil water | Speed now against compaction for years |
| After harvest | What went wrong? | Breakdown, diary, what-if | Picks next year's plan |

## Can it be simulated?

Measured with the throwaway prototype in a 4-core cloud container, on 4 million pixels (400 ha at 1 m):

| | One thread | Four threads |
|---|---|---|
| Per pixel per game day | about 50 ns | about 18 ns |
| 400 ha per game day | about 200 ms | about 72 ms |

- That is about 36 ms per real second at 12 in-game hours per second, or about 150 ms if the whole placeholder map (about 1,680 ha) were fields. The larger figure is extrapolated.
- It doesn't include field work, vehicles or drawing, and the prototype stores plain floats, not packed values.
- **A daily pass over every field pixel is affordable.** That could replace the lazy catch-up in 04a. It would also settle how to count frost cycles (06, question 3), as frost and rain are handled on the day they happen.

**Memory is the tighter limit:**

| | Bytes per pixel | Per km² at 1 m | Placeholder map |
|---|---|---|---|
| 04a, without weed arrays (06, question 2) | 216 | 216 MB | 3.6 GB |
| This proposal, core and later variables (estimate, 1–2 bytes per value) | about 73 | 73 MB | 1.2 GB |

- 22 of the 73 bytes are the yield breakdown, needed only while a crop stands.

## What the prototype showed

It ran more than 70,000 simulated seasons of wheat, on heavy and light soil. Its coefficients were adjusted towards the published figures above, so agreement with them proves nothing.

- **The breakdown always adds up.** The difference stayed under 0.01 t/ha in every season checked.
- **Good timing can't be reduced to a rule on heavy soil.** The best fixed drilling plan was the best choice in only 26% of years, and picking the right plan each year was worth about 12.5% more margin. On light soil it was 70% of years and 3%. Heavy land is for planners, and light land is forgiving.
- **The weed trap appears unscripted.** On light soil, direct drilling began among the best strategies. Between the first and last three years of ten, its margin fell by about half as weed seeds built up near the surface. Shallow tillage with ploughing every fourth year avoided that.
- **It catches choices that aren't choices.** A resistant variety won in 100% of years, because it had no downside. Early drilling was the best fixed plan everywhere, because its risks were too small.
- **Looking has to be worth it.** Scouting for disease before spraying gained nothing, because disease barely differed between the test's years. A variable that doesn't vary isn't worth measuring.
- **One number can flip the design.** With weeds set too weak, direct drilling won in at least 93% of years on both soils. With the published figure, it won in 56% on heavy soil and 28% on light.

The last three points argue for building this kind of test into the project early.

## What happens to 04a's variables

| 04a | Proposal |
|---|---|
| `moisture` × 4 | Keep, 3 depths. The deepest should go below 60 cm, because wheat roots reach about 1.5 m [5] |
| `relDensity` × 4 | Keep as compaction, 2 depths |
| `aggregateSize`, `finesFraction`, `cementation` × 4 | Merge into tilth, seedbed only |
| `residue` × 4 | Keep on the surface, plus one buried pool later |
| `nitrateN`, `ammoniumN` × 4 | Merge, 2 depths |
| `organicMatter` × 4 | Merge with worms into soil life |
| `structuralFragility` × 4 | Drop |
| `weedSeeds[]` × 4 | Two groups, 2 depths, plus growing plants |
| `rhizomeFragments[]` × 4 | Drop for now |
| `surfaceRoughness`, `ridgeDirection` | Drop from the simulation, keep for drawing if wanted |
| `surfaceCap` | Keep as crust, later |
| `pH` | Keep, later |
| `phosphorusIdx`, `potassiumIdx` | Merge, later |
| `sand`, `silt`, `clay`, `stoniness` | Keep clay, sand and water-holding |
| `drainageClass`, `slope`, `aspect` | Keep drainage, plus a wetness map from the heights |
| Transfer matrix, workability curve | Keep the ideas. The matrix gets smaller |
| Not in 04a | Crop, brakes, breakdown, grain moisture, disease, cost |

## Suggested order

Each step is playable and explained from the first day.

1. **One crop, fully explained.** Weather, soil water, tilth, compaction, stand, roots, growth, breakdown, job preview. Five implements.
2. **Reasons to choose.** Nitrogen, weeds, residue, grain moisture, cost, a second and third crop, rotation.
3. **Reasons to hold back.** Disease, varieties, lodging, quality, crust, slugs.
4. **The long game.** Soil life, drainage, pH, resistance, bought measurements, variable rate, what-if replay.

Crops that ask different questions: winter wheat (the standard), spring barley (beats grass weeds, short season), oilseed rape (early drilling, clashes with harvest), beans (leave nitrogen behind, low income).

## Sources

Read directly:

- [4] AHDB, [Assessing soil moisture for successful cultivation](https://ahdb.org.uk/knowledge-library/assessing-soil-moisture-for-successful-cultivation)
- [5] AHDB, [Wheat growth guide](https://ahdb.org.uk/knowledge-library/wheat-growth-guide) (PDF, 2025 update)
- [9] Moss 2017, [Black-grass: why has this weed become such a problem in Western Europe](https://media.ahdb.org.uk/media/Default/Imported%20Publication%20Docs/AHDB%20Cereals%20&%20Oilseeds/Weeds/WRAG/Black-grass%20Why%20has%20this%20weed%20become%20such%20a%20problem%20in%20Western-Europe%20and%20the%20solutions%20(2017).pdf), quoting a review by Lutman et al. 2013
- [2] AHDB, [How to assess soil structure](https://ahdb.org.uk/knowledge-library/how-to-assess-soil-structure)
- [8] AHDB, [Testing smarter nitrogen approaches](https://ahdb.org.uk/news/testing-smarter-nitrogen-approaches-at-strategic-cereal-farms)
- [10] AHDB, [Septoria tritici in winter wheat](https://ahdb.org.uk/knowledge-library/septoria-tritici-in-winter-wheat)
- [11] AHDB, [Take-all](https://ahdb.org.uk/take-all)
- [12] AHDB, [An introduction to lodging in cereals](https://ahdb.org.uk/knowledge-library/an-introduction-to-lodging-in-cereals) and [Management of lodging](https://ahdb.org.uk/knowledge-library/management-of-lodging-in-winter-wheat)
- [13] AHDB, [Nitrogen management for milling quality](https://ahdb.org.uk/knowledge-library/nitrogen-management-for-milling-quality-in-wheat)
- [14] AHDB, [Integrated slug control in arable crops](https://ahdb.org.uk/integrated-slug-control-in-arable-crops-risk-assessment-trapping-agronomy-and-chemical-control)
- [17] Johnston et al. 2017, [Changes in soil organic matter over 70 years](https://pmc.ncbi.nlm.nih.gov/articles/PMC5439491/)

Seen only as a search summary or abstract, so check before relying on them:

- [1] Community guides for Farming Simulator 25, such as [this one](https://www.modland.net/fs25-mods/guides/how-to-increase-yield-in-fs25.html). Their numbers disagree
- [3] ADAS, [Agronomics flyer](https://yen.adas.co.uk/sites/default/files/2021-06/ADAS%20Agronomics%20flyer%202021.pdf)
- [6] Obour and Ugarte 2021, [meta-analysis of traffic compaction](https://experts.illinois.edu/en/publications/a-meta-analysis-of-the-impact-of-traffic-induced-compaction-on-so/)
- [7] Alakukku, quoted in [Alakukku and Elonen, on autumn field traffic](https://journal.fi/afs/article/download/72621/34417/96718)
- [15] Cannell et al. 1984, [waterlogging and drought on winter wheat and barley](https://link.springer.com/article/10.1007/BF02232939)
- [16] Potash Development Association, [P and K response](https://www.pda.org.uk/wp/wp-content/uploads/2020/03/pda-pprc.pdf)
- [18] Briones and Schmidt 2017, [tillage and earthworms](https://nora.nerc.ac.uk/id/eprint/517954/), and a [2025 field study in Slovenia](https://www.mdpi.com/2077-0472/15/15/1658)
