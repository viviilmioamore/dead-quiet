# Ending Cutscene Notes (Highway 66 Blockpost)

## 1. Van Travel Direction & Orientation (Shot 1)
- **Scene travel direction:** Eastbound along Highway 66 (`+X`, `direction = (1, 0)`), from the west shoulder (`PlayerVan`) straight through the central `BoomGate_Pivot` and down the open eastbound highway.
- **Sprite authoring:** `van_default.png` and `van_damaged.png` are drawn **nose-UP** (front = local `+Y` / `Vector2.up`, rear = local `-Y` / `Vector2.down`).
- **Root rotation formula (`VanCutsceneVisual`):** `Atan2(direction.y, direction.x) * Rad2Deg - 90`.
  - Moving right (`+X`, east): **`-90°`** (with subtle steering wobble `±2.5°`, tunable via `CutsceneData.vanWobbleDegrees`).
  - Moving up (`+Y`): `0°`; moving down (`-Y`): `180°`.
- **Scale:** Strictly positive (`targetLen / sprite.bounds.size.y`, `vanLengthTiles = 3.2` in `CutsceneData`), never negative scale or sprite flip.

## 2. Van Child Anchors & Effect Routing (`VanCutsceneVisual`)
All anchors are child `Transform`s of `VanCutsceneVisual` in local sprite coordinates (`+Y` = front, `-Y` = rear, `-X` = left, `+X` = right), configurable in `CutsceneData_Ending.asset` and visualized with Editor Gizmos:
- `FrontLeftHeadlight` `(-0.46, 1.48)`, `FrontRightHeadlight` `(0.46, 1.48)` — forward `Light2D` headlight cones (local rotation `0°`, aligned with root `-90°`).
- `RearLeftTail` `(-0.46, -1.52)`, `RearRightTail` `(0.46, -1.52)` — small circular red `Light2D` taillights.
- `Exhaust` `(-0.24, -1.62)` — exhaust smoke and faint sparks ONLY, rotated opposite to travel direction (`GetBackwardRotation()`).
- `WheelRL` `(-0.62, -0.96)`, `WheelRR` `(0.62, -0.96)` — rear wheel dust/dirt ONLY, rotated backward.
- `WheelFL` `(-0.62, 0.92)`, `WheelFR` `(0.62, 0.92)` — front wheel reference anchors.
- `FrontBumper` `(0.0, 1.60)` — barrier impact sparks & debris origin. Side doors emit nothing.

## 3. Black Bars & Transition Audit (Shots 2–4)
Previous causes of black borders/flashes and fixes applied:
1. **Letterbox stayed on in Shots 2–3:** Fixed — letterbox bars now appear **only in Shot 1** and retract smoothly over `0.4s` (`letterboxRetractDuration`) when entering Shot 2.
2. **Fade-to-black between Shot 1 and Shot 2:** Fixed — replaced with a pure crossfade (`shot1To2Crossfade = 0.55s`) directly into `illus_02_cockpit`. All shot transitions (1→2, 2→3, 3→4) are pure crossfades; fade-to-black is only used at the very end when clicking `Main Menu`.
3. **Cover edges exposed during zoom/pan/sway:** Fixed — `CoverFit` component dynamically computes exact `Cover` dimensions on any aspect ratio (`16:9`, `16:10`, `21:9`) with `coverOverscan = 1.12` (+12% margin) and `preserveAspect = false`.
4. **Black camera background & credits backdrop:** Fixed — camera background set to dark navy (`cutsceneCameraBgColor`), and Shot 4 credits render over `illus_03_title_bg` with a translucent dark-blue scrim (`creditsScrimColor`, alpha `0.42`).
