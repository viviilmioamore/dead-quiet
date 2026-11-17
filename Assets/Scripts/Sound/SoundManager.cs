using UnityEngine;

/// <summary>
/// Scene-level hub for the sound system. Assign SoundConfig here so Emit() uses
/// the correct visual/timing values. Gameplay code still calls SoundSystem.Emit().
/// </summary>
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Configuration")]
    [Tooltip("Tunable noise radii and SoundWave visual settings")]
    [SerializeField] private SoundConfig soundConfig;

    public SoundConfig Config => soundConfig;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (soundConfig != null)
        {
            SoundSystem.Config = soundConfig;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Convenience wrapper around SoundSystem.Emit.</summary>
    public void Emit(Vector2 position, float radius)
    {
        SoundSystem.Emit(position, radius);
    }
}
