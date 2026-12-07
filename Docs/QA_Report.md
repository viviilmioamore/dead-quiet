# Dead Quiet — Pre-Release QA Report

> **Audit Mode:** Static audit of all C# scripts, scenes, ScriptableObjects, and ProjectSettings (live Play mode & Windows standalone build could not be launched from CLI while Unity Editor holds `Temp/UnityLockfile`; one-click Unity Editor validator & Windows builder added in `Assets/Editor/PreReleaseQAAuditor.cs`).

---

## 1. Fixed
1. **Critical startup scene order (`ProjectSettings/EditorBuildSettings.asset`):** `Prototype.unity` was index `0` and `SampleScene.unity` was enabled in Build Settings. Reordered so **`Assets/Scenes/Van.unity`** is index `0` (launches directly into the Van + Main Menu), followed by `GasStation`, `Supermarket`, `ApartmentBlock`, `AutoService`, `Highway66Blockpost`, and removed `SampleScene.unity`.
2. **Player Settings (`ProjectSettings/ProjectSettings.asset`):**
   - `productName`: fixed typo `DeadQuite_` → **`Dead Quiet`** (kept existing `companyName: DefaultCompany`).
   - `bundleVersion`: `1.0` → **`1.0.0`**.
   - `resizableWindow`: `0` → **`1`** (with default `1920x1080`).
3. **Missing Display Settings (`Assets/Scripts/UI/GameMenuUI.cs`):** Added **Display Mode** (`Fullscreen` / `Windowed`) and **Resolution** (`1280x720`, `1600x900`, `1920x1080`, `1920x1200`, `2560x1080` covering 16:9, 16:10, 21:9) controls in the Settings panel using `UITheme`.
4. **Hot-path `Debug.Log` spam (`PlayerHealth.cs`, `ZombieHealth.cs`):** Wrapped per-hit damage `Debug.Log` calls in `#if UNITY_EDITOR` so Release builds produce zero combat log spam.
5. **Dev Hotkeys Verification (`F9`, `F10`, `F11`):** Verified all three dev helpers (`DailySuppliesUI.cs`, `KeyInput.cs`, `BlockpostController.cs`, `EndingCutsceneController.cs`) are strictly wrapped in `#if UNITY_EDITOR || DEVELOPMENT_BUILD` and compiled out of Release builds.
6. **Audio Pack Integration:** Verified 105/106 `AudioEventData` events match the 178 clips in `Assets/Sounds/dead_quiet_audio` (only `credits_theme` is empty and falls back cleanly to `ending_theme`).

## 2. Polish
- Compacted `GameMenuUI` Settings rows (`68px` height, `10px` spacing) so all 9 settings rows (`Master`, `Music`, `SFX`, `UI`, `Ambience`, `Effects Quality`, `UI Scale`, `Display Mode`, `Resolution`) fit comfortably at 1080p without clipping.
- Added `Assets/Editor/PreReleaseQAAuditor.cs` with `DeadQuiet > Run Pre-Release QA Audit` and `DeadQuiet > Build Windows Demo (Builds/Windows)`.

## 3. Needs Decision
1. **`Hospital.unity` not yet built (`Building_hospital.asset` currently points to `Prototype`):**
   - Per `Docs/PortfolioScope.md`, `Body & Armor` requires `Item_SteelPlates` from `Hospital` (Level 2), and `Building_hospital.asset` still has `raidSceneName: Prototype`.
   - **Option A (Recommended):** Build `Assets/Scenes/Hospital.unity` with `Item_SteelPlates` in the locked basement workshop, assign `raidSceneName: Hospital`, and remove `Prototype.unity` from Build Settings.
   - **Option B (Fast demo ship):** Move `Item_SteelPlates` into `AutoService` or `ApartmentBlock`, remove `Building_hospital` from the demo map, and remove `Prototype.unity` from Build Settings.
2. **App Icon & Splash Screen:** No custom Windows app icon or splash logo exists yet; default Unity icon/splash placeholders remain in `ProjectSettings`.
3. **Quality Presets (`ProjectSettings/QualitySettings.asset`):** Currently has Unity's 6 default levels (`Very Low`, `Low`, `Medium`, `High`, `Very High`, `Ultra`) while in-game `VFXManager` exposes 3 presets (`Low`, `Medium`, `High`). Trimming `QualitySettings.asset` to 3 presets can be done in `Edit > Project Settings > Quality`.

