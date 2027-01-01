# Vehicles and Jobs

How the player gets field work done: vehicles, implements, jobs and the timeline. Queues, driving, shared jobs, copying jobs, following, waits, trailers, support jobs, blocking and the forecast are built. For now:

- Vehicles drive to the first farmyard only, and all implements are kept there.
- Waits are for a job or a full trailer, without a time limit. A wait until a time comes only from leaving a gap in the planning view (02, Giving orders).
- Headers can't be moved on trailers.
- Every pixel of ripe crop gives the same amount of grain, set in the prototype's config.
- Each implement works certain ground covers, listed in the prototype's config.

## Principles (decided, 2026-12-27)

- **The player plans and dispatches every job.** This is the core of what the player does. Automation may come later if it's needed.
- **There are no drivers.** Nobody has to be hired, assigned or rested.
- **Implements are separate from tractors.** While attached, an implement counts as part of its tractor, both on the map and in the timeline.
- **Vehicles do exactly what the player says, within reason.** A tractor never fetches or swaps an implement on its own, and never takes one from another vehicle unless the player orders just that (Implements). Having the right one for each job is up to the player.
- **Attaching and detaching** take a fixed time, in the farmyard and on a field alike. It belongs to the implement and is set in the config: 30 seconds for a trailer, 5 minutes for anything else (decided, 2026-12-28). Driving to the implement comes on top.
- **Self-propelled machines,** such as combines, are the same kind of vehicle and are planned the same way.
- **The timeline is a forecast,** not a guarantee. What actually happens is still deterministic.
- **Waiting is an entry in the timeline,** like any other work. Pauses in the middle of a job belong to the job's entry (Forecast; decided, 2027-01-01).
- **Field-level conditions,** such as "dry enough", are met when a certain share of the field's area meets them.

## Farmyards (decided, 2026-12-28)

- **Nothing has a parking spot.** Vehicles arrive at the farmyard's road node and leave from it, and don't get in each other's way there, except when they unload (Unloading in turn).
- **A vehicle is parked** when it stands on a road inside the farmyard's outline (02, Access), whether it has nothing to do, waits or changes implements. While it empties its grain or waits for that on the road, it isn't parked and stays on the map (decided, 2026-12-29).
- What is parked isn't on the map. The player finds it in the farmyard's window (02, Interface).

### Unloading in turn (decided, 2026-12-29)

Vehicles take turns at the bin site and wait in line on the road. This concerns only those that come to unload. All others drive past the line and are never held up by it.

- **One vehicle unloads at a time.** The config sets how many. With more than one, they stand in the same spot, as the bin site has only one.
- A turn lasts until the vehicle's tank and all its trailers are empty.
- **Turns go by the order in which vehicles come to the line.** Ties go by vehicle number.
- **Each takes up a fixed length of road** (20 m, set in the config), whatever its length.
- **Roads that meet only in the farmyard have a line each.** Where roads meet before it, those that came first stand on the shared stretch. The others leave room for them where the roads meet.
- **A vehicle gets its place before it reaches the line,** early enough that everybody who is on the way fits behind each other. It never backs up. If it sets off closer than its place, it stays where it is until its turn is near enough.
- When a turn is over, all those behind move up at the same time.
- **If the line reaches back past where a vehicle comes onto the road,** it waits at that entrance and keeps its turn. It never waits on a field. At the entrance it can stand in the same spot as others.
- **A vehicle that is in the farmyard already** waits there, parked, until it is its turn.
- A vehicle loses its turn when unloading is no longer its first step.

## Implements (decided, 2026-12-27)

- **The player chooses which implement a tractor attaches.** If another vehicle has it or is just attaching it, the tractor waits in the farmyard until it is free.
- **Taking an implement from another vehicle** (decided, 2026-12-28): an order to attach it at once has the vehicle that has it detach it on the spot, before anything else it has to do. It keeps the rest of its queue, and work that needs the implement waits.
  - It is refused while that vehicle is on a road.
  - Attaching that comes later in the queue never takes an implement.
