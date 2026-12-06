using System.Collections;
using UnityEngine;

// Visual, particle and audio feedback on the Van Repair Stand when parts (especially Car Battery) are installed.
// Shows the installed Car Battery object on the stand, bursts sparks and plays a short install sound.
public class VanStandFeedback : MonoBehaviour
{
    public VanInteriorConfig config;
    public VanSystemData data;

    GameObject batteryVisual;
    GameObject engineVisual;
    GameObject armorVisual;
    GameObject vanArmorUpgradesRoot;
    GameObject vanSpikedWheelsRoot;
    SpriteRenderer engineRunLed;
    Vector3 engineBaseLocalPos;
    AudioSource audioSource;
    AudioClip installClip;

    void Awake()
    {
        if (data != null && VanRepairState.Data == null) VanRepairState.Data = data;
        BuildBatteryVisual();
        BuildEngineVisual();
        BuildArmorVisual();
        BuildVanArmorUpgrades();
        BuildVanSpikedWheels();
        BuildAudio();
    }

    void OnEnable()
    {
        VanRepairState.Changed += RefreshInstalledVisuals;
        VanRepairState.PartInstalled += OnPartInstalled;
        RefreshInstalledVisuals();
    }

    void OnDisable()
    {
        VanRepairState.Changed -= RefreshInstalledVisuals;
        VanRepairState.PartInstalled -= OnPartInstalled;
    }

    void OnDestroy()
    {
        if (installClip != null) Destroy(installClip);
    }

    void BuildBatteryVisual()
    {
        if (config == null || config.squareSprite == null) return;

        batteryVisual = new GameObject("Installed_CarBattery");
        batteryVisual.transform.SetParent(transform, false);
        batteryVisual.transform.localPosition = new Vector3(config.installedBatteryOffset.x, config.installedBatteryOffset.y, 0f);

        Vector2 ss = config.squareSprite.bounds.size;
        Vector2 size = config.installedBatterySize;

        // Battery body
        var body = new GameObject("Body");
        body.transform.SetParent(batteryVisual.transform, false);
        body.transform.localScale = new Vector3(size.x / ss.x, size.y / ss.y, 1f);
        var sr = body.AddComponent<SpriteRenderer>();
        sr.sprite = config.squareSprite;
        sr.color = config.installedBatteryColor;
        sr.sortingOrder = config.propOrder + 4;

        // Two metallic terminals (+ red, - dark gray)
        AddTerminal(batteryVisual.transform, "TermPlus", new Vector2(-size.x * 0.28f, size.y * 0.35f), new Vector2(0.14f, 0.14f), new Color(0.9f, 0.25f, 0.2f), ss);
        AddTerminal(batteryVisual.transform, "TermMinus", new Vector2(size.x * 0.28f, size.y * 0.35f), new Vector2(0.14f, 0.14f), new Color(0.75f, 0.78f, 0.82f), ss);
        // Small green power LED
        AddTerminal(batteryVisual.transform, "PowerLED", new Vector2(0f, -size.y * 0.15f), new Vector2(0.12f, 0.12f), new Color(0.3f, 1f, 0.4f), ss);

        batteryVisual.SetActive(false);
    }

