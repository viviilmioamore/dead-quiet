# Dead Quiet: Design Document (v1.0, shipped scope)

| | |
| --- | --- |
| Genre | Top-down stealth survival |
| Engine | Unity 2D (URP) |
| Platform | Windows |
| Playtime | 10–15 minutes |
| Art style | Low-poly, strictly top-down |
| Scope | Single-player portfolio demo |

## 1. Overview

The city is overrun and the player lives in a battered van. To escape, the player must collect parts from abandoned buildings, repair four systems of the van and break through the Highway 66 blockpost. Every action makes noise, and noise is what gets the player killed.

### Design pillars

1. **Sound is the language of the game.** Every action has a noise radius, the radius is visible, and enemies react to it.
2. **Risk is chosen, not random.** Hand-built levels, readable traps and visible patrols let the player plan.
3. **The van is home.** A walkable, personal base makes progress physical: parts you carry back appear on the vehicle.
4. **Know less, explore more.** The map is only revealed by clearing buildings.

## 2. Core loop

**Macro loop:** stash loot and repair in the van, choose a building on the map, raid it, return, repair, repeat until the van is at 100% and the blockpost opens.

**Micro loop (5–10 min per building):** scout with the vision cone, act quietly or distract, loot, then retreat to the exit when noise escalates.

## 3. Systems

### 3.1 Sound

Each action emits a `SoundWave` with a radius, shown as an expanding ring. Default values (all tunable data assets):

| Action | Radius |
| --- | --- |
| Crouched step | 0 m |
| Walking | 2 m |
| Sprinting | 6 m |
| Broken glass / puddle | 8 m |
| Thrown bottle landing | 10 m |
| Tripwire with cans | 12 m |
| Suppressed shot | 7 m |
| Unsuppressed shot | 18 m |
| Building alarm | 35 m |

Van noises do not emit sound waves, the van is safe.

### 3.2 Enemy AI

Four states: **Idle/Patrol**, **Suspicious** (heard or glimpsed something, goes to check), **Alert/Chase** (sees the player or hears a loud noise, screams and runs), **Search** (lost the player, checks the last known position for a few seconds, then returns). Enemy types differ in health, speed, perception and special behaviour (for example the screamer raises the alarm radius when alerted). Patrols and placements are authored by hand for each level.

### 3.3 Vision

The player sees a cone in front of them, blocked by walls. Everything else is dark. The flashlight extends sight in the dark but turns the player into a beacon: enemies hit by the beam become suspicious at once. Inside the van, vision rules are off.

### 3.4 Inventory and storage

Slot-based backpack with limited capacity. Key parts occupy 2x2 slots, slow the player and prevent sprinting, which makes the trip back to the van tense. Transfers between backpack and van storage move items (nothing is duplicated). Dying loses the loot carried in that raid; stored loot is safe and map progress is kept.

### 3.5 The van (hub)

A walkable cutaway scene with three zones:

- **Cab:** driver's seat with the city map and fuel gauge.
- **Workshop:** repair stand, repair board, workbench, bed.
- **Cargo area:** category shelves, safe, weapon rack, jerrycans.

The van starts battered and gets visibly better with each installed part: new lights, armor plates, window bars, spiked wheels.

### 3.6 Repair and progression

Four systems, each worth 25% of the total condition bar. Each has small parts and one key part.

| System | Small parts | Key part | Where |
| --- | --- | --- | --- |
| Electrics | Wires x2, fuse x1 | High-capacity battery | Supermarket |
| Engine | Spark plugs x2, oil x1 | Turbocharger and engine parts | Auto Service |
| Body and armor | Tin sheets x2, bolts x3 | Hardened steel and welding machine | Hospital (basement workshop) |
| Suspension | Hose x1, belt x1 | Spiked tires | Auto Service |

The **repair board** shows, for each requirement, the item, how many are installed, what it is for, and where to look (a question mark until that building is on the map). The **highway keycard** that opens the finale is the main objective of the Apartment Block.