- **Swapping:** if something is on the mounting point already, it comes off, as long as the tractor is in the farmyard. So does anything attached to it. The whole swap is one step and takes as long as attaching.
- **Breaking off:** if the step is removed or no longer first before the time is up, nothing has changed.
- **On a field,** the mounting point has to be free; otherwise the tractor waits and the timeline shows a warning.
- **Any implement can be left on a field,** at a spot the player chooses or where the vehicle is. What is attached to it comes off with it and stands at the same spot; each can be fetched by itself (decided, 2026-12-28).
- **Detaching on the spot:** in the farmyard the implement is kept there, and on a field it stays there. It can't be done on a road: the order is refused, and a vehicle that gets to such a step on a road waits with a warning (decided, 2026-12-28).
- **Types:** the config lists the types of vehicles and implements. The farm can have any number of each, numbered by type: Tractor 1, Tractor 2.
- **Adding** (decided, 2026-12-28): the player can add vehicles and implements at any time. They appear in the first farmyard, a combine without a header. For now they cost nothing.
- **Kinds are broad,** such as tillage, seeding and harvesting. Tractors with different tillage implements can work on the same job, and the game doesn't mind.
- **Combines** attach and detach their headers like any other implement. A header can also be moved on a trailer, towed by the combine or by a tractor.
- **Every attached implement works** unless the player switches it off for a step, for example to harrow without seeding.

Several implements on one vehicle:

- **Mounting points:** places to attach implements: a front three-point linkage, a rear three-point linkage, a hitch or a header mount. Each vehicle's config says which it has, and each implement's which it fits. The player chooses if several are possible. For now all of a vehicle's mounting points can be used at once, also the rear three-point linkage and the hitch.
- **Stacking:** some implements have a mounting point of their own, such as a power harrow that carries a seeder. This depends on the implement.
- **Order:** the implements' effects are applied in their physical order on the vehicle, from front to back.
- **Different widths:** strips are as wide as the narrowest implement that is working, so no ground is missed. The slowest one sets the speed. Each also has a slowest speed it can work at, and the highest of those counts, but never more than the working speed.

## Working together (decided, 2026-12-27)

All of these must be possible, in any combination:

1. **Shared job:** several vehicles with similar implements work on the same job.
2. **Following:** vehicles on different jobs work the same field one after another. The later job may only claim ground the earlier one has finished.
3. **Waiting for completion:** a vehicle waits, as an entry in its timeline, until another job is completely finished before it starts in the same field.

For example, two cultivators share a job, a drill follows them, and a roller waits until the drill is done.

## Queue and jobs (decided, 2026-12-27)

- **Each vehicle owns an ordered queue of steps.** The queue is its row in the timeline.
- **Where an order goes** (decided, 2026-12-28): the player chooses every time. Once it is in the queue, a step is like any other, however it was given.
  - **Replace:** at once, instead of everything in the queue.
  - **First:** at once, in front of the rest. What is under way is broken off and taken up again later. The rest of the strip goes back to the job.
  - **Last:** after everything else.
  - **Planned:** at any place in the queue, in the planning view.
- **An order can have several steps,** such as detaching everything. Either all of them are added or none, and a refused order changes nothing.
- **Work doesn't start with the wrong implements** (decided, 2026-12-28), if they were changed by an order that came first or by another vehicle that took one.
  - It counts what the vehicle would have worked with otherwise. If the working implements differ, the vehicle waits off the field, and the timeline shows a warning.
  - It goes on once they match, for example because the right one is back or the wrong one is switched off for the step, or when the player tells it to go on anyway.
  - Work behind a change of implements that the player adds, moves or removes in the planning view isn't checked.
