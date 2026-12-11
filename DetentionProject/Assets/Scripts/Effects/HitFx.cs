using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Partículas de impacto (ParticleSystem da Unity, com o material de poeira que o player já usa),
/// coloridas pelo tipo de inimigo: golpe, morte e explosão.
/// </summary>
public class HitFx : MonoBehaviour
{
    private static HitFx instance;
    private ParticleSystem particles;

    private static HitFx Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("[HitFx]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<HitFx>();
                instance.Build();
            }
            return instance;
        }
    }

    private void Build()
    {
        particles = gameObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        ParticleSystem.LimitVelocityOverLifetimeModule drag = particles.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.2f;
        drag.dampen = 0.14f;

        ParticleSystemRenderer r = GetComponent<ParticleSystemRenderer>();
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerMovement movement = player != null ? player.GetComponent<PlayerMovement>() : null;
        ParticleSystemRenderer dust = movement != null && movement.dust != null ? movement.dust.GetComponent<ParticleSystemRenderer>() : null;
        if (dust != null) r.sharedMaterial = dust.sharedMaterial;
        r.sortingLayerName = BossFx.AirLayer;
        r.sortingOrder = 15;
    }

    private static bool Usable => Instance.GetComponent<ParticleSystemRenderer>().sharedMaterial != null;

    private void Emit(Vector3 position, Vector2 velocity, Color color, float size, float life)
    {
        ParticleSystem.EmitParams p = new ParticleSystem.EmitParams
        {
            position = new Vector3(position.x, position.y, 0f),
            velocity = velocity,
            startColor = color,
            startSize = size,
            startLifetime = life,
        };
        particles.Emit(p, 1);
    }

    /// <summary>Faíscas do golpe, na direção em que ele empurra.</summary>
    public static void Hit(Vector3 position, Vector2 direction, Color color, bool strong)
    {
        if (!Usable) return;
        int count = strong ? 14 : 8;
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Quaternion.Euler(0, 0, Random.Range(-45f, 45f)) * (direction.sqrMagnitude > 0.01f ? direction.normalized : Random.insideUnitCircle.normalized);
            Instance.Emit(position + (Vector3)(Random.insideUnitCircle * 0.15f), dir * Random.Range(2.5f, strong ? 9f : 6.5f),
                          Color.Lerp(color, Color.white, Random.Range(0f, 0.45f)), Random.Range(0.1f, strong ? 0.3f : 0.22f), Random.Range(0.18f, 0.35f));
        }
    }

    /// <summary>Estouro ao morrer, com um clarão.</summary>
    public static void Burst(Vector3 position, Color color, int count, float speed, float lightRadius)
    {
        if (Usable)
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                Instance.Emit(position + (Vector3)(dir * Random.Range(0f, 0.25f)), dir * speed * Random.Range(0.35f, 1f),
                              Color.Lerp(color, Color.white, Random.Range(0f, 0.3f)), Random.Range(0.14f, 0.34f), Random.Range(0.3f, 0.6f));
            }
        if (lightRadius > 0f) Flash(position, color, 1.6f, lightRadius, 0.3f);
    }

    /// <summary>Clarão 2D que some.</summary>
    public static void Flash(Vector3 position, Color color, float intensity, float radius, float duration)
    {
        GameObject go = new GameObject("Clarao");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        LightFade fade = go.AddComponent<LightFade>();
        fade.duration = duration;
        fade.light2d = BossFx.AddLight(go, color, intensity, radius);
    }

    // ------------------------------------------------------------------ cores por tipo

    public static bool IsStone(EnemyLife e)
    {
        if (e is BossLife boss) return boss.Id == BossId.Golem;
        EnemyMovement m = e.GetComponent<EnemyMovement>();
        return m != null && m.IsGargoyle;
    }

    public static Color ColorOf(EnemyLife e)
    {
        if (e is BossLife boss)
            return boss.Id == BossId.Golem ? new Color(0.72f, 0.7f, 0.68f)
                 : boss.Id == BossId.QueenBee ? new Color(1f, 0.78f, 0.25f) : new Color(1f, 0.35f, 0.2f);
        EnemyMovement m = e.GetComponent<EnemyMovement>();
        if (m is SkullBehavior) return new Color(1f, 0.55f, 0.15f);
        if (m != null && m.IsGargoyle) return new Color(0.7f, 0.72f, 0.78f);
        if (m != null && m.IsSlime) return new Color(0.45f, 0.95f, 0.35f);
        return new Color(1f, 0.8f, 0.3f); // abelhas
    }
}

/// <summary>Luz que se apaga e se destrói.</summary>
public class LightFade : MonoBehaviour
{
    public Light2D light2d;
    public float duration = 0.3f;
    private float age, start = -1f;

    private void Update()
    {
        if (light2d == null) { Destroy(gameObject); return; }
        if (start < 0f) start = light2d.intensity;
        age += Time.deltaTime;
        light2d.intensity = start * Mathf.Clamp01(1f - age / duration);
        if (age >= duration) Destroy(gameObject);
    }
}