### 3.7 Map and fuel

The van's navigation is broken, so only part of the city is visible. Clearing a building (secure its main objective and return alive) increases the visibility level and reveals more of the map. Reaching the Apartment Block roof reveals additional buildings early. Each trip costs fuel; the finale needs one more jerrycan.

| Visibility level | Buildings known |
| --- | --- |
| 0 (start) | Gas Station, Supermarket |
| 1 | Apartment Block, Auto Service |
| 2 | Hospital |
| 3 | Highway 66 Blockpost (needs 100% repair, keycard, fuel) |

### 3.8 Traps

Traps are readable and reusable: tripwires (cans), broken glass, oil, falling shelves, collapsing steps, lifts and vehicles, alarms on doors, electric locks, closing doors. Many can be turned against enemies, for example dropping a shelf or a car on a patrol. Noise, damage and disarm rules are data.

## 4. Levels

Every level is hand-built, fully dressed and has its own layout, enemies, traps and mood. Difficulty grows with a shared data asset (area, enemy count, enemy multipliers, number of trap types, locked doors, alarms, routes).

| Building | Role | Layout idea | Signature traps |
| --- | --- | --- | --- |
| Gas Station | Tutorial | One main path and a short shortcut through the garage | Tripwire with cans, fuel puddle, shop window glass |
| Supermarket | First key part | Long narrow aisles, back room | Soda puddles, falling shelves, door alarm, flickering lights |
| Apartment Block | Keycard, rooftop view | Four floors, apartments, fire escape, lift shaft | Broken stairs, locked flats, slamming doors |
| Auto Service | Two key parts | Workshop with lifts, pit, oil store | Oil, car on a lift, explosive canisters |
| Hospital | Largest level, steel and welder | Three floors and a morgue basement | Cabinet alarms, trolleys, electric locks, glass |
| Highway Blockpost | Finale | Open highway, barriers, booth, watchtower | Tripwires, spikes, explosive barrels, alarm and waves |

### Level design principles

- Three density levels per level (about 60% calm rooms, 30% normal, 10% dense) to avoid clutter and boredom.
- The main path is always at least two tiles wide; cover is placed deliberately near patrols and junctions.
- Each room tells a small story through props and notes.
- Light is a tool: warm pools for relief, cold light for pressure, red emergency light for danger, flickering lamps with matching sound.
- Rhythm: quiet, pressure, relief.

## 5. Visuals and audio

- **Art:** low-poly, top-down; cold desaturated environments with warm accents on interactive objects and loot. The van interior is warm and homey.
- **Effects:** muzzle flashes, tracers, hit sparks by surface, zombie and player death, blood decals, sound rings, sparks and dust. All pooled with caps.
- **Audio:** layered music per scene (calm base plus a tension layer that fades in when enemies are alerted), surface-aware footsteps, ambient zones, UI sounds, mixer groups with saved volumes.
- **UI:** a single theme (graphite panels, rust-orange accent, amber highlights), one font, icons instead of item names with tooltips, responsive layouts.

## 6. Technical notes

- Everything tunable lives in ScriptableObjects (noise radii, enemy stats, items, recipes, traps, building difficulty, audio events, camera, UI theme, cutscene).
- Object pooling for effects and audio sources.
- Camera clamps to scene bounds so no empty space is visible.
- Release builds contain no debug shortcuts.

## 7. Scope decisions

- **Cut:** Construction Site, Warehouse Terminal and Police Station, to keep the playthrough around 10–15 minutes. Their key items were redistributed so the whole repair arc is still possible.
- **Cut:** driving mini-game (three lanes, roof turret, rewards) is documented in the first design iteration and left as a future idea.
- **Added late:** daily login rewards (local only), an ending cutscene, adaptive music.

## 8. Known limitations

- Daily Supplies uses the local system clock, so it can be bypassed; it is a demo of the system, not an online feature.
- Several enemy and player voices are synthetic placeholders.
- [VERIFY: add anything from Docs/QA_Report.md under "Known issues"]
