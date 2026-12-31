# Open Questions

These are design-level questions the material raises but doesn't answer.

## 1. Simulating across the whole speed range

Decided (2026-12-23), all in 03-simulation-time: the game runs at anything from real time up to a maximum of about 1 in-game day per real second, the result is the same at every speed, a field pass is calculated as a path with known timing, and moving vehicles are never checked against each other.

Decided (2026-12-27): a discrete-event clock (03, Clock model). It answers several questions that were open here:

- **Events in the middle of a tick:** there are no ticks. Events run one at a time in time order, and the clock stops right after an interrupting event, so nothing later has been applied. Of the two options listed earlier (rerun the tick up to the event, or process in time order and stop at it), this is the second.
- **Movement outside field passes:** road transport and other driving use timed paths too, with events only at transitions such as arrival.
- **Changes while a pass is under way:** the cause is an event, and the machine re-plans from its current position.
- **Soil-dependent speed (possible later addition):** the vehicle slows down in heavy or wet soil. Under the clock model the timing of a strip's pieces would be worked out from the soil ahead when the strip starts. Until then, timing comes from vehicle and implement data alone.

What remains open:

- **Speed control:** fixed steps or a continuous setting? Under the clock model both give the same result, so it's a UI and multiplayer choice. Steps suggested in discussion: pause, 1×, 10×, 60×, 360×, 3,600×, 86,400×.
- **Events that lower time acceleration (03):** which events count, and what each does (suggested: notify only, drop to 1×, or pause, set per event type by the player)? Does the game speed up again by itself (suggested: not by default)? Whose events count in multiplayer (question 7)?
- **Granularity:** how long is one piece of a pass, the unit whose soil effects are applied together? Suggested starting point: about 1 m of travel, or one pixel row.
- **Frame budget:** how much of each frame the simulation may use before it falls behind the requested speed. Suggested: about 10 ms.
- **Time unit:** suggested: integer milliseconds.

(03-simulation-time)

## 2. Pixel size and per-pixel storage

Decided (2026-12-04): all spatial state is per pixel (02-world-and-map). What remains open:

- **Pixel size in metres.** 1 m is being tried in the prototype. This sets both memory use and how fine effects like tramlines can be.
- **Storage layout.** One world-wide layer, chunks/tiles, or data only under field masks? One struct per pixel, or one array per variable?

Rough scale, from the estimate in 09, §5 (63 bytes per field pixel always, 115 at most while a crop stands):

| Pixel size | Pixels per km² | Always | At most |
|---|---|---|---|
| 2 m | 250,000 | ~16 MB | ~29 MB |
| 1 m | 1,000,000 | ~63 MB | ~115 MB |
| 0.5 m | 4,000,000 | ~250 MB | ~460 MB |

## 3. When and how soil state is brought up to date

Decided (2026-12-23): drawing or inspecting a pixel never changes it (01-architecture). A view that needs current values computes them on a copy.

Decided (2026-12-31): one step a day for every field pixel, at midnight for all fields, with the computing spread over the following frames (03, The daily step), plus field work when it happens. Between steps, seedbed and topsoil water follow the day's weather (09, §2.1), and so does the moisture of cut grass on the ground (10, §11). The cost is measured in 09, §5.

Nothing remains open here.

## 4. Farming model

Decided (2026-12-29): there is no perfect yield (10, §2), the harvest report is the season's story (11, §4), attention must beat routine, pH, leaf disease, sick ground and differing nitrogen release are in the core, irrigation comes later, and late drilling is just one of several answers to weeds (04). The rest is specified for review in 04 and 08–12. What remains open:

- **Chopping or threshing maize** hardly rewards attention yet (12, §4). Suggested: settle it when there are real prices.
- **How hard should standing water be?** Harsh enough that wet work and thin stands matter, but badly compacted clay drilled into wet ground now fails in about one season of seven.
- **Starting values of the fields:** how compaction, weed seeds, pH and nitrogen release are spread over the map. Suggested: from the game's seed, with a value for each field and smooth variation within it, so that the same map plays differently every time.
- **Do fields stay different** in very long games? Lime and subsoiling even them out. In the prototype, the lead over the best habit fell from 12% in 12 years to 10% in 36, or from 28% to 20% with the best habit's crops.
- **Leys:** young ones yield too little, and the date of the last cut hardly matters (12, §3).
- **Undersowing:** the barley's seed rate hardly matters to the next year's ley.
- **Prices** decide most of what is worth doing with a ley or with maize, when to plough a ley up, and whether potatoes are worth their cost. Those in the prototype are invented.
- **Computing time** must come down for the highest game speeds (09, §5).

## 5. ECS adoption

Will an ECS be used at all? If so, which library, and which systems will be entities?

(01-architecture)

## 6. Map source

Decided (2026-12-24): players make maps from their own imagery in the map editor; the game has no generated maps (02-world-and-map, Map source).

## 7. Multiplayer networking model

Multiplayer is a requirement (01-architecture), but how it works isn't decided.

- **What is synchronised:** player commands, with every machine running the same simulation, or simulation state sent from a host? Sending only commands requires bit-identical results on every machine. Sending state has to cope with the per-pixel data sizes in question 2. The clock model in 03 suits sending commands: each command is stamped with a simulation time slightly in the future and enters every machine's event queue.
- **Session shape:** co-op on one farm, separate farms in one world, or both? How many players?
- **Time control:** who sets the game speed, anywhere from real time to the maximum (question 1)?
- **Joining and reconnecting:** how does a player get the current world state?

## 8. Vehicles and jobs

Decided (2026-12-27): how the player plans jobs, and how vehicles queue, share, follow and support work (07-vehicles-and-jobs). Fields hold one crop, and the player can split and join them during play (02, Fields during play). What remains open:

- **Planning in the interface:** besides dragging vehicles and the planning view (02, Giving orders), one more idea:
  - **Field first:** select a field and choose the work. The game shows the earliest free slot in the timeline, and the player confirms or drags it.
- **Moving jobs (put off, 2026-12-31):** should the player also be able to move all jobs of a field to another field, instead of only copying them (07, Copying jobs)? It would need its own command.
- **Working speed:** following vehicles slow down. Does speed change what an implement does to the soil? It is left for later (04, Later variables).
- **Wet ground (put off, 2026-12-27):** what vehicles do when the ground becomes unworkable during a job. The idea is a setting on the job with a default.
- **Share of the field** that has to meet a condition: which share?

## 9. Weather

Decided (2026-12-31): dew makes grain and cut grass damp, and doesn't count as wet for spraying (08, §3.1). The rest is specified for review in 08-weather. What remains open:

- **Snow, wind, hourly weather and dew** haven't been tried. Dew needs hourly wind, and there is no rule for making that yet.

## 10. Undersown crops

Decided (2026-12-29): a field holds one main crop, plus at most one undersown crop (02, Fields during play).

## 11. Soil types on the map

Decided (2026-12-29): soil types are generated from a seed and the ground heights, unless the map's author has painted them (02, Soil types). What remains open:

- The rules that generate them. The idea is heavier soil in hollows and lighter on ridges.
- When it happens: once when the map is made, or for every new game, so that the same map plays differently.
