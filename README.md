# Dead Quiet

> *Every step is a sound. Every sound can get you killed.*

![Dead Quiet cover](Docs/images/cover_1260x1000.png)

**[▶ Play on itch.io](https://arinavividev.itch.io/dead-quiet)** · Top-down stealth survival · Unity 2D (URP) · Windows · 10–15 min

Dead Quiet is a short, single-player stealth game made as a portfolio piece. The city is overrun, your van is falling apart, and the dead hear everything. Scavenge hand-built buildings, repair your van part by part and break out through the Highway 66 blockpost.

## The idea

**Sound is the core mechanic.** Every footstep, door, shot and trap creates a visible noise wave with a radius. If it reaches a zombie, it investigates. You see your own noise spread across the map and use it: throw a bottle to pull a patrol away, trigger a trap on purpose, or stay crouched and silent.

## Gameplay loop

1. **Van (home base).** Walk around your van: stash loot, craft supplies, sleep, check the repair board.
2. **Map.** Sit in the driver's seat and pick a building. Navigation is broken, so the map only shows what you have already explored.
3. **Raid.** Sneak through a hand-built building, find the target item, avoid or exploit traps, get back out alive.
4. **Repair.** Install parts at the repair stand. A progress bar shows the van's condition and what is still missing and why.
5. **Finale.** With all four systems repaired, drive to the Highway 66 blockpost and escape.

## Features

- Noise-driven stealth: visible sound waves, hearing and vision-based enemy AI
- A walkable van hub with storage, crafting, repair stand, bed and map
- A map that grows: every cleared building reveals more of the city
- Five hand-crafted locations with different layouts and traps: Gas Station, Supermarket, Apartment Block, Auto Service, Hospital
- Final blockpost level and an ending cutscene
- Traps that hurt enemies as well as you
- Adaptive music (calm and tension layers), surface-based footsteps, pooled visual effects
- Daily Supplies: a local login reward calendar (no servers)

## Controls

| Action | Key |
| --- | --- |
| Move | WASD |
| Sprint (loud) | Shift |
| Crouch (quiet) | Ctrl |
| Interact / pick up | E |
| Attack / shoot | Left mouse button |
| Flashlight | F |
| Inventory | E |
| Zoom (raids) | Mouse wheel |
| Pause | Esc |

## Technical highlights

What I built and designed, in short:

- **Sound system.** Actions emit `SoundWave` events with a radius defined in data. Enemies hear waves by distance, and the same waves are drawn as rings for the player.
- **Enemy AI.** Finite state machine (Idle/Patrol, Suspicious, Alert/Chase, Search) driven by vision cone and hearing. Patrol routes are authored per level.
- **Vision.** Cone of view with fog of war; the flashlight extends sight but gives you away.
- **Inventory and storage.** Slot-based, 2x2 key items, carry penalty, atomic transfers between backpack and van storage, save/load.
- **Repair and progression.** Four systems with requirements, "what for" and "where to find" hints, per-system progress, visible changes on the van.
- **Map and fuel.** Visibility levels tied to cleared buildings, fuel cost per trip, paper-map UI with reveal animations.
- **Level design.** Five hand-built buildings. Difficulty scales through a data asset (area, enemy count, enemy multipliers, traps, locks, routes). Multi-floor buildings use per-zone camera bounds.
- **Traps.** Data-driven prefabs (noise, damage, disarm rules) that can be used against enemies.
- **Data-driven design.** Noise radii, enemy stats, items, recipes, traps, audio events, camera and UI settings all live in ScriptableObjects, not in code.
- **VFX.** Pooled effects manager with caps and quality presets.
- **Audio.** Event library, mixer groups, layered adaptive music, surface-aware footsteps.
- **UI.** TextMeshPro, one theme asset, responsive for 16:9, 16:10 and 21:9.
- **Animation.** Frame-by-frame clips built with editor scripts and normalized sprite canvases.
- **Tooling and QA.** Editor audits (missing references, placeholders, non-English text), audio test window, dev shortcuts stripped from release builds. See [`Docs/QA_Report.md`](Docs/QA_Report.md).

Full design details: [`Docs/DESIGN_DOCUMENT.md`](Docs/DESIGN_DOCUMENT.md).

## Scope decisions

The original design had nine locations and a driving mini-game. For a 10–15 minute portfolio demo I cut it to five buildings plus the finale and moved the road mini-game to the "ideas" list. All parts needed for the full repair arc are still obtainable in the remaining buildings.

## Running the project

- Unity version: 6.3 LTS, 2D (URP) template
- Open the project, load the main menu scene, press Play. Or download the Windows build from itch.io.
- Debug shortcuts (F9/F10/F11) exist only in the Editor and development builds.

## Use of AI

I designed the game, wrote the design documents, specified every system, directed the tools, reviewed and tested the results and integrated everything.

- **Code:** implemented by an AI coding agent from my written specifications; I reviewed, tested and iterated.
- **Art:** sprites and illustrations were generated with Gemini, then cut, cleaned and set up by me.
- **Audio:** sound effects and music were generated procedurally with scripts.
- **Animation:** frame-by-frame animations were provided by me and wired up in Unity.

## Ideas for next steps

- Driving mini-game between map and raid (designed, not shipped)
- Post-processing and normal-mapped lighting pass
- More buildings and enemy types
- Gamepad support, difficulty options, localization

## Credits

- Design, level design, UI, production: Arina ViviDev
- Font: Pixelify_Sans , SIL Open Font License
- Made with Unity

Contact: arina8c4@gmail.com
