# World and Map

## Raster world (considered)

The world would be built on a satellite-image-style map. It would be one large rasterised world instead of a conventional grid with a handful of discrete tiles:

```
World
 ├── terrain
 ├── fields
 ├── roads
 ├── boundaries
 ├── vegetation
 └── other spatial information
```

This gives very high resolution without making every visible thing an individual game entity. It suits agriculture, where much of the state is spatial:

- field boundaries
- crop coverage and growth stages
- soil state
- cultivated and harvested areas
- field work
- terrain

Instead of storing "field #7 is 63% cultivated", the game stores *where* the cultivation has happened.

## Spatial state is per pixel (decided, 2026-12-04)

All spatial simulation state — soil, crop, field work — is stored per pixel. Nothing spatial is collapsed to a single value for the whole field.

- What each pixel stores is in 09, §1 (soil) and 10, §1.1 (crops).
- Effects such as compacted headlands and tramlines depend on this.

Earlier notes ("Summary of previous discussions") considered keeping field-level state plus masks, with raster work only when needed, to keep costs down. That option is rejected. The cost concern is handled by *when* pixels are updated, not by storing less per pixel (see Large-world cost below).

Still open: the size of a pixel in metres, and how the per-pixel data is laid out in memory (see 06, question 2).

## Fields: what a field is vs where it is

A field is still a simulation object, but it holds only what belongs to the field as a whole. Everything spatial lives in the per-pixel layers.

```
Field
 ├── identity (name, ID)
 ├── ownership / rental, contracts
 └── outline → spatial mask
```

- The **field object** answers "what is this field?": its logical and business properties.
- The **mask** answers "where is this field?": which map pixels belong to it.
- Soil properties, crop state and yield potential are **not** stored on the field object. Any field-wide figure (average yield, area worked, area) is derived from the pixels under the mask.

The outline is what the map stores (decided, 2026-12-24):

- A field has one or more parts. Each part is an outer ring with islands (ponds, copses, pylons) cut out of it.
- Ring corners lie on pixel corners, so they are whole numbers.
- The mask is worked out from the outline. A pixel belongs to a part when its centre is inside the outer ring and outside every island (even-odd rule). The field is the union of its parts.
- The maths is exact integer arithmetic, so every machine gets the same mask. Two fields that share an edge share no pixel and leave no gap between them.

## Fields during play (decided, 2026-12-27)

- **One main crop per field, plus at most one undersown crop** (decided, 2026-12-29). The point is that different parts of a field never hold different crops. A different main crop can't be drilled while one is standing.
  - When the main crop has been harvested, the undersown crop becomes the main crop (10, §8).
- **The player can split and join fields** while playing. This is how part of a field gets a crop or treatment of its own.
- Soil and crops belong to the pixels, so splitting and joining changes only the outlines. A joined field keeps its uneven history.
- A field can't be split or joined while a job is queued or under way there.
- Fields can be joined only if they have the same crops, main and undersown, or none has a crop.
- Every resulting field, and every part of it, must be reachable (see Access).
- The outlines are therefore part of a saved game (13). The map holds the ones a new game starts with.

## Large-world cost

A naive approach multiplies four large numbers:

```
huge map × many pixels × many simulation properties × many ticks
```

Per-pixel storage keeps the first three. The fourth is what has to be cut: pixels must not all be updated on every tick.

- **Soil and crops:** one step a day for field pixels, at midnight, plus the effects of field work when it happens (04, The day). Measurements are in 09, §5.
- Ground outside the fields isn't simulated.

This matters most while skipping (03, Skipping).

## Soil types (decided, 2026-12-29)

Every field pixel has a soil type (09, §1.1). It is generated from a seed and the ground heights, unless the map's author has painted it in the map editor. Neither is built yet. Details are in 06, question 11.

## Map files (decided, 2026-12-24)

A map is a `map.json` and an image. The image's pixel grid is the world's pixel grid. Its size sets the world size. The 3D view doesn't show the image; the editor will.

`map.json` holds:

- a format version. A map in any other format is refused with a message.
- the name, the image path and the scale (metres per pixel). The scale may be unset while a map is being made. The image is never resampled.
- the fields' outlines (see Fields above)
- the road network: nodes, and straight segments between them. Roads have no width.
- entrances, boundaries and farmyards (see Access below)
- scenery: woods, watercourses and buildings (barns and silos). It is only for looks and has no effect on access or the simulation.
- ground heights, in a file of their own: a regular grid, coarser than the pixels. Between grid points the ground is two flat triangles per grid square. A map without heights is flat.