- **A job is one pass over a whole field,** done with whatever the vehicle has attached. It asks for no kind of implement. The queue shows what will be used, worked out from the steps before it.
- **A job belongs to a field.** It holds its settings (such as working depth) and the ground that is left. A work step is one vehicle's part in a job.
- **The job outlives its vehicles.** If a vehicle breaks down or is sent elsewhere, the remaining ground stays in the job.

| Step | Ends when |
|---|---|
| Work | No ground is left to claim. What other vehicles have claimed is theirs to finish |
| Attach implement | The vehicle has reached the implement, in the farmyard or on a field, it is free, and it is attached |
| Detach implement | The implement is off, in the farmyard |
| Detach on the spot | The implement is off, where the vehicle stands |
| Leave implement | The implement is off, at the chosen spot on a field |
| Drive to spot | The vehicle has reached the chosen spot on a field |
| Wait | Its condition is met |
| Support | The harvest it serves is done and all grain it has collected is at the bin site |
| Empty at farmyard | All grain on the vehicle and its trailers is at the bin site. Done at once if there is none |
| Drive to farmyard | The vehicle arrives |

A trailer is collected by attaching it and then emptying at the farmyard.

- **Likely mistakes,** such as cultivating a standing crop, get a warning when the work is queued and in the timeline. The vehicle still does it.
- **Work that can't be done,** such as harvesting a crop that isn't ripe: the vehicle waits until it can, and the player is warned. It checks all the ground it may claim before it starts, and each strip after that. If it can't work a strip, it leaves the field and waits.
- **Joining or a new job:** when the field already has jobs, the player chooses one of them every time (02, Giving orders):
  - join that job
  - add a new job that starts right away on ground that job has finished, and follows it
  - add a new job that waits until that job is done
- **A new job goes right behind the chosen one** (decided, 2026-12-30). Jobs that were behind that one come after the new job. They still follow or wait, now for the new job. A job that has started can't get a new one in front of it.
- **Order:** jobs on a field run one after the other. The player can reorder those that haven't started, and remove any of them. Whether a job follows or waits stays as chosen, and counts for whichever job is before it then.
- **A job nobody has started** disappears with the last step for it.
- **Finished early:** if all of the ground is done or claimed before a vehicle arrives, the vehicle goes on to its next step.
- **Nobody left:** if ground is given back and no vehicle has the job in its queue any more, the player is alerted. The ground stays in the job.
- **Driving is worked out:** the player queues the work, and the driving it needs follows from the queue. Attaching and detaching are steps of their own that the player queues.
- **Shared implements:** if two vehicles are to attach the same implement at overlapping times, the later one waits. The timeline shows it while planning.
- **Quick to use:** dragging fields from the map into a vehicle's row in the planning view fills its queue.
- **Work can be queued before the field is ready.** The vehicle waits for it at the entrance. Work that the forecast never sees becoming ready is marked.
- **Changing the queue:** steps can be moved and removed. If the first step is no longer first, the vehicle breaks it off where it is and turns to the new one.
- **Giving a step to another vehicle** (decided, 2026-12-28): it leaves one queue and enters the other's. Work stays on the same job, with nothing switched off. It is refused if the other vehicle couldn't be given such a step.

### Copying jobs (decided, 2026-12-30)

The player can copy all jobs of a field to another field, with the vehicles on them.

- **Each job becomes a new one** over the whole of the other field, however much of it is done. They keep their order, and each still follows or waits for the one before. Jobs that nobody has in the queue aren't copied.
- **Each vehicle gets the same steps** at the end of its queue: work with the same implements switched off, support, and waits for these jobs.
- **Nothing else is copied:** no attaching or detaching, emptying, driving, or waits for a time or a full trailer. The player is told about steps that belong to a spot on the field.
- **If the other field has jobs,** the player chooses:
  - the first copied job follows the last one there
  - it waits until those are done
  - they are all removed first, also those under way
- **Vehicles work with what they have by then.** Before copying, the game lists the work that would be done with other implements, and the support without a trailer.
- **Long waits are up to the player.** Vehicles whose queues end at different times can end up waiting for each other, which holds up nothing that was queued before. The game names the longest wait in the copied work if it is long (30 minutes, set in the config).
- Either everything is copied or nothing.

