using UnityEngine;
using UnityEngine.Rendering.Universal;

// Van scene rules: it is safe, so noises here create no SoundWave;
// the vision cone and darkness of the raid are off; ambient light comes from the config.
public class VanSceneController : MonoBehaviour
{
    public VanInteriorConfig config;
    public Light2D ambientLight;

    void Awake()
    {
        Time.timeScale = 1f;
        SoundSystem.Silenced = true;

        // Raid vision cone / close light must not run inside the van.
        foreach (PlayerVision vision in FindObjectsByType<PlayerVision>(FindObjectsSortMode.None))
            vision.gameObject.SetActive(false);

        if (config != null && ambientLight != null)
        {
            ambientLight.lightType = Light2D.LightType.Global;
            ambientLight.color = config.ambientColor;
            RefreshLighting();
        }
        VanRepairState.Changed += RefreshLighting;
    }

    void RefreshLighting()
    {
        if (config == null || ambientLight == null) return;
        bool powered = VanRepairState.IsKeyPartInstalled(config.electricsSystemIndex);
        ambientLight.intensity = powered ? config.poweredAmbientIntensity : config.ambientIntensity;
    }

    void Start()
    {
        // Died in a raid: wake up on the bed (the workshop zone), not at the back door.
        if (!MapState.WokeUpFromDeath) return;
        MapState.WokeUpFromDeath = false;

        GameObject bed = GameObject.Find("Prop_Койка и плитка");
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (bed != null && player != null)
        {
            Collider2D col = bed.GetComponent<Collider2D>();
            Vector2 pos = col != null ? new Vector2(col.bounds.max.x + 0.8f, col.bounds.center.y) : (Vector2)bed.transform.position;
            player.transform.position = pos;
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = pos;
            CameraFollow.SnapToTargetNow();
        }
        VanToast.Show("You woke up on the bunk. Raid loot lost.", 4f);
    }

    void OnDestroy()
    {
        VanRepairState.Changed -= RefreshLighting;
        SoundSystem.Silenced = false;
    }
}
