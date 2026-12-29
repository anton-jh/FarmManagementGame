# Farming Model

How weather, soil, crops and field work turn into yield. This is the overview. Details are in 08-weather, 09-soil, 10-crops and 11-showing-the-player. Sources and checks are in 12-evidence.

**Status: Considered (written 2026-12-29, for review),** except for the points under Decided.

## Decided (2026-12-29)

- **Region:** north-west Europe, starting with southern Sweden.
- **Core first:** the core variables are specified in full, later ones only in outline.
- **Root crops, leys that regrow for several years, and undersowing** belong in the game.
- **Attention beats routine.** A player who looks at the fields and reacts does clearly better than one who does the same thing year after year.
- **The rules are mostly visible** to the player, in words and rough ranges. Never as formulas, and never as a best plan.
- **Yield breakdown:** field totals are always shown. Maps for each cause need yield mapping on the combine.
- **Measuring tools,** such as yield mapping and soil analysis, can be gated behind progression, once the game has it.
- **Length:** a typical game lasts 10–20 farm years, but the model must also hold up in much longer ones.
- **Livestock** is out of scope for now. Manure is something to buy.

## Principles

- **Store state, not history.** Weather and field work change the state of each pixel. They never set it outright.
- **A crop explains itself.** Each day it could have grown a certain amount. Named brakes take shares of that, and each loss is booked to the brake that took it (10, §2).
- **Every variable must be a decision.** The player can change it or plan around it, see or measure it in time, and trace it to yield, quality, cost or time.
- **Attention needs four things** (12, §5):
  - fields that differ, and stay different
  - signs the player can see before the decision, early enough to act on
  - work that costs something when it isn't needed
  - mistakes that hurt but can be repaired
- **No pixel depends on its neighbours.** This keeps the daily work parallel, and lets the game rerun a few sample pixels (11, What if).
- **Losses never come from nowhere.** Water, nitrogen, seeds and plant matter only appear or disappear through a named source or sink.

## The day

Each field gets one daily step, at a fixed time. It works through every pixel under the field's mask, in this order:

1. Rain, runoff, drainage and evaporation (09, §2.1)
2. Frost, settling and slow recovery of the soil (09, §2.2)
3. Nitrogen release, tie-up and losses (09, §2.3)
4. Weeds (10, §6)
5. The undersown crop (10, §8)
6. Roots, water use and nitrogen use (10, §4–5)
7. Growth, brakes and the breakdown (10, §2)

- Field work changes the ground when it happens, in pieces (03).
- Between two daily steps, the seedbed's water is the stored value plus today's rain so far, minus today's drying so far. It is worked out when needed and stored only by the next step.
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
| 8 | Weeds: autumn grasses and spring broadleaves | 10 | Plough, wait, spring crops, leys, spray, hoe |
| 9 | Plant stand | 10 | Seed rate, seedbed, date |
| 10 | Growth stage (worked out, not stored) | 10 | Drilling date, cutting date |
| 11 | Root depth | 10 | Avoid compaction, drill in time |
| 12 | Undersown crop | 10 | Thinner main crop, less nitrogen, straw off quickly |
| 13 | Clover share in a ley | 10 | Seed mix, less nitrogen |
| 14 | Growth and the yield breakdown | 10, 11 | Everything |
| 15 | Ripeness, grain moisture and crop lying on the ground | 10 | When to cut and when to collect |
| 16 | Weather and forecast | 08 | Plan around it |
| 17 | Hours fit for work (worked out) | 08, 09 | Machine size, field order |
| 18 | Cost, booked to the ground | 11 | Skip passes that don't pay |

Variables 6, 12 and 13 were added to the earlier core because leys, beet tops and undersowing need them.

## Core crops

| Crop | Asks a different question |
|---|---|
| Winter wheat | Drill early for yield, or late for fewer weeds? |
| Spring barley | Breaks the grass weeds, and carries undersown crops |
| Grass–clover ley | When to cut, how much nitrogen, when to plough it up? |
| Undersown ley or catch crop | Give up some grain now for next year's crop? |
| Sugar beet | Lift now, or let it grow and risk wet ground? |

Potatoes, oilseed rape, beans and other cereals come later (10, §12).

## Later variables

In outline only. Each must pass the same tests as the core before it is added.

| Variable | What it adds | Main levers |
|---|---|---|
| Soil-borne disease, one value per crop family | The reason to rotate: take-all in wheat, nematodes in beet and potatoes | Years between host crops |
| Leaf disease, one per crop | A spray decision that depends on the year | Variety, date, fungicide timing |
| Variety traits | Choice of seed. Every strength must cost something | Choice at drilling |
| Lodging | The penalty for pushing too hard | Nitrogen, seed rate, variety |
| Quality: protein, sugar, damage | A second goal besides tonnes | Late nitrogen, harvest date |
| Surface crust | The penalty for a dusty seedbed before hard rain | Fewer passes, ribbed roller |
| Slugs (worked out, not stored) | Risk in rough, trashy, wet seedbeds | Fine, firm seedbed |
| Soil life: structure, organic matter and worms as one value | The long-term reward for less tillage, residue and leys | Tillage, residue, leys, manure |
| Drainage work | The long-term fix for wet land | Pipe drains, mole drains |
| pH, and phosphorus with potassium | Rare, simple jobs that vary within a field | Lime, fertiliser |
| Herbicide resistance | Stops spraying from being the only answer | Mixing methods |
| Creeping weeds (couch, docks) | A stronger reason to end an old ley | Tillage, timing |
| Irrigation | A direct answer to drought, mostly for potatoes | Water and equipment |
| Variable-rate application, tyre pressure, working speed | Finer control | Equipment |