### Claiming ground

- **Paths are simple:** all work goes back and forth in parallel strips. Headlands aren't worked separately.
- **Turning presses the soil.** Vehicles turn at the ends of their strips, and that traffic compacts the ground there like any other (09, §3.3).
- **A vehicle claims its first strip when it reaches the field,** not when it sets off.
- **A vehicle claims one strip at a time,** as wide as its own implement, next to the last one claimed. When it finishes, it claims the next. Vehicles can join and leave at any time, and different widths and speeds even out.
- It starts at the end of the strip that is nearer to it.
- All vehicles in a job work in the same direction, which belongs to the job.
- The last strip is worked even if less than a full width is left. Only the ground that is left is affected.
- If a vehicle leaves in the middle of a strip, the rest of the strip goes back to the job and is claimed before new ground. If a narrower vehicle claims it, what is too wide stays in the job.
- Claims happen at simulation events in a fixed order, so the result is deterministic.

### Blocking

Anything standing still on a field blocks work. Anything driving through doesn't.

- **A working vehicle has a width:** the working width of its implement. It can't work through something standing in its strip.
- **What stands is a single point.** It blocks every strip that the point lies in, for everybody else.
- **A claimed strip belongs to one vehicle,** across all jobs on the field, until it is finished or given back. Working vehicles therefore never meet.
- **What blocks:** parked trailers and other implements, and any vehicle standing on the field, whether it is waiting, paused, emptying or being filled.
- An implement that is being attached blocks until that is done.
- **What doesn't:** vehicles driving without working, and anything standing on a road, at an entrance or in a farmyard.
- **A blocked vehicle** works up to the obstacle and stops. It keeps its strip and carries on by itself when the obstacle is gone. Other vehicles on the job continue with their own strips.
- **Something that stops in a strip being worked** changes the working vehicle's plan, not the other way round. The stopping point is then known in advance.
- **When it is checked:** when something stops or leaves, and when a strip is claimed.
- **Alert:** the player is alerted when a vehicle is blocked and the obstacle has no known time to leave, or won't leave for more than a few in-game minutes (set in the config). Shorter stops are left alone.
- The game warns while planning if a job would be blocked, for example by a trailer standing in uncut crop whose tractor waits for that harvest to finish.

### Where vehicles stand

- A vehicle that is waiting or has nothing left to do drives off the field and stands at the entrance. It doesn't drive home unless the player tells it to. Support vehicles wait elsewhere (Support jobs), and so do those that are to unload (Unloading in turn).
- Where the player has sent it to a spot on a field, it stays, also while it waits or has nothing left to do. It drives off with its next step that takes it elsewhere.
- Otherwise it stands on the field only when its work is paused or blocked, it is emptying, it is following and has to wait for ground, or it supports a job.

### Following

- A following job works in the same direction as the earlier one, and from the same side.
- **A vehicle claims a strip as soon as the job before has finished all ground up to the strip's far side.** It keeps no further distance, except behind a supported harvest. Another vehicle's strip counts as finished when that vehicle is at its end.
- **Behind a supported harvest** (decided, 2026-12-28), it stays 4 of the combines' passes back (set in the config), so that support vehicles can wait on ground it hasn't worked.
  - The widest combine with the job in its queue sets the width of a pass.
  - The gap is there while a tractor with a trailer is on its support step, and closes when the harvest is done.
  - Only the job right behind the harvest leaves it. If support starts later, that job waits until the gap has opened.
