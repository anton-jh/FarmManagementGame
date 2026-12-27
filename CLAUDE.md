# Farm Management Game conventions

These rules override default behaviour.

## Project

- 3D farming management/tycoon game in C# on Godot, seen from a fixed direction. The farm is a real simulated system: continuous, layered soil state stored per pixel. Game speed ranges from real time up to a maximum of about 1 in-game day per real second, with almost any speed in between. Design for the whole range, not just the maximum.
- Extremely early development: one developer, no release, no users, no saves or maps worth keeping.
- Multiplayer will be important. The networking model is not chosen yet; don't build one without a plan.
- Change save, map and config formats freely until the first release. No migrations, compatibility shims or format version bumps; fix or regenerate local data instead.
  - Saves and maps carry a format version, which stays at 1 until the first release. Refuse a file in another version with a clear message; never load it wrongly.

## Design docs

Start with `docs/00-index.md`, then read only what the task touches.

- Engine, layers, ECS: `docs/01-architecture.md`
- Map, fields, per-pixel state: `docs/02-world-and-map.md`
- Clocks and update frequency: `docs/03-simulation-time.md`
- Soil: `docs/04-soil-model.md` first (guide and known issues), then the relevant sections of `docs/04a-soil-implement-effects-spec.md`
- Vehicles, implements, jobs: `docs/07-vehicles-and-jobs.md`
- Status and phases: `docs/05-roadmap.md`
- Undecided design points: `docs/06-open-questions.md`

Rules:

- When a doc is wrong, contradictory or incomplete, stop and ask. Propose a fix, then change code and doc together once agreed.
- Only items marked Decided are settled. Never settle a Considered or Open item in code without asking.
- Keep `docs/` current: a change to a feature, a decision or the project status updates its page in the same change. Each topic lives in exactly one doc.
- Docs describe the design as it is now, not its history. Exception: log every edit to 04a in the change log at the bottom of `docs/04-soil-model.md`.
- `docs/archive/` is history. The other docs win.
- The numbers in 04a are tuning starting points, not measured values.
- Never present an unverified technical or agronomic claim as fact, in docs, comments or replies. Omit it or label it as inference.

## Priorities

- Correctness and stability > consistency (code and UI/UX) > readability > performance. Correctness and stability carry by far the most weight.
- Exception: in hot paths (per-pixel simulation, implement passes, soil catch-up, map rendering, saving and loading), performance ranks right after correctness and stability. Design these for performance from the start: data layout, allocations, batching.
- Elsewhere, optimise only when a real cost is shown.
- Back performance claims with a measurement.

## Workflow

- Plan every non-trivial task before writing code, and wait for a go-ahead. This applies even when the request reads like a spec or starts with "Plan:".
  - Trivial, unambiguous edits can just be done.
