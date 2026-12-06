# Dead Quiet — Animation Map

## 1. Raw Source Diagnostics (`Assets/animations/`, untouched)

All raw frames are single-direction top-down renders facing **Up (`+Y`)**, matching `transform.up`.

| Folder | Character | Frames | Raw Frame Size (px) | Opaque Character Size (px, min..max) | Idle Anchor Pivot (raw) | Loop |
|---|---|---|---|---|---|---|
| `player_idle` | Player | 120 | 1920×1080 | 486×481 .. 800×698 | (0.521, 0.465) | Yes |
| `player_walk` | Player | 30 | 1920×1080 | 426×481 .. 512×909 | (0.521, 0.465) | Yes |
| `zombie_idle` | Zombie | 60 | 1920×1080 | 464×739 .. 1139×792 | (0.503, 0.508) | Yes |
| `zombie_walk` | Zombie | 126 | 1920×1080 | 448×734 .. 614×1047 | (0.503, 0.508) | Yes |
| `zombie_attack` | Zombie | 60 | 1920×1080 | 635×459 .. 778×899 | (0.503, 0.508) | No |

## 2. Normalized Frames (`Assets/Animations_Processed/`) & `CharacterVisualData`

Generated programmatically by `Assets/Editor/AnimationAssetBuilder.cs` using exact 1:1 pixel copy (transparent background, no scaling, no bilinear filtering during copy) centered on the character's idle body anchor:

| Character | Output Folder | Common Canvas (px) | Pivot | Idle Opaque H (px) | Target Height (units) | Auto PPU | Visual Scale | Collider Radius |
|---|---|---|---|---|---|---|---|---|
| **Player** | `Assets/Animations_Processed/Player/{Idle,Walk}` | 820×1088 | (0.5, 0.5) | 481 | 1.00 (`CharacterVisualData_Player`) | 481 | (1, 1, 1) | 0.32 |
| **Zombie** | `Assets/Animations_Processed/Zombie/{Idle,Walk,Attack}` | 1288×1104 | (0.5, 0.5) | 740 (w/ arms) | 1.35 (`CharacterVisualData_Zombie`, torso ≈ 0.95u) | 548 | (1, 1, 1) | 0.34 |

Import settings on all processed sprites:
- `Texture Type`: Sprite (2D and UI), `Single`
- `Filter Mode`: Bilinear, `Compression`: None (`Uncompressed`), `Mesh Type`: Full Rect, `Max Texture Size`: 2048 (prevents Unity PPU downscaling)
- `Sorting Layer`: `Characters` (Order `5` for Player, `4` for Zombie), `Material`: `SpriteLitMaterial` (URP 2D Sprite-Lit-Default so enemies reveal in flashlight cone and hide in darkness)
- `Animator Culling Mode`: `AlwaysAnimate`
- `Sprite Atlases`: `Assets/AnimationsGenerated/Atlas_Player.spriteatlas`, `Assets/AnimationsGenerated/Atlas_Zombie.spriteatlas`

## 3. Animator Controllers & Clips

All clips in `Assets/AnimationsGenerated/` animate **ONLY `SpriteRenderer.m_Sprite`** (zero Transform curves):
- `PlayerAnimator.controller`: `Entry → Idle` (`Player_Idle`), `Walk` (`Player_Walk`, speed scaled by `WalkSpeedMult`). Parameters: `Speed`, `WalkSpeedMult`, `IsCrouching`, `IsSprinting`, `Attack`, `Shoot`, `Hit`, `Die`.
- `ZombieAnimator.controller`: `Entry → Idle` (`Zombie_Idle`), `Walk` (`Zombie_Walk`, speed scaled by `WalkSpeedMult`), `Attack` (`Zombie_Attack`, non-looping). Parameters: `Speed`, `WalkSpeedMult`, `AIState` (`0=Idle, 1=Patrol, 2=Suspicious, 3=Alert, 4=Search`), `IsCrouching`, `IsSprinting`, `Attack`, `Shoot`, `Hit`, `Die`.

## 4. Missing Animations (Fallback)

- **Player:** `crouch` (uses slowed `Player_Walk` / `Player_Idle`), `run`/`sprint` (uses sped-up `Player_Walk`), `attack` (knife), `shoot` (pistol), `hit`, `death` (existing weapon & death VFX remain active).
- **Zombie:** `run` (uses sped-up `Zombie_Walk`), `hit` (blood VFX plays), `death` (Animator freezes on current frame while `ZombieCorpse` plays fall and respects `VFXSettings.maxCorpses`).
- **Zombie variants:** Base zombie clips are shared with `EnemyData` variants (`LargeZombie`, etc.) using `EnemyData.TintColor` and `EnemyData.VisualScale`.