- Only the job right before counts. It has claimed nothing that the ones before it haven't finished.
- Ground is claimed in the usual order. If nobody finishes ground in the earlier job, the following one waits for it.
- Before its first strip, a vehicle waits at the entrance. Between strips, it waits on the field, at the end of its last strip.
- It slows down rather than stopping. When it claims a strip, it sets its speed so that the ground it needs next will be finished in time.
- It stops only if it would have to go slower than its implement allows. Then it works at that slowest speed and stops at the end of the strip.
- When the ground will be finished is an estimate: the vehicles in the job before go on as they do now. It only sets the speed. If it is wrong, for example because a vehicle leaves, the following one stops and waits.

### Emptying combines

- A combine empties into a trailer: one that a support job brings to it, or one that stands on the field, with or without a tractor. A tractor's trailer counts only where the player has sent the tractor.
- **A trailer serves one job at a time.** All combines on that job can empty into it at once.
- **Grain is counted by mass,** in whole grams. A crop's density gives the volume. A tank has a limit for each and is full at whichever comes first.
- Only ripe crop that is harvested gives grain. A crop that is destroyed gives none.
- **The bin site** is part of the farmyard and has no limit. For now it is the first farmyard's. Vehicles take turns there (Farmyards, Unloading in turn).
- A combine stops after the last piece of its strip whose grain still fits (03, Interrupting events), and keeps the strip.
- When its tank is full, it drives to a trailer that stands on the field if one has room, empties beside it, and then goes on where it stopped. If the trailer fills up or leaves first, the combine tries the next.
- With no trailer to empty into, it pauses its work until there is one, and the player is alerted.
- A combine never drives to a bin site by itself.
- **A combine that finishes its work with grain in its tank** empties into a trailer on the field if one has room. Otherwise it takes the grain along. The timeline shows how much, and the player is alerted unless emptying is its next step.
- **A trailer is an implement.** Leaving one on a field, and collecting it and emptying it at a bin site, are steps in a tractor's queue. One tractor can keep several trailers moving. A trailer can't be attached while a combine empties into it, and no combine empties into one that is being attached.
- The player chooses where a trailer is left: anywhere on the field.
- If several trailers on the field have room, the combine uses the nearest by driving distance. Ties are broken in a fixed order.

### Support jobs

- **Support is a step** that serves one job: "tend the combines in field A, empty at the bin site when full". It claims no ground and is for tractors with a trailer. Several tractors can support the same job.
- It ends when no combine is to work on the job any more and the last grain has been collected and is at the bin site.
- **Setting off:** the tractor sets off so that it arrives when the combine is full. That is known once the combine claims the strip where it will be, so the tractor can still come a little late.
- **Waiting after emptying** (decided, 2026-12-28): the tractor stays where it emptied the combine, so it doesn't drive back and forth.
  - It leaves only when a vehicle has claimed the ground it stands on and still has to work it, or when the job behind has worked it already.
  - Then it moves to the combines' newest finished pass, as near as possible and apart from others. It never waits on ground that the job behind has worked.
- **Waiting after the farmyard** (decided, 2026-12-28): it drives straight to such a finished pass, so that it is near when the combine calls.
- **Waiting before the first call** (decided, 2026-12-28): it takes the first of these that is possible, on the way in from the farmyard to where the harvest is:
  1. At the entrance, if the way in comes straight from a road.
  2. In the field before, at the edge where the way crosses over, if that field has no jobs.
  3. On harvested ground that nobody has claimed.
  4. Where the way in leaves the road.
- **Where the harvest is:** its next pass to be finished and the finished ones right behind it, as many as the gap (Following). Before it starts, that is where its first strip will be.
- Whenever a tractor finds no harvested ground to wait on, it goes to one of these places.
- **On the way to where it waits,** a tractor counts as free. It turns to a combine at once if it would have to set off to it before it gets there, so it can be a little early.
- **Order:** the combine that is full first is served first, by the free tractor that gets there soonest. Ties go by vehicle number.
- **Where it stands:** beside the combine on finished ground, facing the same way. If there is none, it comes once the combine has stopped and stands behind it in its strip, or where the combine is if the strip starts there. It isn't in that combine's way until it has taken the grain.
- **Emptying** ends when the trailer is full or the tank is empty. The combine then goes on if it has room.
- **A trailer counts as full** a little before its limit (set in the config), so no combine stops for the last few kilograms.
- A tractor with a full trailer empties it at the bin site and comes back while the job goes on. If it has to wait in line there, it comes back later.
- What is left in a combine's tank at the end of its work isn't foreseen. The tractor sets off when the combine has finished.
- **A combine on a supported job waits for a tractor** and the player isn't alerted. If a trailer with room stands on the field, it uses that instead, unless a tractor is on its way already.
- In the field, support vehicles avoid standing crop much more strongly than others do. They cross it only when there is hardly any other way.

