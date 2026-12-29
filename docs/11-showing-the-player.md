# Showing the Player

**Status: Considered (written 2026-12-29, for review),** except for the points decided in 04. Overview in 04-farming-model.

The model is only as good as what the player can learn from it. Every variable must be visible before the decision it affects, and explained after harvest.

## 1. What can be seen

| Variable | By looking | Spade test | Paid tool adds |
|---|---|---|---|
| Soil water | Dark or pale ground, puddles | Dry, crumbly, plastic or waterlogged, at three depths | Moisture sensors: a value over time |
| Tilth | Clods, crumbs or dust | Same, in words | – |
| Topsoil compaction | Wheel tracks | Loose, firm or compacted | Penetrometer: a map |
| Deep compaction | Stunted or thirsty patches in summer | Compacted below ploughing depth, yes or no | Penetrometer: a map |
| Residue | Straw on the ground | – | – |
| Buried residue | – | Straw, tops or grass roots, fresh or rotted | – |
| Nitrogen | Pale crop | – | Soil test: a value, a date and a margin of error. Greenness map |
| Weeds | Growing weeds | – | Last year's weed map |
| Stand | Gaps in the rows | Plants per m² at the spot | Drone count: a map |
| Undersown crop | Green below the stubble | Plants per m² at the spot | – |
| Clover | Flowers and leaves | Share at the spot, roughly | – |
| Roots | – | Depth at the spot | – |
| Ripeness | Colour | Hand sample: grain moisture | Moisture meter on the combine |
| Cut grass | Lying in rows, green to grey | Dry enough or not | Feed value test |

- **Looking is free** and always available.
- **The spade test** is free but covers one spot, so it takes attention. It answers in words.
- **Tools** give values, maps and dates, and can be tied to progression. They save time and find what a spot test misses. They never show something that looking gives no hint of.

## 2. Before a job

**The preview** shows the ground before and after, with the share that is too wet or too dry. It uses the simulation's own rules on a copy.

- It describes the soil, stand and weeds after the pass. It never predicts yield or profit.
- Example: *Power harrow, now: tilth cloddy → crumbly on 70% of the field. 30% is too wet and will smear.*

**The crop handbook** is always open, in words and rough ranges: *Undersown leys need light. A dense, well-fed barley crop leaves gaps in the ley.*

## 3. While it grows

- **Expected yield:** a range for every growing crop, with its brakes and what is still at risk.
  - The width comes from the weather still to come, using random futures that fit the forecast.
  - It counts only work already done, so it can't be used to search for a plan.
- **Lost and at risk are separate.** What a brake has taken is gone. What it will still take can be saved by acting.
- **For a ley:** what stands now, its feed value today, and how both will change over the next days.
- **For beet:** what stands now, and how much it is growing per week. It shows the forecast for the ground next to it, and leaves the choice to the player.

## 4. After harvest

**The harvest report** lists possible yield, each loss with its reason, and what was harvested. It always adds up.

| Winter wheat (made-up example) | t/ha | Main reason |
|---|---|---|
| Possible this season | 13.7 | |
| Drilled late | −0.6 | 10 October, waited for dry ground |
| Thin stand | −0.9 | Cloddy seedbed: harrowed while too wet |
| Weeds | −0.4 | Autumn grasses, third wheat in a row |
| Too dry | −1.2 | Dry May and June |
| Blocked roots | −0.7 | Compacted below ploughing depth since the beet harvest |
| Harvest losses | −0.3 | |
| **Harvested** | **9.6** | |

- **Leys** get one report per year, with each cut listed: amount, feed value and price.
- **An undersown crop** shows in two reports: what it cost the main crop, and later its own yield.
- **Field diary:** every pass, with the soil and weather at the time.
- **Costs are booked to the ground they covered,** so margin can be shown like yield.
- **Maps for each cause** need yield mapping. Without it there are only field totals.
- **Comparisons:** with last year, another field, or two areas the player marks. A strip left untreated is a test the player can read.
- **Several years:** a field page with crops, yields, compaction, weeds and nitrogen over time. Most of what leys and rotations do shows only there.

### What if

After harvest, the player can rerun the season on sample pixels with one thing changed: another drilling date, no fertiliser, straw baled earlier.

- It works because pixels don't depend on each other and the simulation is deterministic.
- It only covers weather that has passed. It can be tied to progression.

## 5. Why the rules don't give the answer away

- **The weather to come** is only known for a few days, and seasons differ.
- **Each field** has traits that show only through measuring and experience.
- **All fields want the same dry days.** The best plan for one is rarely the best for the farm.
- **Years affect each other,** through weeds, compaction, clover and nitrogen.
- **Prices** move after the decision.

Two limits protect this: the preview never predicts yield, and *What if* only looks back. The tests in 04 check that no fixed plan wins. The first prototype results aren't good enough yet.

## 6. Long games

- Keep yield and cause maps for recent years (suggested: ten), and field totals for all years.
- A season's snapshot for *What if* is kept until the next harvest.
