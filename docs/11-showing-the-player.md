# Showing the Player

**Status: Considered (written 2026-12-29, for review),** except for the points decided in 04. Overview in 04-farming-model.

The model is only as good as what the player can learn from it. Every variable must be visible before the decision it affects, and explained after harvest.

## 1. What can be seen

| Variable | By looking | Spade test | Paid tool adds |
|---|---|---|---|
| Soil water | Dark or pale ground, puddles | Dry, crumbly, plastic or waterlogged, at three depths | Moisture sensors: a value over time |
| Tilth | Clods, crumbs or dust | Same, in words | – |
| Topsoil compaction | Wheel tracks | Loose, firm or compacted | Penetrometer: a map |
| Deep compaction | Stunted or thirsty patches in summer | Compacted below ploughing depth, yes or no. Recently loosened, yes or no | Penetrometer: a map |
| Residue | Straw on the ground | – | – |
| Buried residue | – | Straw, tops or grass roots, fresh or rotted | – |
| Nitrogen | Pale crop | – | Soil test: a value, a date and a margin of error. Greenness map |
| Nitrogen release | A small square left without fertiliser: how green it stays | – | Soil test: low, medium or high |
| Acid soil | Poor, patchy growth of beet, barley and clover | Quick test: acid, fine or limy | Soil test: a pH map |
| Leaf disease | Spots on the leaves. Dark, dying patches in potatoes | Few, some or many | – |
| Sick ground | Poor patches that come back in the same place | Years since the same kind of crop, from the field's history | Soil test: low, medium or high |
| Weeds | Growing weeds | – | Last year's weed map |
| Fallen crop | Lying flat | – | – |
| Stand | Gaps in the rows | Plants per m² at the spot | Drone count: a map |
| Undersown crop | Green below the stubble | Plants per m² at the spot | – |
| Clover | Flowers and leaves | Share at the spot, roughly | – |
| Roots | – | Depth at the spot | – |
| Dew | Wet, glistening crops and cut grass | – | – |
| Ripeness | Colour | Hand sample: grain moisture now, with any dew. For maize also how dry the whole crop is | Moisture meter on the combine |
| Tubers | – | Size and weight at the spot | – |
| Cut grass | Lying in rows, green to grey | Dry enough or not, now | Feed value test |

- **Looking is free** and always available.
- **The spade test** is free but covers one spot, so it takes attention. It answers in words.
- **Tools** give values, maps and dates, and can be tied to progression. They save time and find what a spot test misses. They never show something that looking gives no hint of.

## 2. Before a job

**The preview** shows the ground before and after, with the share that is too wet or too dry. It uses the simulation's own rules on a copy.

- It describes the soil, stand and weeds after the pass. It never predicts yield or profit.
- Example: *Power harrow, now: tilth cloddy → crumbly on 70% of the field. 30% is too wet and will smear.*

**The crop handbook** is always open, in words and rough ranges: *Undersown leys need light. A dense, well-fed barley crop leaves gaps in the ley.*

## 3. While it grows

- **What holds it back now:** too cold, too dry, short of nitrogen, waterlogged or nothing (10, §2.4). It is shown for the field, with the share of the area.
- **What is coming up:** weeds, leaf spots and a crop heavy enough to fall over, each with the sign that shows it. A sign must come early enough to act on.
- **Expected yield:** a range for every growing crop.
  - The width comes from the weather still to come, using random futures that fit the forecast.
  - It counts only work already done, so it can't be used to search for a plan.
- **For ripe grain and cut grass:** the next dry window, such as *dry from about 11 to 20* (08, §4).
- **For a ley:** what stands now, its feed value today, and how both will change over the next days.
- **For maize:** how far it has ripened compared with a normal year, and what the forecast does to that. In autumn it shows both ways to harvest: dry matter now if chopped, and grain and its moisture if threshed.
- **For potatoes:** the next rain in the forecast next to the days of spray protection left.
- **For beet and potatoes:** what stands now, and how much it is growing per week. It shows the forecast for the ground next to it, and leaves the choice to the player.

## 4. After harvest

There is no perfect yield to compare with (10, §2). The harvest report tells the season's story and compares it with real alternatives.

**Example:** a season from the prototype. Winter wheat on loam, drilled 2 October, on a weedy field compacted below ploughing depth. Harvested: **4.5 t/ha.**

| Weeks from mid-March | What held it back |
|---|---|
| 1 | Cold |
| 2–3 | Nothing. It grew freely |
| 4–6 | Short of nitrogen, until the main dose in late April |
| 7–10 | Nothing |
| 11–18 | Too dry, from the end of May until the crop began to ripen in mid-July |

| What trouble cost | t/ha |
|---|---|
| Without the deep compaction | +2.8 |
| Without weeds | +1.1 |

| What if | t/ha |
|---|---|
| Two weeks earlier / later | −0.1 / +0.1 |
| 40 kg more / less nitrogen | +0.1 / −0.5 |

- **The story** comes from the season record: weeks and causes, with the events that mattered and the pass or weather behind them (*thin stand: harrowed 28 September while too wet*).
- **What trouble cost** is always shown. The game reruns the season on sample pixels without one trouble at a time: weeds, disease, compaction, acid soil or standing water. Only the ones that mattered are listed.
- **The figures don't add up to a total,** and the report says so. Causes affect each other: with deeper roots, the weeds cost something else.
- **Comparisons:** with last year, another field, or two areas the player marks. A strip left untreated is a test the player can read.
- **Leys** get one report per year, with each cut listed: amount, feed value and price.
- **An undersown crop** shows in two reports: how much light it took from the main crop, and later its own yield.
- **Field diary:** every pass, with the soil and weather at the time.
- **Costs are booked to the ground they covered,** so margin can be shown like yield. Work that wasn't needed shows there: a spray with hardly any weeds, or lime on good ground.
- **Maps** of yield and causes need yield mapping. Without it there are only field totals.
- **Several years:** a field page with crops, yields, compaction, weeds, pH and nitrogen over time. Most of what leys and rotations do shows only there.

### What if

After harvest, the player can rerun the season on sample pixels with one of their own choices changed: another drilling date, no fertiliser, straw baled earlier.

- It works because pixels don't depend on each other and the simulation is deterministic.
- It only covers weather that has passed, and the best answer changes between years. So it teaches without giving a recipe.
- It can be tied to progression.

## 5. Why the rules don't give the answer away

- **The weather to come** is only known for a few days, and seasons differ.
- **Each field** has traits that show only through measuring and experience: pH, nitrogen release, compaction and seeds in the ground.
- **All fields want the same dry days.** The best plan for one is rarely the best for the farm.
- **Years affect each other,** through weeds, compaction, clover and nitrogen.
- **Prices** move after the decision.

Two limits protect this: the preview never predicts yield, and *What if* only looks back. The tests in 04 check that attention beats routine and that no single recipe wins.

## 6. Long games

- Keep yield maps and season records for recent years (suggested: ten), and field totals for all years.
- A season's snapshot for *What trouble cost* and *What if* is kept until the next harvest.
