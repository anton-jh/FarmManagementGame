# Farming Model

How weather, soil, crops and field work turn into yield. This is the overview. Details are in 08-weather, 09-soil, 10-crops and 11-showing-the-player. Sources and checks are in 12-evidence.

**Status: Considered (written 2026-12-29, for review),** except for the points under Decided and those marked decided in The day.

## Decided (2026-12-29)

- **Region:** north-west Europe, starting with southern Sweden.
- **Core first:** the core variables are specified in full, later ones only in outline.
- **Root crops, leys that regrow for several years, and undersowing** belong in the game. So do **potatoes**, and **maize** both chopped for feed and threshed for grain.
- **Attention beats routine.** A player who looks at the fields and reacts does clearly better than one who does the same thing year after year.
- **Weeds are a middle way.** They spread fast enough to matter, but give at least one season of clear warning before a field is in trouble (10, §6). Drilling later is one of several answers to them, and needs no reward of its own.
- **The rules are mostly visible** to the player, in words and rough ranges. Never as formulas, and never as a best plan.
- **No perfect yield.** Crops, weeds and undersown plants share light, water and nitrogen, and the harvest is what the crop managed to build (10, §2).
- **Harvest report:** the season's story, with what trouble cost and *What if* answers that don't add up to a total (11, §4). Field figures are always shown. Maps need yield mapping on the combine.
- **pH, leaf disease, sick ground and nitrogen release that differs between fields** belong to the core.
- **Irrigation** comes later. Until then, potatoes depend on the summer's rain.
- **Measuring tools,** such as yield mapping and soil analysis, can be gated behind progression, once the game has it.
- **Length:** a typical game lasts 10–20 farm years, but the model must also hold up in much longer ones.
- **Livestock** is out of scope for now. Manure is something to buy.

## Principles

- **Store state, not history.** Weather and field work change the state of each pixel. They never set it outright.
- **A crop explains itself.** Each day it notes what held it back most (10, §2.4). That becomes the season's story.
- **Good things have a price.** No choice is simply better. A lush crop grows faster, but dries out the ground, gets more disease and falls over more easily.
- **Every variable must be a decision.** The player can change it or plan around it, see or measure it in time, and trace it to yield, quality, cost or time.
- **Attention needs four things** (12, §4):
  - fields that differ, and stay different
  - signs the player can see before the decision, early enough to act on
  - work that costs something when it isn't needed
  - mistakes that hurt but can be repaired
- **No pixel depends on its neighbours.** This keeps the daily work parallel, and lets the game rerun a few sample pixels (11, What if).
- **Losses never come from nowhere.** Water, nitrogen, seeds and plant matter only appear or disappear through a named source or sink.

## The day

Each field gets one daily step, at midnight (decided, 2026-12-31). It closes the day that just ended. How the computing is spread out is in 03, The daily step. The step works through every pixel under the field's mask, in this order:

1. Rain, runoff, drainage and evaporation (09, §2.1)
2. Frost, settling and slow recovery of the soil (09, §2.2)
3. Nitrogen release, tie-up and losses (09, §2.3)
4. Weeds that emerge and seeds that die (10, §6)
5. Leaf disease and sick ground (10, §7.1, §10.2 and §10.3)
6. All plants together: light, water, nitrogen and growth (10, §2–5)
7. Crops that fall over (10, §7.2), and the season record (10, §2.4)

- Field work changes the ground when it happens, in pieces (03).
- Between two daily steps, the water in the seedbed and topsoil follows today's weather (decided, 2026-12-31). It is worked out when needed and stored only by the next step (09, §2.1). The moisture of cut grass lying on the ground also follows the weather (decided, 2026-12-31; 10, §11). Everything else changes only in the step or through field work.
- Ground outside the fields isn't simulated.

## Core variables