Format details are in the README.

## Access (decided, 2026-12-24)

Vehicles reach fields from a farmyard along the road network.

- **Farmyards:** one or more per map. Each has a name and sits on a road node, which is also its position and where vehicles come and go. Only roads connected to a farmyard count.
  - Its outline says what ground it covers: one polygon around the node (decided, 2026-12-28). Vehicles standing on a road inside it are parked there (07, Farmyards).
- **Entrances** are explicit, and come in two kinds:
  - a **point**: a road node, linked to a field
  - a **section**: a stretch of road, linked to a field
- An entrance may be any distance from its field.
- **Implied access** needs no entrance:
  - between two fields, across an edge they share
  - from a road into a field, where the road's centre line touches the field's pixels (this includes a road running exactly along the field's edge)
- Roads may overlap fields.
- **Boundaries** (hedges, ditches, fences) have a single type, "Boundary". A boundary blocks implied access where it lies. It doesn't affect entrances. So boundaries matter only between touching fields and where a road runs inside a field.

## Playable maps (decided, 2026-12-24)

A map is checked when it is listed and when it is loaded. There are two levels:

- **Errors** stop the map from loading. Examples: a broken reference, a duplicate ID, a point outside the image, a section entrance whose road segments don't connect.
- **Problems** make the map unplayable, but it can still be opened in the editor and saved:
  - the scale isn't set
  - there is no farmyard, or a farmyard isn't on a road
  - a farmyard's edge crosses itself or leaves out its road node
  - an entrance isn't on a road, or runs past the end of its road
  - two fields overlap, a field's edge crosses itself, or a field covers no pixels
  - a field, or part of one, can't be reached from a farmyard (see Access)

Only a map without problems can start a game.

## Map source (decided, 2026-12-24)

Maps are made by players from their own imagery, in the map editor. The game ships no maps and has no generated maps. Each player's maps live in a per-user maps folder, one folder per map (README). The procedurally generated placeholder map is a development tool only.

## Map editor (decided, 2026-12-24)

The editor has no user interface yet. Its edits are in `FarmGame.Editing`, with tests. This section describes the editor as it is to be built.

The editor is part of the game app. The main menu opens it on an existing map, or makes a new map from an image: the image is copied into a new map folder and the editor starts with the Scale tool.

- **Scale:** the player picks two points and types how far apart they are on the ground. The image is never resampled.
- **Tools:** Select, Field, Island, Split, Road, Entrance, Boundary, Farmyard, Scale. Entrance measures in metres, so it waits for the scale.
- **Fields never overlap.** A new or reshaped field gives way to the fields around it: it loses any area they already cover. The result is checked on the pixel mask, and an edit that would still leave an overlap is refused with a reason.
- **Shared corners and edges:** points in the same place (field corners, boundary points) move together. A point placed on an edge is added to every outline and boundary that has that edge, so the edge stays shared.
- **Islands:** drawn inside the selected field. An island drawn over the field's edge cuts the edge back.
- **Split and join:** a line drawn across a field cuts it in two. Join makes one field of the selected fields; fields that don't touch become parts of it.
- **Roads** may run over fields. A road point on a road or junction joins the road there.
- **Entrances:** a click on a road or junction makes a point entrance; a drag along the road makes a section entrance. Either goes to the nearest field.
- **Undo and redo:** every edit is one step, up to 500 steps. Save as makes a new map folder with a copy of the image, and its history starts there.
- **Problems** (Playable maps above) are checked in the background after every edit and listed beside the map. Choosing one shows where it is. Pixels no farmyard can reach are tinted red.
- A map with problems can be saved but not played. Saving writes a temporary file and then moves it into place.
- Leaving the editor, or closing the window, with unsaved changes asks first.
- **Split:** the larger piece keeps the field's ID and name; the other becomes a new field. Each entrance goes to the piece nearer to it.
- **Join:** the first selected field keeps its ID and name and takes over the others' entrances.
- **Deleting** takes what depends on it: a field's entrances, a junction's roads, and the entrances and farmyards on those roads. A farmyard's junction goes with it when nothing else uses the junction.
- **A farmyard moves with its junction,** outline included. A new one is a square around its junction.

## Look (decided, 2026-12-26)

- Clean, stylised and somewhat abstract: a representation of the real world, not a copy of it.
- The map lies in plain grey surroundings with faint contour lines, which carry on from the heights at its edge and even out further away. They are decoration, not land.
- Ground colours blend between pixels, so the pixel grid doesn't show.
- Vehicles and implements look like scale models: real proportions, rounded edges, satin paint and the fittings that make them recognisable, but no dirt or wear (decided, 2026-12-31).
  - They are drawn at their true size at every zoom (decided, 2026-12-28).
  - Vehicles are oxide red and implements blue (decided, 2026-12-31).
  - Each kind of implement has its own shape, which its config names. It has no effect on the simulation.
- The land has hills.
- A farmyard is a gravel area. What is parked there (07, Farmyards) isn't drawn (decided, 2026-12-28).
- The ground's fine detail (soil texture, rows, patches, grassy field edges, headlands) is drawn from noise and the field's shape. It doesn't show simulation state; only the ground cover does.
- **Day and night** (decided, 2026-12-31) are only a look. They have no effect on work.
  - Night is a change of colour more than of brightness: cool moonlight with soft shadows, in which the ground stays easy to read. Dawn and dusk are warm, with long shadows.
  - Day length follows the date at Lund's latitude (08). The clock shows solar time, so the sun is highest at 12:00 all year.
  - The light swings within an arc that suits the direction the camera starts in, instead of following the real sun, and the moon continues it without a jump. It stays fixed to the map when the camera turns (decided, 2027-01-01).
  - It shows fully at every game speed. During a skip (03) the map keeps the look from before it, and then fades to the real time of day.
  - Pausing doesn't change the look.
  - With an overlay on, the whole map is in plain daylight, also in the round window.
- **Lamps** (decided, 2026-12-31) come on at dusk. They are hidden under overlays.
  - A vehicle's lamps are on while it drives, works, empties or changes implements, and off while it waits, so active machines stand out. What is attached to it follows it. Implements left on fields stay dark.
  - Its headlights light the ground ahead up to 1 min/s and fade out towards 10 min/s, where they would flicker as it turns.
  - Beacons are on only while it drives on a road. They pulse slowly in real time, whatever the game speed.
  - A vehicle's lamps and beacons are off during a skip, where they would flicker as it starts and stops.
  - Barns have windows that are lit all night, and a lamp that lights the yard in front of them.

## Overlays (decided, 2026-12-26)

An overlay is information the player turns on: ground cover or height. More follow as the simulation gets data to show; an overlay never shows made-up values.

- An overlay is painted into the ground as a texture. It doesn't float above it and doesn't show separate pixels.
- It stays distinct from the real ground: flat colours, with everything it doesn't cover in grey. Vehicles keep their colours.
- The edges of all fields are drawn as thin dark lines while an overlay is on.
- The height overlay has a colour for each step between contour lines, with every fifth line stronger.
- Holding the left mouse button opens a round window onto the real ground.

## Interface (decided, 2026-12-26)

- One panel along the bottom: date, game speed and overlays, with the timeline below them. The timeline can be folded away.
- **Skipping** (decided, 2027-01-01, rules in 03): a button beside the speeds opens a dialog with a date, a time and a few quick choices. Times that are over can't be chosen.
  - A click on the timeline's row of times, with either button, opens a menu with the time under the pointer. One item confirms the skip, and another opens the dialog with that time.
  - During a skip, its target, its progress and a stop button take the place of the speeds.
- **Timeline:** a row per vehicle with its job under way and the planned ones. Now stays in place and time slides past it. It shows up to eight vehicles at once and scrolls to the others.
  - A job is one bar from start to end. Its pauses are small marks along the lower edge, with different looks for waiting, emptying, driving and waits that need the player. Pointing at one says what it is and how long it takes (decided, 2027-01-01).
  - The row under the pointer is highlighted, with the vehicle's name (decided, 2026-12-29).
- **Order of machines** (decided, 2026-12-29): vehicles and implements are listed by type, in the config's order, then by number. This holds for the timeline, the farmyard window and the planning view.
- **Selecting** (decided, 2026-12-31): clicking a vehicle or an implement selects it, on the map, its label, its card in a farmyard or its row in the timeline. It opens no window.
  - A card in the bottom right corner shows the selected machine: for a vehicle what it does, until when, and what comes next, and for an implement its kind and where it is. A button opens its window.
  - The card has a place of its own. It never closes, moves or covers a window that opened by itself. The planning view hides it, as it shows the vehicle anyway.
  - Orders on the map go to the selected vehicle (Giving orders). The timeline and the planning view show the same one.
  - Clicking a field or a farmyard keeps the machine selected. Clicking empty ground, or Esc, deselects it.
  - The map marks the selected vehicle's path ahead, the fields it has work on, and the field whose window is in front.
- **Windows:** clicking a field or a farmyard, or double-clicking a vehicle or an implement, opens a window about it.
  - A window closes when another opens, unless it is pinned. Moving a window pins it, and so does its Pin button (decided, 2026-12-28).
  - Esc closes the windows that aren't pinned. Pressing it twice quickly closes the pinned ones too (decided, 2026-12-28).
  - A window opens at the top right (decided, 2026-12-31). If a pinned one is there, it opens to the left of that.
  - Selecting another machine changes nothing in the windows that are open.
  - The legend of an overlay is in the bottom left corner.
  - Windows stay above the card and the bottom panel, unless the player moves them there. One with more than fits there scrolls.
- **Field window:** what is on the field, its jobs, which can be reordered and removed, and the vehicles for them.
- **Copying a field's jobs** (decided, 2026-12-31): the field is dragged to another one on the map (07, Copying jobs). Its window says so.
  - A line joins the two, and the tag beside the cursor says what would be copied where.
  - A menu always asks, also if there is only one choice, so that a drag by accident copies nothing. If the other field has jobs, it asks what happens to them.
  - A field without jobs to copy can only be dragged in the planning view.
  - A dialog comes next if jobs would be lost, vehicles would have other implements, or something can't be copied. It lists these.
- **Farmyard window:** shows the vehicles parked there and the implements kept there as two grids of cards, each with a picture (decided, 2026-12-28).
  - A vehicle's picture includes what is attached to it. Its card also says what it is doing.
  - Clicking a card selects that vehicle or implement, and a double click opens its window.
  - In the first farmyard, buttons unfold the types of vehicles and implements. Clicking a type adds one to the farm (07, Implements).
- **Vehicle window:** a 3D picture of the vehicle with what is attached now (decided, 2026-12-28).
  - Pointing at an implement, or clicking it, marks it with everything that comes off with it, and names it and its mounting point.
  - The X on the marked implement detaches it where the vehicle stands, instead of what the vehicle has to do or, with Ctrl, before it. The picture shows what is attached now, so the X is hidden while Shift is held.
  - Below that are what it does now, its grain, and a short list of what comes next. A button opens the planning view for it.
- **Hovering:** what a click would be on is outlined on the map, and its label is highlighted (decided, 2026-12-28).
  - An attached implement counts as part of its vehicle, and a label as what it is about.
  - What is in a farmyard has no outline, also while something is dragged to its card.
  - The outline is equally wide on screen at any zoom, and never too small to see.
- **Labels:**
  - Vehicles have a small one with their picture, including what is attached, their number, and an icon for what they are doing (decided, 2026-12-31). Those that wait in line to unload have one too (07, Unloading in turn).
    - The icon is amber for work and grey for a wait that ends by itself. It is a warning sign in the alert colour if the player has to do something.
    - The label of a hovered or selected vehicle also has its name, what it is doing in words and, while it works, when it is done. A hovered one covers other labels instead of pushing them away.
    - Close up, where the vehicle is larger on screen than its picture, the label has no picture.
  - Implements left on fields have a smaller one with only their picture. Their name is there while they are hovered or selected, and instead of the picture close up.
  - **Labels of machines move calmly** (decided, 2026-12-31): they follow the machine's position averaged over a short real time, which is longer at high game speeds and during a skip. Then, a label stays over the area being worked instead of jumping along with the vehicle.
    - The line goes to the machine itself, and fades out when that is too fast on screen to follow.
    - A label glides to another place around its machine, and fades when the machine leaves or enters a farmyard.
  - A farmyard has one with its name and how many vehicles are parked there. What is parked has none.
  - A field has its number in its middle, right on the map without a box (decided, 2026-12-29).
    - A ring around the number shows how far a job in progress is. It fills clockwise from the bottom. Each job in progress has its own ring, the first one innermost.
    - The ring and number of a job with nobody on it are in the alert colour.
    - A blue "+2" beside the number means that two more jobs are queued and haven't started.
    - Zoomed out, only fields with jobs in progress have a label.
    - Close up, only jobs with nobody on them are shown.
    - The label of the field in the middle of the view stays in view.
    - Labels of fields without jobs in progress give way to all others.
- **Main menu** (2026-12-30): continue the latest save, start a farm on one of the player's maps, or open or delete a save. A map that can't be played is listed with the reason.
- **Game menu** (2026-12-30): "Menu" in the bottom panel, or Esc when no window is open. It pauses the game, and has Save, Save as, Main menu and Quit.
  - The first save asks for a name. Later ones go to the same save (13).
  - Leaving the farm, or closing the game's window, asks first if something isn't saved, and says since when.
  - A farm opened from a save starts paused, with its farmyard in view.
- **Vehicle menu** (decided, 2026-12-28): right-clicking a vehicle on the map, its label, its card in a farmyard or its row in the timeline opens a menu of orders. The keys held while choosing say where they go. In the planning view, they go where the player clicked (Giving orders).
  - Go to farmyard, empty there, detach everything there, or wait for a full trailer.
  - **Free up** clears the queue, empties the vehicle, detaches everything in the farmyard and leaves the vehicle parked there.
  - Clear the queue, or continue work anyway when the implements have changed.
  - What takes away field work, a support job or more than one step asks first and lists what will be lost.
- Frame and simulation timing is always shown during development.
- Things without a simulation behind them (soil, weather) are left out rather than shown empty.

### Giving orders (decided, 2026-12-28)

- **Every vehicle has one queue,** and the player always says where in it an order goes (07, Queue and jobs). On the map, in windows and in menus, the keys say it. The planning view shows the places themselves, so the keys don't matter there.

  | | Keys | Colour | Icon |
  |---|---|---|---|
  | Replace: at once, instead of everything else | None | Amber | Play |
  | First: at once, then the rest | Ctrl | Amber | Play in front of a bar |
  | Last: after everything else | Shift | Blue | Play behind a bar |
  | Planned: where it is put in the planning view | | Blue, dashed | Clock |

  - Menus, the tag beside the cursor and the target while dragging show this, and follow the keys.
  - Menus offer what the vehicle can do at that place in its queue, with the implements it has by then. The choices change with the keys while a menu is open. If there is nothing to do with the keys held, it says so.
- **Menus of orders** (decided, 2026-12-30) open around the pointer, and the middle shows when the order takes effect.
  - **Around the middle** is everything that isn't about a job the field has. The same option is always in the same direction, so that it can be learned. Close to the middle, the direction of the pointer is enough to choose. What takes something away has the alert colour.
  - **Beside it, a grid** has what can be done about the jobs of a field: a column for each job, in the field's order, and a row each for joining it, following it, starting after it, supporting it and waiting for it (07, Joining or a new job). A field without jobs has no grid, but an option around the middle for a new job.
  - Rows the vehicle can do nothing in are left out. The picture on a single button that can't be chosen is dimmed.
  - The picture on each button shows its result: the job there is in grey, and what the order adds in the order's colour.
  - The buttons are small and close together, straight on the map. Rows and columns have no names: the pictures say what the buttons do, and the timeline which job they are about.
  - **Above the columns, the jobs are a timeline:** one that waits starts where the one before ends, and one that follows overlaps it. It shows their order, not how long they take. With the pointer on a button, it shows the new job in its place, or marks the job it is about: all of it to join, its lower edge to support, its end to wait for.
  - Only while the pointer is on an option, a line below says what its button doesn't say itself, or why it can't be chosen.
  - A click in the middle or outside closes the menu. So do a right click and Esc.
  - The planning view has a blue top edge. Its button is blue while it is open.
- **Several orders with Ctrl** follow each other until it is let go: the first starts at once, and each goes right behind the one before. Each vehicle has its own row of them.
- **Asking first:** an order that would replace field work, a support job or more than one step asks, and lists what will be lost. A single errand is replaced without asking.
  - Enter replaces, Ctrl+Enter does the order first, Shift+Enter does it last, and Esc cancels. What isn't possible can't be chosen.
  - Taking an implement from a vehicle that has work for it asks too, and lists the work that has to wait. One dialog covers both.
- **The world and the windows are about now.** They show the current state.
  - Vehicles and implements are dragged from the map, a label, a farmyard card or the picture in a vehicle's window. Vehicles also from their name in the timeline.
  - **A vehicle to a field:** work there, support a harvest, wait for a job, or drive to the spot. **To a farmyard:** drive there or empty there.
  - **An implement to a vehicle, or a vehicle to an implement,** attaches it. If another vehicle has it, that one detaches it on the spot first, unless the order is for later (07, Implements).
  - **An attached implement to a field** is left at that spot, and to a farmyard it is detached there. With Shift, that needs the vehicle to still have it at the end of its queue.
  - **Right-clicking** a field, a farmyard or an implement on the map does the same as dragging the selected vehicle there, with the same keys (decided, 2026-12-29). In the planning view, the order goes to the end of its queue.
  - What it is over is marked if something can be done there. If there is only one thing to do, it is done at once, apart from copying jobs. Otherwise a menu asks.
  - Ctrl and Shift keep the machine in hand for the next place. Esc puts it back.
  - If something else would stay attached, the vehicle can also detach everything in the farmyard before it attaches the implement.
  - A drag that starts on a machine wins over the round window that shows the real ground.
- **The planning view is about later.** It is the timeline made larger, over the lower part of the screen, and it edits the queues. Changes apply at once.
  - It can be scrolled ahead as far as the forecast looks, and zoomed.
  - Every vehicle has two lanes: its work, and below it the implements it has at each time, as blocks. Attaching and detaching are short entries in the work lane.
  - Clicking a step selects it. A panel shows the vehicle after that step: a picture with its implements, its grain and where it is. Without a selected step, that is the end of its queue.
  - The panel also has the whole queue, with buttons to move and remove steps and to switch implements off for one, and buttons to attach, detach, drive, empty or wait for a full trailer. What they add goes right after the selected step, or at the end of the queue.
  - Right-clicking a step selects it and opens a menu: go to the farmyard, empty or detach everything there, right after that step, or remove the step. Elsewhere in the row, what the menu adds goes at the end of the queue. The whole queue can be cleared there too.
  - Something dropped on a vehicle's name goes to the end of its queue. So does what a vehicle is to do where it is dragged by its name.
  - A step is dragged along its row to reorder it, or to another row to give it to that vehicle.
  - Dropping a step well after everything else in the row adds a wait until then, on a quarter of an hour.
  - A field dragged from the map into a row opens a menu with what the vehicle can do there. Driving to or leaving an implement at a spot means where the field was picked up. An implement dragged into a row is attached there.
  - Holding Ctrl while choosing to work on, support or wait for a job there keeps that job in hand. While Ctrl is held, every click on another vehicle's row gives that vehicle the same: at the end of its queue on its name, otherwise at that time. A new job is joined. Vehicles that can't do it, or have it in their queue already, aren't marked. Letting go of Ctrl or pressing Esc ends it.
  - Every step can be moved, also the one under way, which is broken off if another comes before it.

## Camera and level of detail

- The camera has slight perspective. It pans, zooms, turns and tilts (decided, 2027-01-01).
  - Dragging with the middle mouse button turns it all the way round and tilts it, around the ground in the middle of the view.
  - It tilts from 15° to 85° downward, so the horizon never shows. It looks down more steeply by itself where a hill would hide what it looks at.
  - Backspace turns it back to the direction a farm opens in.
- The closest zoom shows 50 m from top to bottom: about 20 screen pixels for 1 m in a window 1080 pixels high.
- Standing crops are drawn as plants, one per map pixel: two upright pictures that cross, each plant turned and shaped a little differently. Further from the camera there are fewer and wider plants. Then they sink into the ground, whose colour shows the crop (decided, 2027-01-01).
- Grass is drawn the same way on unfarmed ground, but only closer to the camera. It is kept off roads, water, farmyards and buildings (decided, 2027-01-01).
- Trees and hedges are covered in small pictures of leafy twigs around a darker core. Further from the camera the twigs draw back into the core, and far away each tree is a single simple shape. A hedge is one uneven row along its boundary (decided, 2027-01-01).

The player moves around a large map while the simulation keeps running underneath. The renderer asks "what part of the world is visible?" and draws only that part.

Detail can change with zoom level:

| Zoom | Shows |
|---|---|
| Far | Simple field colours and boundaries |
| Medium | Crop and field information |
| Close | Detailed terrain, machinery, field work |

Level of detail is a rendering choice only. The simulation keeps full per-pixel state whatever the zoom.