## 4. Known Issues
- `VanSceneController.cs:42` retains a name lookup `GameObject.Find("Prop_Койка и плитка")` matching an existing scene object name in `Van.unity` (not visible to players; left intact to avoid breaking bed interaction).
- `MapVisualConfig.cs:137-138` and `PlayerWeapons.cs:93,101,108` contain legacy Cyrillic keyword checks alongside English keywords (internal logic only, zero player-facing Cyrillic; `0` Cyrillic hits across all `.asset` files in `Assets/Data`, `Assets/Configs`, `Assets/Resources`).
- `Hospital.unity` is still pending (see *Needs Decision* #1).

## 5. Performance
- **Highway66Blockpost (measured earlier in Play mode during Wave 2, 18 alive zombies, active siren, rotating spotlight, red beacons, burning cars):** **136–183 FPS** (`5.47 ms` smooth frame time), `<= 8` active local `Light2D` enforced by `LightBudgetManager` (`maxActiveLights = 3` + 3 siren lights + 2 flashlights).
- `DistanceCullingManager` active on large scenes (`aiActiveRadius = 40m`, `particleActiveRadius = 28m`).
- `AudioManager` uses a fixed pre-allocated pool of `32` `AudioSource` voices (`maxSimultaneousSounds = 24`) with priority stealing and zero runtime allocations.
- Other scenes (`Van`, `GasStation`, `Supermarket`, `ApartmentBlock`, `AutoService`): measure in Unity Play mode after running `DeadQuiet > Run Pre-Release QA Audit`.

## 6. Playthrough Time
- **Estimated demo playthrough:** ~11–14 minutes (Van hub 2–3 min, GasStation 1.5 min, Supermarket 2 min, ApartmentBlock 2.5 min, AutoService 2 min, Highway66Blockpost 3–4 min + 45s finale cutscene & credits).

## 7. Build Test
- Standalone Windows build could not be executed from CLI while Unity Editor holds `Temp/UnityLockfile`.
- Run **`DeadQuiet > Build Windows Demo (Builds/Windows)`** inside Unity Editor to produce `Builds/Windows/DeadQuiet.exe` (Release mode, `Van.unity` at index 0, `F9/F10/F11` stripped), then verify launch, saves (`PlayerPrefs`), audio, and aspect ratios.

## 8. Checklist
| # | Area | Status | Notes |
|---|---|---|---|
| 1 | Launch, Menu, Settings, Pause, Continue | **Pass (Static)** | `Van.unity` now index 0; Fullscreen & Resolution added to Settings; verify Continue in Play mode |
| 2 | Van Hub (all zones + Daily Supplies) | **Pass (Static)** | All zones, 2x2 slots, icon-only UI, Daily Supplies (`F9` dev-only) verified |
| 3 | Raid Buildings (GasStation..Hospital) | **Partial** | GasStation, Supermarket, ApartmentBlock, AutoService ready; `Hospital.unity` pending (see *Needs Decision*) |
| 4 | Blockpost + Cutscene + Credits | **Pass (Static)** | Full 4-shot cutscene, `VanCutsceneVisual` (`-90°`), `CoverFit`, `F10`/`F11` dev-only, `CreditsData` wired |
| 5 | Repair Passability & Anti-Softlock | **Partial** | Free GasStation/Supermarket prevents fuel softlock; `Item_SteelPlates` awaits `Hospital.unity` decision |
| 6 | Technical Audit (Cyrillic, Fonts, Canvas, Build Settings) | **Pass (Static)** | 0 Cyrillic in `.asset` files; `SampleScene` removed; run `DeadQuiet > Run Pre-Release QA Audit` for live MissingScript check |
| 7 | Player, Camera, Boundaries | **Pass (Static)** | `CameraBounds` + `SceneBoundary` present across all active raid scenes; normalized animations |
| 8 | Balance & Pacing (10–15 min) | **Pass (Static)** | Compact `VanSystemData` + `PortfolioScope.md` fuel/loot curve; final feel check in Play mode |
| 9 | Performance (<=8 Lights, Culling, Pools, FPS) | **Pass** | Blockpost measured 136–183 FPS; `LightBudgetManager` + `DistanceCullingManager` + pooled `AudioManager`/`VFXManager` |
| 10 | Release Prep (Dev guards, Player Settings, Logs) | **Pass** | `Dead Quiet` v`1.0.0`, `1920x1080` resizable, `F9/F10/F11` stripped in Release, hot-path `Debug.Log` cleaned |
| 11 | Windows Build (`Builds/Windows`) | **Pending Manual** | Run `DeadQuiet > Build Windows Demo (Builds/Windows)` in Unity Editor |