## Left out on purpose

| Variable | Why |
|---|---|
| Cementation, fines, structural fragility | Hidden memories of old mistakes. Tilth and compaction tell the same story visibly |
| Clod size, moisture and organic matter in four layers | Nobody decides anything about clod size at 50 cm |
| Nitrate and ammonium separately | One lever, one symptom |
| Weed species and rhizomes | Two groups are enough for every decision so far |
| Sulphur, magnesium, trace elements | Same answer as nitrogen: buy a product |
| Water flowing between pixels | Ties every pixel to its neighbours. A fixed wetness map from the heights does the job |
| Leaves, tillers and ears | The brakes cover their effect |
| Fungi, bacteria, humidity, CO₂, salinity | No lever, or it doesn't vary here |
| Combine settings, wear of each part, birds and deer | Busywork, or loss without an answer |

## Acceptance tests

These must emerge from the model. Never script or special-case one to make it pass. The last column says whether the throwaway prototype showed it (12, §4).

| | Scenario | Prototype |
|---|---|---|
| 1 | Clay ploughed in autumn gets better tilth from a hard winter than from a mild one. Ploughed in spring, it stays cloddy and gives a thinner stand | Yes |
| 2 | Wheat after wheat without ploughing: grass weeds build up over the years until they take a large share of the yield. Ploughing, spring crops or a ley prevent it | Partly. A spring crop every other year only delays it, and with yearly ploughing the weeds die out |
| 3 | Deep compaction: roots stay shallow, and the crop runs dry while there is water below. The loss is booked to *blocked roots* | Yes |
| 4 | Subsoiling in dry soil, then loaded trailers on it when wet: the gain is lost | Not tested |
| 5 | Waiting for a flush of weeds and killing it means fewer weeds and a later drilling date | Not tested |
| 6 | Headlands and tramlines yield less than the rest of the field | Not tested |
| 7 | A catch crop undersown in barley cuts nitrogen leaching, most in kilograms on sand | Yes |
| 8 | A dense, well-fed barley crop leaves a thinner undersown ley than a thin, hungry one. Straw left lying makes it thinner still | Yes |
| 9 | Without nitrogen, a clover ley yields far more than pure grass. With plenty of nitrogen, the difference is small and the clover fades | Yes |
| 10 | A last cut in September lowers next spring's first cut, compared with mid-August | Yes |
| 11 | Wheat after a ley needs less nitrogen than wheat after wheat, and has fewer grass weeds | Yes |
| 12 | Beet gains less for each week it stays in the ground in autumn, while the damage from lifting grows | Yes |
| 13 | Lifting late leaves no time to drill winter wheat | No. The prototype has a fixed last date for wheat, so the outcome is scripted |
| 14 | A ley is usually worth ploughing up after about 3–5 years, and the best year depends on how it was treated | No. Yields fall too slowly to decide it, and there are no prices yet |

Properties that must always hold:

- **The breakdown adds up:** possible yield minus the booked losses is the harvested yield, for every pixel.
- **Conservation:** water, nitrogen, seeds and plant matter balance over any period.
- **Long games:** after 100 years of any rotation, every value is within its range and has settled at a level that depends on the farming.
- **Determinism:** same state for any speed, frame rate and thread count.
- **No recipe wins:** on every soil type, a plan that reacts to weather and soil beats the best fixed plan by a clear margin (suggested: 5% of the yield). The best fixed plan differs between soil types.
- **No choice is always right:** for each choice, both sides win in a fair share of simulated years (suggested: at least 20%).

**No recipe wins** fails with the rules in 10. With the alternative in 06, question 4, a plain attentive plan beat the best habit found by 18% after costs, on a farm with all three soils (12, §5). It isn't tested for each soil type alone. **No choice is always right** also fails with the rules in 10. With the alternative, it holds for the drilling day of wheat only in part: each of eight days won in 5–20% of seasons.

## What this needs from other systems

- **Maps (02):** a soil type for each pixel. Not built yet.
- **Fields (02):** one undersown crop below the main crop. Not built yet.
- **Vehicles and jobs (07):** new kinds of work: spreading, spraying, hoeing, mowing, raking, baling and lifting. New goods to carry: straw, silage, hay and beet.
- **Economy:** prices for forage, since there is no livestock to eat it.

## Building it

The phases, and which acceptance tests each one unlocks, are in 05-roadmap.
