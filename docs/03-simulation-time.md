# Simulation Time and Update Model

## Time scale

- **Range (decided, 2026-12-23):** from real time (1×) up to a maximum of about 1 in-game day per real second (about 86,400×), with almost any speed in between.
- **Steps considered so far:** 60×, 360×, 600×, 3,600×. The exact steps the player gets are open (06, question 1).

- **Same result at every speed (decided, 2026-12-23):** a day played in real time ends in exactly the same state as the same day at maximum speed. The simulation never uses coarser steps at higher speeds.

- **Important events lower time acceleration (decided, 2026-12-23):** when something happens that players may need to react to (combine full, machine out of fuel), the game drops to a lower speed so they have time to. In real time nothing needs to change. This only affects the clock, never the simulation's result. Details are open (06, question 1).

## Field passes (decided, 2026-12-23)

A field pass is calculated as a path with known timing, not by moving the vehicle a little every frame.

- **Simulation:** applies the pass's soil effects along the path in the same fixed order at any speed.
- **Renderer:** works out where the vehicle is along the path at the current simulation time and draws it there. It never affects the result.

How a pass handles changes while it is under way is open (06, question 1).

## Simulation clock vs render clock

The renderer can keep running at about 60 FPS while the simulation advances a long way between frames.

```
Real time
    │
    ▼
Simulation clock
    ├── crop growth
    ├── machinery
    ├── weather
    ├── field state
    ├── contracts
    └── economy
```

The design must avoid "1 real second → thousands or millions of expensive object updates". Expensive work must not be tied to the frame rate.

## Update frequency per system

| System | Possible update frequency |
|---|---|
| Rendering | ~60 Hz |
| Player input | Every frame |
| Field passes | Calculated as a timed path; soil effects apply in a fixed order along it |
| Vehicle position on screen | Every frame, read from the path (rendering only) |
| Weather | Minutes to hours |
| Crop growth | Hourly or daily |
| Long-term crop development | Daily |
| Soil state | Each cell is brought up to date only when needed, using `lastUpdatedTick` (spec §1.3). Implement passes apply when they happen. |
| Farm finances | Daily |
| Contracts | When events happen |
| Economic simulation | Periodic or when events happen |

This points to a **discrete-event or variable-frequency** simulation architecture, where not everything is evaluated on every tick.

What triggers a soil cell's catch-up, and how event-counted weather fits that model, is still open (06, question 3).