| | Variable | Where | What the player does about it |
|---|---|---|---|
| 1 | Soil type | 09 | Nothing. It is the map, and gives fields different right answers |
| 2 | Soil water: seedbed, topsoil, subsoil | 09 | Wait, choose which field goes first, leave residue |
| 3 | Tilth, from clods to dust | 09 | Cultivate at the right moisture, let frost work |
| 4 | Compaction: topsoil, and below ploughing depth | 09 | Stay off wet ground, lighter loads, plough or subsoil |
| 5 | Residue on the surface | 09 | Bale or chop, bury or leave |
| 6 | Buried residue and its nitrogen | 09 | Straw, beet tops, ploughed-in leys |
| 7 | Available nitrogen: topsoil, subsoil | 09 | Rate, timing, previous crop, clover, catch crop |
| 8 | Nitrogen release, different in each field | 09 | Feed each field by what it needs |
| 9 | pH | 09 | Lime where it is acid |
| 10 | Weeds: autumn grasses and spring broadleaves | 10 | Plough, wait, spring crops, leys, spray, hoe |
| 11 | Leaf disease: leaf spots in wheat, blight in potatoes | 10 | Fungicide when spots and rain come together, or before the rain for blight. Drill later |
| 12 | Plants, leaves and reserves | 10 | Seed rate, seedbed, date |
| 13 | Falling over | 10 | Less nitrogen, thinner stand |
| 14 | Growth stage (worked out, not stored) | 10 | Drilling date, cutting date |
| 15 | Root depth | 10 | Avoid compaction, drill in time |
| 16 | Undersown crop | 10 | Thinner main crop, straw off quickly |
| 17 | Clover in a ley | 10 | Seed mix, less nitrogen |
| 18 | The season record | 10, 11 | Learn from it |
| 19 | Ripeness, grain moisture and crop lying on the ground | 10 | When to cut and when to collect. Chop or thresh maize |
| 20 | Weather and forecast | 08 | Plan around it |
| 21 | Hours fit for work (worked out) | 08, 09 | Machine size, field order |
| 22 | Cost, booked to the ground | 11 | Skip passes that don't pay |
| 23 | Sick ground, one value per crop family | 10 | Years between beet, between potatoes, and between cereals |

Falling over is in the core because it is the price of a lush crop (10, §2.3).

## Core crops

| Crop | Asks a different question |
|---|---|
| Winter wheat | Drill early for yield, or late for fewer weeds? |
| Spring barley | Breaks the grass weeds, and carries undersown crops |
| Grass–clover ley | When to cut, how much nitrogen, when to plough it up? |
| Undersown ley or catch crop | Give up some grain now for next year's crop? |
| Maize | A warm enough summer for grain, or chop it for feed? |
| Sugar beet | Lift now, or let it grow and risk wet ground? |
| Potatoes | Is it worth the cost, the sprays before every rain and the years between? |

Oilseed rape, beans and other cereals come later (10, §12).

## Later variables

In outline only. Each must pass the same tests as the core before it is added.

| Variable | What it adds | Main levers |
|---|---|---|
| Leaf disease in other crops than wheat and potatoes | More spray decisions that depend on the year | Variety, date, fungicide timing |
| Variety traits | Choice of seed. Every strength must cost something | Choice at drilling |
| Quality: protein, sugar, damage | A second goal besides tonnes | Late nitrogen, harvest date |
| Surface crust | The penalty for a dusty seedbed before hard rain | Fewer passes, ribbed roller |
| Slugs (worked out, not stored) | Risk in rough, trashy, wet seedbeds | Fine, firm seedbed |
| Soil life: structure, organic matter and worms as one value | The long-term reward for less tillage, residue and leys | Tillage, residue, leys, manure |
| Drainage work | The long-term fix for wet land | Pipe drains, mole drains |
| Phosphorus with potassium | A rare, simple job that varies within a field | Fertiliser |
| Herbicide resistance | Stops spraying from being the only answer | Mixing methods |
| Creeping weeds (couch, docks) | A stronger reason to end an old ley | Tillage, timing |
| Irrigation | A direct answer to drought, mostly for potatoes. Suggested before potato prices are balanced | Water and equipment |
| Potato storage, sizes and stone separation | A second harvest decision, and a machine choice | Store, sort, separate |
| Variable-rate application, tyre pressure, working speed | Finer control | Equipment |

## Left out on purpose

| Variable | Why |
|---|---|
| Cementation, fines, structural fragility | Hidden memories of old mistakes. Tilth and compaction tell the same story visibly. The one exception is freshly loosened subsoil, which a spade test shows |
| Clod size, moisture and organic matter in four layers | Nobody decides anything about clod size at 50 cm |
| Nitrate and ammonium separately | One lever, one symptom |
| Weed species and rhizomes | Two groups are enough for every decision so far |
| Sulphur, magnesium, trace elements | Same answer as nitrogen: buy a product |
| Water flowing between pixels | Ties every pixel to its neighbours. A fixed wetness map from the heights does the job |
| Tillers and ears one by one | Leaf area and room for grain cover their effect |
| Fungi, bacteria, humidity, CO₂, salinity | No lever, or it doesn't vary here. Dew follows from temperature, wind and sun instead of humidity (08, §3.1) |
| Combine settings, wear of each part, birds and deer | Busywork, or loss without an answer |

## Acceptance tests

