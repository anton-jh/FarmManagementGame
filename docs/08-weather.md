# Weather

**Status: Considered (written 2026-12-29, for review),** except for the points marked decided in §3.1. Overview in 04-farming-model.

The weather is what the player plans around. It needs seasons with character, because day-to-day noise averages out over a season.

## 1. Climate data

The climate is a data file. Lund stands for southern Sweden. The figures are SMHI's normals for 1991–2020 (12, [S1]).

| | Jan | Feb | Mar | Apr | May | Jun | Jul | Aug | Sep | Oct | Nov | Dec |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Mean temperature, °C | 0.9 | 1.0 | 3.2 | 7.8 | 12.4 | 15.8 | 18.3 | 17.9 | 14.0 | 9.3 | 5.2 | 2.3 |
| Rain, mm | 55 | 43 | 40 | 34 | 43 | 63 | 62 | 79 | 61 | 68 | 61 | 68 |
| Days with 1 mm or more | 10.8 | 9.3 | 8.7 | 6.4 | 8.0 | 9.2 | 8.8 | 10.5 | 9.3 | 11.0 | 11.4 | 13.0 |
| Sunlight, MJ/m² | 50 | 105 | 258 | 434 | 591 | 610 | 598 | 487 | 313 | 163 | 61 | 34 |

- Rain adds up to 676 mm a year. Within Skåne it ranges from about 500 mm on the south-west coast to 900–1,000 mm in the north [S2].
- The growing season normally starts on 31 March and lasts 232 days [S1].
- Spring is dry and bright, while late summer and autumn are wetter. That gives early drought, and wet weeks during harvest and lifting.

## 2. Making the weather

- One seeded generator per game, part of the simulation state. The weather is the same over the whole map.
- Weather is made one day at a time, with hourly rain, sun, wind and temperature within the day.

**Spells give seasons their character.** Each lasts 20–50 days and has a wetness factor and a temperature offset:

- `wetness = 1 + 0.40 × draw`, kept between 0.25 and 1.9
- Dry spells are warm in summer and cold in winter. Wet spells are the opposite.

**Each day:**

| Value | Rule |
|---|---|
| Wet or dry | The month's normal chance × wetness, at most 92%. A wet yesterday makes it more likely, with a memory of 0.3 |
| Rain on a wet day | 1 mm plus a skewed draw with the month's normal mean, so most days bring little and a few bring a lot |
| Temperature | Month's normal + spell offset + a daily deviation with a memory of 0.75 |
| Night minimum | 2.2 °C below the mean on wet days, 5.2 °C on dry days |
| Sunlight | About 66% of normal on wet days, more on dry days, so the month averages out |
| Snow | A depth for the whole map, from precipitation and temperature. It shields crops from hard frost |

Random draws use lookup tables, not `Log` and `Cos` (determinism rules in CLAUDE.md).

**Checked over 600 generated years** (12): monthly mean temperatures are within 0.5 °C of the normals, and monthly rain within about 3 mm. Extreme months are somewhat too wet, mostly in spring. There are 115 days a year with 1 mm or more (normal 116) and 17 with 10 mm or more (normal 17), but 3.8 with 20 mm or more (normal 3.3). Snow, wind and hourly weather haven't been tried.

## 3. Values worked out from the weather

Farm-wide, kept in a table: one value per day, or per hour where it says so. Pixels look them up, so nothing is worked out twice.

- **Evaporation:** `0.65 × f(temperature) × sunlight ÷ 2.45`, in mm (Makkink's formula). It gives about 580 mm a year, which hasn't been checked against a source.
- **Temperature sums:** the running sum of degrees above 0 °C, above 5 °C, and above 8 °C for maize. A crop's growth stage is the difference between two entries (10, §3).
- **Frost nights:** nights that freeze wet ground and thaw again.
- **Drying power, by the hour:** for ground, grain and cut grass.
- **Dew, by the hour:** water on the plants (§3.1).
- **Fit for spraying:** calm, and without rain for long enough. Dew doesn't count (decided, 2026-12-31).

### 3.1 Dew

Dew makes grain and cut grass damp at night and in the morning (decided, 2026-12-31). Darkness itself has no effect on work for now, and dew never blocks a job.

- **One value for the whole farm,** in mm of water on the plants. It follows from the weather alone, with no random draw of its own and nothing stored per pixel.
- **It forms** between sunset and sunrise, in hours without rain and above 0 °C. It forms faster the calmer the air is, and the further the temperature is below the day's mean. Dry days have the colder nights (§2), so they tend to bring more dew.
- **At most 0.3 mm.** This is a starting point for tuning, without a source.
- **It dries off** after sunrise by the hourly drying power: early on a sunny, windy morning, late on a dull, calm one.
- **A night is unbroken.** Dew carries over midnight.
- **It comes from the air and returns to it.** It never enters the soil water.
- **It affects** grain moisture (10, §7.3) and cut grass (10, §11). It doesn't affect soil, traffic, growth or leaf disease.

## 4. Forecast

| Days ahead | What the player sees |
|---|---|
| 1–3 | Reliable: rain within a few hours, temperature within a degree or two |
| 4–7 | Rough: wet or dry, warmer or colder |
| 8–14 | Tendency only: "likely wetter than normal" |
| Later | What is normal for the season |

- The forecast is the coming weather plus an error that grows with the number of days ahead. The error comes from stable keys (seed, day, days ahead) and shrinks steadily as the day comes closer.
- **It never leaks the truth.** The timeline runs a copy of the simulation on the forecast, not on the coming weather. This is already decided in 07.
- Each field has a line for **when it will be fit for work**: drying to the right moisture, and the next dry window. For grain and cut grass, the window includes dew, worked out from the forecast weather.
- Later, the player could buy a better forecast.
