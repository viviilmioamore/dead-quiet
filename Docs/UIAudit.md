# Dead Quiet — UI & Font Audit Report

## Summary
- Primary TMP Font Asset: `Assets/Fonts/TMP/PixelifySans-Regular SDF.asset` (set as default in `TMP Settings.asset`, fallback: Bold, Medium, LiberationSans SDF for symbols)
- Legacy `UnityEngine.UI.Text` converted to `TextMeshProUGUI` (in scenes/prefabs): **0** (plus `VanRepairBoard.cs` runtime UI converted from `UI.Text` to `TextMeshProUGUI`)
- World-space `TextMesh` converted to `TextMeshPro`: **2** (plus `Interactable.cs` `E_Icon` converted to `TextMeshPro`)
- Existing `TMP_Text` fonts replaced with `PixelifySans-Regular SDF`: **5**
- `CanvasScaler` fixed to `ScaleWithScreenSize (1920x1080, match 0.5)`: **0**
- Remaining non-`PixelifySans` TMP fonts in active scenes/prefabs: **0**

## Typography Roles (`UITheme` + `ThemedText`)
- Heading: `56px` | Subheading: `42px` | Body: `34px` | Label: `30px` | Small: `28px` | Button: `38px` | HUD Number: `44px`
- Auto Size disabled on all themed texts; Outline enabled from `UITheme`.

## Detailed Changes
- `Van`: Converted world `TextMesh` `Label` ('Rear Door') -> `TextMeshPro` (`PixelifySans-Regular SDF`)
- `Van`: Converted world `TextMesh` `Percent` ('READINESS 0%') -> `TextMeshPro` (`PixelifySans-Regular SDF`)
- `GasStation`: Replaced TMP font on `WeaponStatusText` -> `PixelifySans-Regular SDF`
- `Supermarket`: Replaced TMP font on `WeaponStatusText` -> `PixelifySans-Regular SDF`
- `AutoService`: Replaced TMP font on `WeaponStatusText` -> `PixelifySans-Regular SDF`
- `ApartmentBlock`: Replaced TMP font on `WeaponStatusText` -> `PixelifySans-Regular SDF`
- `Prototype`: Replaced TMP font on `WeaponStatusText` -> `PixelifySans-Regular SDF`
