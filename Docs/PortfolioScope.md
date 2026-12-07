# Dead Quiet — Portfolio Demo Scope (10–15 min)

> This document overrides `Docs/GDD.md` wherever they conflict.

## 1. Buildings (5 Raid Locations + Finale)

Cut from the portfolio demo (moved to `Assets/_Cut`, removed from Build Settings and city map):
- `ConstructionSite` (Стройплощадка «Монолит»)
- `WarehouseTerminal` (Складской терминал)
- `PoliceStation` (Полицейский участок №4)

Remaining buildings:
1. **GasStation** — АЗС «Северная» (Level 0, fuel 0, main goal: `Item_FuelCanister`)
2. **Supermarket** — Супермаркет «Март-24» (Level 0, fuel 0, main goal: `Item_CarBattery`)
3. **ApartmentBlock** — Жилой дом «Панелька» (Level 1, fuel 1, main goal: `Item_HighwayKeycard`)
4. **AutoService** — Городской автосервис (Level 1, fuel 1, main goal: `Item_Turbocharger`)
5. **Hospital** — Городская больница (Level 2, fuel 1, main goal: `Item_SteelPlates` — scene to be built separately)
6. **Highway 66: Blockpost** — Шоссе 66: Блокпост (Level 3 / Finale, fuel 1 — scene to be built later)

## 2. City Map & Visibility Levels

Paper sheets on the table (`MapVisualConfig` & `MapSheetData`):
- **Sheet A** (`MapSheet_A_Start`, level 0): bottom-left — GasStation, Supermarket
- **Sheet B** (`MapSheet_B_Residential`, level 1): bottom-right — ApartmentBlock, AutoService
- **Sheet C** (`MapSheet_C_HospitalConstruction`, level 2): middle-center — Hospital (construction area on the drawing has no icon)
- **Sheet E** (`MapSheet_E_Highway`, level 3): top strip — Highway 66: Blockpost
- **Sheet D** (`MapSheet_D_IndustrialPolice`) removed from the map and moved to `Assets/_Cut`.

Visibility levels (`MapVisibilityData`):
| Level | Condition | Newly Visible Buildings |
|---|---|---|
| **0** | Start | GasStation, Supermarket |
| **1** | 1–2 buildings completed (or Electrics key part installed) | ApartmentBlock, AutoService |
| **2** | 3–4 buildings completed | Hospital |
| **3 (Finale)** | All 4 van systems 100% + Highway Keycard in inventory or stash + at least 1 fuel canister | Highway 66: Blockpost |

Roof scouting in `ApartmentBlock` reveals `hospital` early on the map.

## 3. Compact Van Repair (`VanSystemData`)

| System | Share | Small Parts | Key Part (Fixed Location) |
|---|---|---|---|
| **Электрика** | 25% | Провода ×2, Предохранитель ×1 | Автомобильный аккумулятор 2x2 — `Supermarket` |
| **Двигатель** | 25% | Свечи ×2, Масло ×1 | Турбокомпрессор и детали двигателя 2x2 — `AutoService` |
| **Кузов и броня** | 25% | Листы жести ×2, Болты ×3 | Листы закалённой стали и сварочный аппарат 2x2 — `Hospital` (locked basement repair workshop, needs lockpick or key) |
| **Ходовая** | 25% | Шланг ×1, Ремень ×1 | Шипованные покрышки 2x2 — `AutoService` (tire rack in garage, fixed container `Crate_SpikedTires`) |

## 4. Loot Distribution

Every small part has at least `(required + 1)` total across multiple buildings; all key parts are in fixed, non-randomized containers.

- **GasStation**: bolts (`Item_Bolt`), hose (`Item_Hose`), motor oil (`Item_Oil`), fuel canisters (`Item_FuelCanister`).
- **Supermarket**: wires (`Item_Wire`), fuses (`Item_Fuse`), fixed key part `Item_CarBattery`.
- **ApartmentBlock**: wires (`Item_Wire`), fuses (`Item_Fuse`), belts (`Item_Belt`), fixed roof soldier body (`Body_RoofSoldier`) with `Item_HighwayKeycard`, `Item_Pistol9mm`, `Item_Ammo9mm`, plus soldier note (`Note_05_RoofSoldier`) and barricade at the roof hatch.
- **AutoService**: spark plugs (`Item_SparkPlug`), scrap metal (`Item_ScrapMetal`), belts (`Item_Belt`), oil & bolt extras, fixed key parts `Item_Turbocharger` and `Item_SpikedTires` (at `Workshop_TireRack`).
- **Hospital** (planned): spark plugs (`Item_SparkPlug`), scrap metal (`Item_ScrapMetal`), hose (`Item_Hose`), fixed key part `Item_SteelPlates` in locked basement workshop.

## 5. Roof Objective & 9mm Pistol (`ApartmentBlock`)

- On the roof near the hatch: barricade props (`Story_Roof_HatchBarricade_1/2`), soldier note (`Note_05_RoofSoldier`), and soldier body (`Body_RoofSoldier`).
- Picking up `Item_HighwayKeycard` completes the building's main goal (counted after returning to the van alive).
- Picking up `Item_Pistol9mm` adds the 9mm pistol to the player's arsenal (`PlayerWeapons.OnItemLooted`).

## 6. Fuel Balance

- Starting canisters in stash: `2` (`MapVisibilityData.startingCanisters`).
- Trip costs: `0` for GasStation and Supermarket; `1` for ApartmentBlock, AutoService, Hospital, and Blockpost.
- Finale requirement: `1` canister (`MapVisibilityData.finalRequiredCanisters`).
- Anti-softlock: GasStation & Supermarket are free (0 canisters) and stock canisters; at 0 fuel, the nearest building is always reachable on foot for free.

## 7. Dev Testing Helper (Editor & Development Build Only)

- In `Highway66Blockpost`, pressing **`F10`** (compiled out of Release builds via `#if UNITY_EDITOR || DEVELOPMENT_BUILD`) immediately grants `Item_HighwayKeycard`, opens the boom gate, and sets the barrier-raised flag so the van finish sequence (`[E] Drive away` → `OnBlockpostCompleted` → `EndingCutsceneController.PlayEnding()`) can be tested in seconds.
- From **any scene**, pressing **`F11`** (Editor & Development Build only) immediately launches the full 4-shot ending cutscene and scrolling credits (`EndingCutsceneController.PlayGlobal()`).