These must emerge from the model. Never script or special-case one to make it pass. The last column says whether the throwaway prototype showed it (12, §4).

| | Scenario | Prototype |
|---|---|---|
| 1 | Clay ploughed in autumn gets better tilth from a hard winter than from a mild one. Ploughed in spring, it stays cloddy and gives a thinner stand | Yes |
| 2 | Wheat after wheat without ploughing: grass weeds build up over the years until they take a large share of the yield. Ploughing, spring crops or a ley prevent it | Yes. Without ploughing or spraying, wheat loses over half its yield. Ploughing, or spraying with barley every other year, holds the weeds at a low level |
| 3 | Deep compaction: roots stay shallow, and the crop runs dry while there is water below. The season's story says so | Yes, but the story doesn't tell the two kinds of dry apart yet |
| 4 | Subsoiling in dry soil, then loaded trailers on it when wet: the gain is lost | Yes |
| 5 | Waiting for a flush of weeds and killing it means fewer weeds and a later drilling date | Partly. Waiting works, but working the ground early to start the flush doesn't help |
| 6 | Headlands and tramlines yield less than the rest of the field | Not tested |
| 7 | A catch crop undersown in barley cuts nitrogen leaching, most in kilograms on sand | Yes, but too well |
| 8 | A dense barley crop leaves a thinner undersown ley than a thin one. Straw left lying makes it thinner still | Partly. The stand differs at harvest, but the next year's yield doesn't. Straw isn't tested |
| 9 | Without nitrogen, a clover ley yields far more than pure grass. With plenty of nitrogen, the difference is small and the clover fades | Yes, from the second year |
| 10 | A last cut in September lowers next spring's first cut, compared with mid-August | Partly. The effect is much too small |
| 11 | Wheat after a ley needs less nitrogen than wheat after wheat, and has fewer grass weeds | Yes |
| 12 | Beet gains less for each week it stays in the ground in autumn, while the damage from lifting grows | Yes |
| 13 | Lifting late leaves no time to drill winter wheat | Not tested |
| 14 | A ley is usually worth ploughing up after about 3–5 years, and the best year depends on how it was treated | Partly. Yields peak around year 4 and then fall, but there are no prices yet |
| 15 | Lime pays on an acid field and is wasted on a good one | Yes |
| 16 | Fungicide pays in wet springs and is wasted in dry ones | Yes |
| 17 | A lush, well-fed cereal falls over in heavy rain. A hungry one stands | Yes |
| 18 | In a cool summer, grain maize stays wet and yields less, while maize chopped whole loses little | Yes |
| 19 | Unsprayed potatoes lose much of their crop in a wet summer and little in a dry one | Yes |
| 20 | Potatoes every year yield clearly less than potatoes every fourth year. So does beet | Yes |
| 21 | Weeds left alone cost row crops far more than cereals | Yes |
| 22 | Potatoes lifted from cloddy, wet or cold ground lose more | Yes, by rule. Only the date is tried |
| 23 | Wheat drilled into wet clay stands thinner in spring than wheat drilled when the ground is fit | Yes |

Properties that must always hold:

- **Conservation:** water, nitrogen, seeds and plant matter balance over any period.
- **The season record only records.** The simulation gives the same result without it.
- **Long games:** after 100 years of any rotation, every value is within its range and has settled at a level that depends on the farming.
- **Determinism:** same state for any speed, frame rate and thread count.
- **Attention beats routine:** on every soil type, an attentive player with plain rules of thumb beats the best habit that a search can find by a clear margin (suggested: 5% of the result after costs). More crop must be part of it, not only lower costs.
- **No single recipe:** clearly different ways of farming end up close to each other.
- **No choice is always right:** for each choice, both sides win in a fair share of simulated years (suggested: at least 20%).

In the prototype (12, §4):

- Attention beat the best habit by 12% on a farm with all three soils, or 28% with the same crops, and with more crop. It isn't tested for each soil type alone.
- Both sides won at least 20% of the time in 13 of the 14 choices tried. Before barley, ploughing was right in 84%.
- Late drilling where weedy hardly rewards attention, which is accepted. Neither does chopping or threshing maize yet (06, question 4).

## What this needs from other systems

- **Maps (02):** a soil type for each pixel. Not built yet.
- **Fields (02):** one undersown crop below the main crop. Not built yet.
- **Vehicles and jobs (07):** new kinds of work: spreading, spraying, hoeing, mowing, raking, baling and lifting. New goods to carry: straw, silage, hay and beet.
- **Economy:** prices for forage, since there is no livestock to eat it.

## Building it

The phases, and which acceptance tests each one unlocks, are in 05-roadmap.