### Driving (decided, 2026-12-27)

- **Vehicles prefer roads.** A route's cost is its driving time, and time on a field counts several times over. Vehicles are also slower on fields than on roads.
- **Crossing a field isn't forbidden.** It happens when the way by road is much longer, for example to a field right behind another one.
- **On the field it is already on, a vehicle stays there** (decided, 2026-12-29). It doesn't cut over a neighbouring field, and takes the road only when that is faster and ruins no more crop.
  - It also leaves the field when there is no way within it, or when that way goes through a good stretch of standing crop that another way spares.
- **When crossing, vehicles keep to the headland.** Driving further inside costs more again.
- **What is on the ground counts too** (decided, 2026-12-29). Each ground cover has a weight in the config, whoever left it. Stubble and drilled ground cost the least.
  - **Cultivated ground costs more,** so that vehicles don't press soil that has just been loosened. A cultivated headland costs as much as the inside of a stubble field, so a vehicle on the stubble stays there.
  - **Standing crops cost the most.** Vehicles drive through one only when there is hardly any other way. The wheels destroy the crop they run over.
  - The weights stand in for the state of the soil until there is a soil model.
- Vehicles never cross a boundary or an island. They go between roads and fields only where there is access (02, Access).
- Speed is constant on each surface. The weights, the headland's width and the speeds are placeholders to tune.

### Waiting

- Conditions can be a time, the state of a field, a job being finished, or a trailer being full.
- A waiting vehicle is blocked, even if other work is queued behind the wait.
- It waits off the field, unless the player has sent it to a spot there.
- **A wait for a full trailer** is for a tractor that stands on a field with a trailer attached. It is over when all its trailers are full, or when no combine is to work on that field any more.
- A wait for a job is over when the job is done or removed.
- A wait can have a time limit, and the player is alerted when it runs out.
- Vehicles can end up waiting for each other. The game warns about this while planning, like about any wait the forecast never sees ending.

### Forecast

- The queues and the work under way are simulation state. Future start and finish times are worked out from them and never stored as truth.
- The forecast uses only what the player could know: the weather forecast, not the coming weather, and no breakdowns the simulation has already rolled.
- Making the forecast never changes simulation state. A copy of the simulation is run ahead, so the forecast follows exactly the same rules. It is made again after every change to a queue.
- For every entry it also records what the vehicle has attached and carries and where it is when the entry ends.
- Attaching or detaching in the farmyard is an entry of its own.
- Waiting in line to unload is one entry, with the moving up. On a support step, it is part of that step's entry.
- A support step is one entry in the timeline, from its start to its end.
- **A vehicle's work on a job is one entry** (decided, 2027-01-01), from its first strip there until it has finished its last one and emptied its tank, if it can. The drive to the field and the one away from it are entries of their own.
  - The entry lists its pauses: emptying into a trailer on the field, with the way there and back, waiting for a trailer or for other work, being blocked, and driving to another part of the field.
  - Pauses that were over before the forecast was made aren't listed.
  - A stop that the forecast never sees ending is an entry of its own, with a warning.

## Autonomous vehicles (considered, 2026-12-27)

The vehicles could be autonomous in the game's world. That explains the missing drivers and night work, and sensors would explain how a vehicle knows that a field is dry enough.

## Open

The undecided points are in 06, question 8.
