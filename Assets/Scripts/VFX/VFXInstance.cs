using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Pooled runtime player for a single VFXData effect.
// Supports ParticleSystem bursts, MuzzleFlash, BulletTracer/ArrowTrail, ShellCasing, MeleeArc, Explosion, SmokePuff, and Light2D flash.
public class VFXInstance : MonoBehaviour
{
    VFXData data;
    VFXManager manager;
    float elapsed;
    float activeDuration;

    ParticleSystem ps;
    ParticleSystemRenderer psr;
    LineRenderer lr;
    SpriteRenderer sr;
    Light2D flashLight;

    Vector2 shellVel;
    float shellAngularVel;
    float shellStartScale;

    public string EffectId => data != null ? data.id : "";

    public void Setup(VFXManager owner, VFXData vfxData, Material particleMat, Sprite softCircle, Sprite squareSprite, string sortingLayer, int sortingOrder)
    {
        manager = owner;
        data = vfxData;

        if (vfxData.useLight)
        {
            flashLight = gameObject.AddComponent<Light2D>();
            flashLight.lightType = Light2D.LightType.Point;
            flashLight.color = vfxData.lightColor;
            flashLight.intensity = vfxData.lightIntensity;
            flashLight.pointLightOuterRadius = vfxData.lightRadius;
            flashLight.pointLightInnerRadius = vfxData.lightRadius * 0.2f;
            flashLight.shadowsEnabled = false;
            flashLight.enabled = false;
        }

        switch (vfxData.kind)
        {
            case VFXKind.BulletTracer:
            case VFXKind.ArrowTrail:
            case VFXKind.MeleeArc:
                lr = gameObject.AddComponent<LineRenderer>();
                lr.useWorldSpace = vfxData.kind != VFXKind.MeleeArc;
                lr.material = particleMat;
                lr.sortingLayerName = sortingLayer;
                lr.sortingOrder = sortingOrder;
                lr.numCapVertices = 2;
                break;

            case VFXKind.ShellCasing:
            case VFXKind.MuzzleFlash:
                sr = gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = vfxData.kind == VFXKind.ShellCasing ? squareSprite : softCircle;
                sr.sortingLayerName = sortingLayer;
                sr.sortingOrder = sortingOrder;
                if (vfxData.kind == VFXKind.MuzzleFlash && vfxData.particleCount > 0)
                    BuildParticleSystem(vfxData, particleMat, sortingLayer, sortingOrder);
                break;

            default:
                BuildParticleSystem(vfxData, particleMat, sortingLayer, sortingOrder);
                break;
        }
    }

    void BuildParticleSystem(VFXData vfxData, Material particleMat, string sortingLayer, int sortingOrder)
    {
        ps = gameObject.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = Mathf.Max(0.1f, vfxData.duration);
        main.startLifetime = new ParticleSystem.MinMaxCurve(vfxData.duration * 0.55f, vfxData.duration);
        main.startSpeed = new ParticleSystem.MinMaxCurve(vfxData.particleSpeedMin, vfxData.particleSpeedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(vfxData.particleSizeMin * vfxData.scale, vfxData.particleSizeMax * vfxData.scale);
        main.startColor = new ParticleSystem.MinMaxGradient(vfxData.color, vfxData.secondaryColor);
        main.gravityModifier = vfxData.gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.enabled = true;
        if (vfxData.spreadAngle >= 350f)
        {
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.12f * vfxData.scale;
        }
        else
        {
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = vfxData.spreadAngle * 0.5f;
            shape.radius = 0.05f;
            shape.rotation = new Vector3(0f, 0f, -90f);
        }

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = g;

        if (vfxData.useShardShape)
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
        }

        psr = gameObject.GetComponent<ParticleSystemRenderer>();
        psr.material = particleMat;
        psr.sortingLayerName = sortingLayer;
        psr.sortingOrder = sortingOrder;
    }