- Write plans as terse bullets, one fact each, grouped under short phase headings. No paragraphs. Open questions go only in a short list at the end.
- Number every question to the user (1., 2., ...), in plans and anywhere else.
- Plans include the refactoring and cleanup the change calls for, even if that grows the change.
- Never add a NuGet package without asking first. Propose it in the plan.
- When unsure mid-task (an ambiguous requirement, or a design choice the plan doesn't cover), stop and ask. Never guess.

## Subagents

- Use subagents for big, self-contained, read-heavy work where only the conclusion matters. Keep work that needs back-and-forth, or context already gathered, in the main session.
- Tell a subagent exactly what to return (terse findings with `file:line` references), not raw file contents.

## Definition of done

- The whole solution builds with zero warnings. Fix existing warnings too.
- Relevant tests pass.
- Visual and UI changes have been seen running. Ask first, then launch the game.
- The full diff has been re-read against this file.

Commands (from the repository root):

- Build: `dotnet build FarmGame.sln`
- Test: `dotnet test FarmGame.sln`
- Run: `godot --path src/FarmGame.Client` after a build; `godot` is the Godot 4.8 .NET executable (README). It opens the placeholder map. Godot starts the last built client, so a failed build runs old code
- Everything in the Godot project is made in code and text files. Never require work in the Godot editor
- Generate the development placeholder map into the user maps folder: `dotnet run --project tools/FarmGame.MapGen -c Release`

## Git

- Commit straight to `main`. Never create a branch unless asked.
- Commit after each task once it meets the definition of done.
- Never push unless explicitly asked.
- Commit messages: imperative subject line, then a few terse bullets. No prose paragraphs.

## Architecture

- The simulation is authoritative. Rendering and UI read its state and never change it directly.
- Simulation code never references Godot, rendering or UI, and runs headless.
- Player actions reach the simulation only as explicit commands, applied at a defined simulation tick. Save, replay, tests and multiplayer can then share one path.
- All spatial state (soil, crop, field work) is per pixel. Never collapse it to a field-level value; derive field figures from the pixels under the mask.
- Never update every pixel on every tick. Each system runs only as often as it needs to.
- Store soil state, not action history. Implements and weather are transfer functions over that state, not assignments.
- Simulation parameters live in data files, not in code. Adding an implement should mean adding data; special-case code is only for behaviour the parameters can't express (04a §4).
- Invariants live in the types that own the state, not in their callers.

## Determinism

The same build, starting state, seed and commands give bit-identical simulation state on every supported machine. The result never depends on frame rate, game speed, thread count, camera or what is visible.

- A day played in real time ends in exactly the same state as the same day at maximum speed. Never use coarser simulation steps at higher speeds.
- A field pass is a path with known timing. The simulation applies its soil effects in a fixed order along the path; the renderer only works out where the vehicle is right now. Never move vehicles by frame time in simulation code.
- Rendering, UI and inspection never trigger a state change. This includes bringing a lazily updated soil cell up to date: only simulation events may do that. A view that needs current values computes them on a copy.
- Simulation code never reads the wall clock. Use the simulation clock.
- Randomness comes only from seeded generators that are part of simulation state, or is derived from stable keys (seed, pixel, tick, purpose). Never use `Random.Shared` or an unseeded `Random`, and never let the draw order depend on threads.
- Never depend on dictionary, hash set or thread completion order. Sort explicitly.
- Parallel work gives the same result for any thread count and chunk processing order: write to separate data, and combine results in a fixed order. Floating-point addition is order-sensitive.
- `Math` and `MathF` functions such as `Exp`, `Pow`, `Log` and `Sin` can give different results on different platforms. In simulation code, go through one shared math module with our own deterministic implementations or lookup tables.
- No hardware-dependent results: no "estimate" intrinsics, no fused multiply-add on only some machines, and no reductions whose order depends on vector width.
- State can be hashed. Tests compare hashes across repeated runs and different thread counts, frame rates and game speeds.

## Correctness and stability

- Conserve what should be conserved. Seeds, residue, nutrients and water only appear or disappear through a named source or sink.
- Simulation values stay finite and within their valid range. Find the cause of a bad value; never hide it with a clamp the model doesn't call for.
- Put the unit in the name (`WorkingDepthCm`, `FuelLitresPerHa`) unless the type or the spec's name makes it obvious.
- Validate at boundaries: config files, saves, map data, network. Bad config fails at load and names the file and value. Trust types and nullable annotations internally.
- Write saves to a temp file, then move them into place. A failed save never damages the previous one.
- Handle a caught failure deliberately or rethrow it, and always log it with enough context to diagnose it. Never catch and silently continue.

## Code rules

### Design

- Get behaviour from structure, not logic: prefer derived state, types and composition over flags and manual refreshes. Look for a single source of truth.
- Use strongly typed IDs. Never pass raw integers or strings around as identifiers.
- Prefer immutable records for config and commands. Hot-path state uses whatever layout performs best, behind a clear API.
- Write readable code, not clever code. Where a hot path must be less readable, say why in a short comment.
- No allocations per pixel, or per frame in steady state.

### Async

- The simulation has no `async` code. Use async only for work such as file and network I/O, and pass `CancellationToken` through.
- No fire-and-forget, `async void`, `.Result` or `.Wait()`.

### Files, comments and line endings

- One main type per file, plus at most a few very small supporting types. Never use `partial` classes to split a large class.
- Group by feature (Soil, Fields, Weather, ...) rather than by kind.
- One responsibility per class.
- Keep comments to a minimum. They describe what the code does now, never its history. Cite the spec section where code implements a formula from it (`// 04a §2.2`).
- Use CRLF on Windows and LF elsewhere, except where `.gitattributes` says otherwise.

### Changing existing code

- Keep a high standard in new code and in old code you touch. Don't assume existing code is good.
- Refactor a system so a new feature fits naturally, rather than adding special cases, flags or parallel code paths.
- Never leave two ways of doing the same thing. When a change introduces a better pattern, migrate every instance of the old one in the same change.
- Remove dead code. If unsure, ask.

## Tests

- New or changed simulation logic ships with tests in the same change. They run headless.
- Test properties as well as examples: conservation, valid ranges, determinism, direction of effect (for example, working wet clay makes its structure worse).
- The scenarios in 04a §8 are the acceptance tests. They must emerge from the model: never script or special-case an outcome to make one pass.
  - Check `docs/04-soil-model.md` before relying on which phase unlocks which scenario; the spec's mapping has known contradictions.
- Changing a tuning value to make a test pass is a design change. Ask first.
- Test rendering and UI code only where it is critical or has a very clear benefit.

## UI/UX

- UI text is English only. No localisation infrastructure.
- Use the same domain terms in UI, code and docs (field, implement, pass, layer, residue, ...).
- Reuse shared styles and controls. No one-off margins, colours or fonts.
- Prefer layout over long sentences: label/value pairs, badges, columns, map overlays.
- Show the player what they could observe or measure, and make causes discoverable. Don't explain hidden mechanics outright (04a, Phase 4).
- Errors say what happened in short, plain words. Never show raw exception text.
- Confirm destructive actions, naming exactly what will be lost.
- Long operations show progress and never freeze the game.