    void BuildEngineVisual()
    {
        if (config == null || config.squareSprite == null) return;

        engineVisual = new GameObject("Installed_EngineTurbo");
        engineVisual.transform.SetParent(transform, false);
        engineBaseLocalPos = new Vector3(config.installedEngineOffset.x, config.installedEngineOffset.y, 0f);
        engineVisual.transform.localPosition = engineBaseLocalPos;

        Vector2 ss = config.squareSprite.bounds.size;
        Vector2 size = config.installedEngineSize;

        // Engine block
        var block = new GameObject("EngineBlock");
        block.transform.SetParent(engineVisual.transform, false);
        block.transform.localScale = new Vector3(size.x / ss.x, size.y / ss.y, 1f);
        var sr = block.AddComponent<SpriteRenderer>();
        sr.sprite = config.squareSprite;
        sr.color = config.installedEngineColor;
        sr.sortingOrder = config.propOrder + 4;

        // Turbocharger housing + manifold pipes
        AddTerminal(engineVisual.transform, "TurboHousing", new Vector2(size.x * 0.22f, size.y * 0.12f), new Vector2(size.x * 0.42f, size.y * 0.48f), config.installedTurboColor, ss);
        AddTerminal(engineVisual.transform, "IntakePipe", new Vector2(-size.x * 0.22f, size.y * 0.16f), new Vector2(size.x * 0.32f, size.y * 0.18f), new Color(0.76f, 0.78f, 0.82f), ss);
        AddTerminal(engineVisual.transform, "ExhaustPipe", new Vector2(-size.x * 0.22f, -size.y * 0.18f), new Vector2(size.x * 0.32f, size.y * 0.18f), new Color(0.42f, 0.36f, 0.32f), ss);

        // Running status indicator LED
        var led = new GameObject("RunningLED");
        led.transform.SetParent(engineVisual.transform, false);
        led.transform.localPosition = new Vector2(0f, -size.y * 0.28f);
        led.transform.localScale = new Vector3(0.14f / ss.x, 0.14f / ss.y, 1f);
        engineRunLed = led.AddComponent<SpriteRenderer>();
        engineRunLed.sprite = config.squareSprite;
        engineRunLed.color = config.engineRunningLightColor;
        engineRunLed.sortingOrder = config.propOrder + 6;

        engineVisual.SetActive(false);
    }