    public void PlayAt(Vector3 position, Quaternion rotation, float qualityMultiplier)
    {
        transform.SetPositionAndRotation(position, rotation);
        elapsed = 0f;
        activeDuration = Mathf.Max(0.05f, data.duration);
        gameObject.SetActive(true);

        if (flashLight != null)
        {
            flashLight.enabled = true;
            flashLight.intensity = data.lightIntensity;
        }

        if (data.kind == VFXKind.MuzzleFlash && sr != null)
        {
            sr.color = data.color;
            float s = 0.45f * data.scale;
            transform.localScale = new Vector3(s, s * 1.4f, 1f);
        }
        else if (data.kind == VFXKind.ShellCasing && sr != null)
        {
            sr.color = data.color;
            shellStartScale = 0.14f * data.scale;
            transform.localScale = new Vector3(shellStartScale * 0.6f, shellStartScale * 1.4f, 1f);
            Vector2 right = rotation * Vector2.right;
            shellVel = right * Random.Range(data.particleSpeedMin, data.particleSpeedMax)
                     + Random.insideUnitCircle * 0.6f;
            shellAngularVel = Random.Range(-720f, 720f);
        }
        else if (data.kind == VFXKind.MeleeArc && lr != null)
        {
            BuildMeleeArcPoints();
            lr.startWidth = 0.18f * data.scale;
            lr.endWidth = 0.04f * data.scale;
            lr.startColor = data.color;
            lr.endColor = data.secondaryColor;
        }

        if (ps != null && data.particleCount > 0)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(data.particleCount * qualityMultiplier));
            ps.Clear(true);
            ps.Emit(count);
        }
    }

    public void PlayLine(Vector2 start, Vector2 end)
    {
        transform.position = start;
        transform.rotation = Quaternion.identity;
        elapsed = 0f;
        activeDuration = Mathf.Max(0.04f, data.duration);
        gameObject.SetActive(true);

        if (lr != null)
        {
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, new Vector3(start.x, start.y, 0f));
            lr.SetPosition(1, new Vector3(end.x, end.y, 0f));
            float w = (data.kind == VFXKind.ArrowTrail ? 0.07f : 0.055f) * data.scale;
            lr.startWidth = w * 0.4f;
            lr.endWidth = w;
            lr.startColor = data.secondaryColor;
            lr.endColor = data.color;
        }
    }

    void BuildMeleeArcPoints()
    {
        const int segs = 12;
        lr.positionCount = segs;
        float halfArc = 50f * Mathf.Deg2Rad;
        float radius = 0.85f * data.scale;
        for (int i = 0; i < segs; i++)
        {
            float t = i / (float)(segs - 1);
            float a = Mathf.Lerp(-halfArc, halfArc, t) + Mathf.PI * 0.5f;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        float k = Mathf.Clamp01(elapsed / activeDuration);

        if (flashLight != null && flashLight.enabled)
        {
            float lk = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, data.lightDuration));
            flashLight.intensity = Mathf.Lerp(data.lightIntensity, 0f, lk);
            if (lk >= 1f) flashLight.enabled = false;
        }

        if (data.kind == VFXKind.MuzzleFlash && sr != null)
        {
            Color c = data.color;
            c.a = Mathf.Lerp(data.color.a, 0f, k);
            sr.color = c;
        }
        else if (data.kind == VFXKind.ShellCasing && sr != null)
        {
            transform.position += (Vector3)(shellVel * Time.deltaTime);
            shellVel = Vector2.Lerp(shellVel, Vector2.zero, Time.deltaTime * 4.5f);
            transform.Rotate(0f, 0f, shellAngularVel * Time.deltaTime);
            shellAngularVel = Mathf.Lerp(shellAngularVel, 0f, Time.deltaTime * 4f);
            Color c = data.color;
            c.a = k > 0.6f ? Mathf.Lerp(1f, 0f, (k - 0.6f) / 0.4f) : 1f;
            sr.color = c;
        }
        else if (lr != null)
        {
            Color c1 = data.color;
            Color c2 = data.secondaryColor;
            c1.a *= (1f - k);
            c2.a *= (1f - k);
            lr.startColor = data.kind == VFXKind.MeleeArc ? c1 : c2;
            lr.endColor = data.kind == VFXKind.MeleeArc ? c2 : c1;
        }

        if (elapsed >= activeDuration)
        {
            if (flashLight != null) flashLight.enabled = false;
            gameObject.SetActive(false);
            if (manager != null) manager.ReturnToPool(this);
        }
    }
}
