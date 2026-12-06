using UnityEngine;

/// <summary>
/// Per-character visual sizing and normalization configuration (ScriptableObject).
/// PPU is computed automatically by AnimationAssetBuilder so the character's idle opaque height
/// equals targetHeightUnits with Visual localScale = (1, 1, 1).
/// </summary>
[CreateAssetMenu(menuName = "DeadQuiet/Character Visual Data", fileName = "CharacterVisualData_New")]
public class CharacterVisualData : ScriptableObject
{
    [Header("Identity")]
    public string characterId = "Player";

    [Header("Target World Size")]
    [Tooltip("Target character height in Unity world units (1 tile = 1.0 unit)")]
    public float targetHeightUnits = 1.0f;
    [Tooltip("CircleCollider2D radius tuned to pass through doors and between furniture")]
    public float colliderRadius = 0.32f;

    [Header("Rendering")]
    public string sortingLayerName = "Characters";
    public int sortingOrder = 5;

    [Header("Computed by AnimationAssetBuilder (read-only)")]
    public Vector2 pivotNormalized = new Vector2(0.5f, 0.5f);
    public int canvasWidth;
    public int canvasHeight;
    public int idleOpaqueHeightPx;
    public float calculatedPpu = 288f;
}