    void BuildArmorVisual()
    {
        if (config == null) return;
        Sprite sp = config.weldingKitSprite != null ? config.weldingKitSprite : config.squareSprite;
        if (sp == null) return;

        armorVisual = new GameObject("Installed_ArmorWelder");
        armorVisual.transform.SetParent(transform, false);
        armorVisual.transform.localPosition = new Vector3(config.installedArmorOffset.x, config.installedArmorOffset.y, 0f);

        Vector2 ss = sp.bounds.size;
        Vector2 size = config.installedArmorSize;
        var go = new GameObject("WeldingKit");
        go.transform.SetParent(armorVisual.transform, false);
        go.transform.localScale = new Vector3(size.x / ss.x, size.y / ss.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.color = config.weldingKitSprite != null ? Color.white : config.armorPlateTint;
        sr.sortingOrder = config.propOrder + 5;

        armorVisual.SetActive(false);
    }

    void BuildVanArmorUpgrades()
    {
        if (config == null) return;
        GameObject vanRoot = GameObject.Find("VanInterior");
        if (vanRoot == null) return;

        Transform existing = vanRoot.transform.Find("ArmorUpgrades");
        if (existing != null)
        {
            vanArmorUpgradesRoot = existing.gameObject;
            return;
        }

        vanArmorUpgradesRoot = new GameObject("ArmorUpgrades");
        vanArmorUpgradesRoot.transform.SetParent(vanRoot.transform, false);

        float totalW = 0f;
        foreach (var z in config.zones) totalW += z.width;
        float halfH = config.vanHeight * 0.5f;
        float topY = halfH + config.wallThickness * 0.45f;
        float botY = -halfH - config.wallThickness * 0.45f;
        float left = -totalW * 0.5f;

        Sprite grateSp = config.windowGrateSprite != null ? config.windowGrateSprite : config.squareSprite;
        Sprite plateSp = config.armorPlateSprite != null ? config.armorPlateSprite : config.squareSprite;

        // Window grates along top & bottom van walls (visible reinforcement on windows)
        float[] grateXs = { left + 3.0f, left + 9.5f, left + 15.0f, left + 22.5f, left + 28.0f };
        for (int i = 0; i < grateXs.Length; i++)
        {
            PlaceArmorPiece(vanArmorUpgradesRoot.transform, "WindowGrate_Top_" + i, grateSp,
                new Vector2(grateXs[i], topY), new Vector2(1.8f, 0.65f), config.wallOrder + 4);
            // Skip bottom exit door area
            if (Mathf.Abs(grateXs[i] - (left + 21.0f)) > 2.2f)
            {
                PlaceArmorPiece(vanArmorUpgradesRoot.transform, "WindowGrate_Bot_" + i, grateSp,
                    new Vector2(grateXs[i], botY), new Vector2(1.8f, 0.65f), config.wallOrder + 4);
            }
        }

        // Reinforced interior steel plates along cabin, workshop & cargo walls
        float[] plateXs = { left + 1.2f, left + 6.5f, left + 12.2f, left + 18.0f, left + 25.2f, left + 30.2f };
        for (int i = 0; i < plateXs.Length; i++)
        {
            PlaceArmorPiece(vanArmorUpgradesRoot.transform, "InteriorArmor_Top_" + i, plateSp,
                new Vector2(plateXs[i], halfH - 0.18f), new Vector2(1.6f, 0.45f), config.decorOrder + 3);
            PlaceArmorPiece(vanArmorUpgradesRoot.transform, "InteriorArmor_Bot_" + i, plateSp,
                new Vector2(plateXs[i], -halfH + 0.18f), new Vector2(1.6f, 0.45f), config.decorOrder + 3);
        }

        vanArmorUpgradesRoot.SetActive(false);
    }

    void BuildVanSpikedWheels()
    {
        if (config == null) return;
        GameObject vanRoot = GameObject.Find("VanInterior");
        if (vanRoot == null) return;

        Transform existing = vanRoot.transform.Find("SpikedWheelsUpgrades");
        if (existing != null) { vanSpikedWheelsRoot = existing.gameObject; return; }

        vanSpikedWheelsRoot = new GameObject("SpikedWheelsUpgrades");
        vanSpikedWheelsRoot.transform.SetParent(vanRoot.transform, false);

        float totalW = 0f;
        foreach (var z in config.zones) totalW += z.width;
        float halfH = config.vanHeight * 0.5f;
        float topY = halfH + config.wallThickness + 0.35f;
        float botY = -halfH - config.wallThickness - 0.35f;
        float left = -totalW * 0.5f;

        Sprite wheelSp = config.spikedWheelSprite != null ? config.spikedWheelSprite : config.circleSprite;
        if (wheelSp == null) return;

        // 4 spiked wheels mounted at front & rear axles of the van
        Vector2[] wheelPositions =
        {
            new Vector2(left + 4.0f, topY), new Vector2(left + 4.0f, botY),
            new Vector2(left + totalW - 4.5f, topY), new Vector2(left + totalW - 4.5f, botY)
        };
        for (int i = 0; i < wheelPositions.Length; i++)
        {
            PlaceArmorPiece(vanSpikedWheelsRoot.transform, "SpikedWheel_" + i, wheelSp,
                wheelPositions[i], new Vector2(1.5f, 0.9f), config.wallOrder + 5);
        }

        vanSpikedWheelsRoot.SetActive(false);
    }

    void PlaceArmorPiece(Transform parent, string pieceName, Sprite sp, Vector2 pos, Vector2 size, int order)
    {
        if (sp == null) return;
        var go = new GameObject(pieceName);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Vector2 ss = sp.bounds.size;
        go.transform.localScale = new Vector3(size.x / ss.x, size.y / ss.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.color = config.armorPlateTint;
        sr.sortingOrder = order;
    }

    void Update()
    {
        if (engineVisual == null || !engineVisual.activeSelf || config == null) return;
        float amp = config.engineIdleVibrationAmplitude;
        float spd = config.engineIdleVibrationSpeed;
        float dx = Mathf.Sin(Time.time * spd) * amp;
        float dy = Mathf.Cos(Time.time * spd * 1.3f) * amp * 0.6f;
        engineVisual.transform.localPosition = engineBaseLocalPos + new Vector3(dx, dy, 0f);

        if (engineRunLed != null)
        {
            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 8f);
            Color c = config.engineRunningLightColor;
            engineRunLed.color = new Color(c.r * pulse, c.g * pulse, c.b * pulse, 1f);
        }
    }

    void AddTerminal(Transform parent, string name, Vector2 localPos, Vector2 size, Color color, Vector2 ss)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(size.x / ss.x, size.y / ss.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = config.squareSprite;
        sr.color = color;
        sr.sortingOrder = config.propOrder + 5;
    }

    void BuildAudio()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        float dur = config != null ? Mathf.Max(0.05f, config.installSoundDuration) : 0.28f;
        float freq = config != null ? config.installSoundFrequency : 480f;
        int sampleRate = 22050;
        int samples = Mathf.CeilToInt(sampleRate * dur);
        float[] pcm = new float[samples];
        var rng = new System.Random(17);

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 9f);
            float clank = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f
                        + Mathf.Sin(2f * Mathf.PI * freq * 1.49f * t) * 0.3f;
            float sparkNoise = ((float)rng.NextDouble() * 2f - 1f) * 0.35f * Mathf.Exp(-t * 14f);
            pcm[i] = Mathf.Clamp((clank + sparkNoise) * env, -1f, 1f);
        }

        installClip = AudioClip.Create("InstallPartClank", samples, 1, sampleRate, false);
        installClip.SetData(pcm, 0);
    }

    void RefreshInstalledVisuals()
    {
        if (config == null) return;
        if (batteryVisual != null)
        {
            batteryVisual.SetActive(VanRepairState.IsKeyPartInstalled(config.electricsSystemIndex));
        }
        if (engineVisual != null)
        {
            engineVisual.SetActive(VanRepairState.IsKeyPartInstalled(config.engineSystemIndex));
        }
        bool armorDone = VanRepairState.IsKeyPartInstalled(config.armorSystemIndex);
        if (armorVisual != null) armorVisual.SetActive(armorDone);
        if (vanArmorUpgradesRoot != null) vanArmorUpgradesRoot.SetActive(armorDone);
        if (vanSpikedWheelsRoot != null)
            vanSpikedWheelsRoot.SetActive(VanRepairState.IsKeyPartInstalled(config.suspensionSystemIndex));
    }

    IEnumerator PlayWeldingSequence(Vector3 basePos)
    {
        float dur = config != null ? Mathf.Max(0.3f, config.weldingDuration) : 0.85f;
        int bursts = config != null ? Mathf.Max(2, config.weldingBurstCount) : 4;
        float step = dur / bursts;

        for (int i = 0; i < bursts; i++)
        {
            Vector3 p = basePos + new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(-0.25f, 0.25f), 0f);
            VFXManager.Instance.Play("van_install_sparks", p, Quaternion.identity);
            VFXManager.Instance.Play("van_install_smoke", p, Quaternion.identity);
            if (audioSource != null && installClip != null)
            {
                float vol = config != null ? config.installSoundVolume * 0.7f : 0.3f;
                audioSource.PlayOneShot(installClip, vol);
            }
            yield return new WaitForSeconds(step);
        }
    }

    void OnPartInstalled(int systemIndex, int reqIndex, ItemData item)
    {
        RefreshInstalledVisuals();

        Vector2 offset = Vector2.zero;
        if (config != null)
        {
            if (systemIndex == config.engineSystemIndex) offset = config.installedEngineOffset;
            else if (systemIndex == config.armorSystemIndex) offset = config.installedArmorOffset;
            else offset = config.installedBatteryOffset;
        }
        Vector3 worldPos = transform.TransformPoint(new Vector3(offset.x, offset.y, 0f));

        if (config != null && systemIndex == config.armorSystemIndex)
        {
            StartCoroutine(PlayWeldingSequence(worldPos));
        }
        else
        {
            VFXManager.Instance.Play("van_install_sparks", worldPos, Quaternion.identity);
            VFXManager.Instance.Play("van_install_smoke", worldPos, Quaternion.identity);
        }

        if (audioSource != null && installClip != null)
        {
            float vol = config != null ? config.installSoundVolume : 0.45f;
            audioSource.PlayOneShot(installClip, vol);
        }

        if (config != null && VanRepairState.Data != null)
        {
            var req = VanRepairState.Data.systems[systemIndex].requirements[reqIndex];
            if (req != null && req.isKey)
            {
                if (systemIndex == config.electricsSystemIndex && VanRepairState.IsKeyPartInstalled(systemIndex))
                {
                    VanToast.Show("Car Battery installed! Cabin lights online, nav unit restored (+1 map recon).", 4f);
                }
                else if (systemIndex == config.engineSystemIndex && VanRepairState.IsKeyPartInstalled(systemIndex))
                {
                    VanToast.Show("Turbocharger installed! Engine tuned — outer runs cost less fuel.", 4f);
                }
                else if (systemIndex == config.armorSystemIndex && VanRepairState.IsKeyPartInstalled(systemIndex))
                {
                    VanToast.Show("Body & Armor reinforced! Window grates welded, escape damage reduced.", 4.5f);
                }
                else if (systemIndex == config.suspensionSystemIndex && VanRepairState.IsKeyPartInstalled(systemIndex))
                {
                    VanToast.Show("Spiked Tires mounted! Suspension ready for the highway breakout.", 4.5f);
                }
            }
        }
    }
}
