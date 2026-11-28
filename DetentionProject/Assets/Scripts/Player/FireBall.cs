using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal; 

public class FireBall : MonoBehaviour
{
    [Header("Fade Out Settings")]
    public float lifetime = 5f;
    public float fadeDuration = 1f;

    [Header("Curl noise (partículas e brilho)")]
    public float particleNoiseStrength = 0.8f;
    public float particleNoiseFrequency = 1.3f;
    public float lightFlicker = 0.35f;

    private SpriteRenderer spriteRenderer;
    private Color originalColor;
    private ParticleSystem childParticleSystem;
    private Light2D childLight2D;

    void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        childParticleSystem = GetComponentInChildren<ParticleSystem>();
        childLight2D = GetComponentInChildren<Light2D>();

        if (spriteRenderer != null)
        {
            originalColor = spriteRenderer.color;
        }

        ApplyCurlNoise();
        BuildFireParticles();
        if (childLight2D != null) baseLightIntensity = childLight2D.intensity;
        StartCoroutine(DestroyAfterLifetime());
    }

    private float baseLightIntensity;
    private bool fading;
    private Vector2 noiseSeed;

    /// <summary>
    /// O módulo Noise do ParticleSystem da Unity é curl noise: as partículas de fogo
    /// passam a girar e se enrolar em vez de sair em linha reta.
    /// </summary>
    private void ApplyCurlNoise()
    {
        noiseSeed = new Vector2(Random.value * 100f, Random.value * 100f);
        if (childParticleSystem == null) return;

        var noise = childParticleSystem.noise;
        noise.enabled = true;
        noise.separateAxes = false;
        noise.strength = particleNoiseStrength;
        noise.frequency = particleNoiseFrequency;
        noise.scrollSpeed = 1.2f;
        noise.damping = true;
        noise.octaveCount = 2;
        noise.quality = ParticleSystemNoiseQuality.High;
        noise.positionAmount = 1f;
        noise.rotationAmount = 0.3f;
        noise.sizeAmount = 0.15f;

        // Emite durante o voo (antes parava logo no início)
        if (!childParticleSystem.isPlaying) childParticleSystem.Play();
    }

    // ------------------------------------------------------------------ partículas
    // O sistema do prefab simulava em espaço local (as partículas iam junto com a bola, sem rastro).
    // Agora: chama em espaço do mundo (rastro), brasas soltando faíscas e fumaça escura atrás.
    // Todos reaproveitam o material de partícula do prefab (funciona no pipeline 2D do jogo).
    private ParticleSystem embers, smoke;

    private void BuildFireParticles()
    {
        if (childParticleSystem == null) return;
        ParticleSystem flame = childParticleSystem;

        embers = Instantiate(flame.gameObject, flame.transform.parent).GetComponent<ParticleSystem>();
        embers.name = "Brasas";
        smoke = Instantiate(flame.gameObject, flame.transform.parent).GetComponent<ParticleSystem>();
        smoke.name = "Fumaca";

        ConfigureFlame(flame);
        ConfigureEmbers(embers);
        ConfigureSmoke(smoke);
        foreach (ParticleSystem ps in new[] { flame, embers, smoke }) ps.Play();
    }

    private static void Prepare(ParticleSystem ps, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float speedMin, float speedMax)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // fica para trás: rastro
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startColor = Color.white; // a cor vem do Color over Lifetime
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0f;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.12f;

        // Partícula redonda e macia em pixel art (o material do prefab desenhava quadrados)
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Sprites;
        if (sheet.spriteCount > 0) sheet.SetSprite(0, SoftDot);
        else sheet.AddSprite(SoftDot);
    }

    private static Sprite softDot;

    /// <summary>Bolinha 12x12 com borda em degraus (pixel art), gerada uma vez.</summary>
    private static Sprite SoftDot
    {
        get
        {
            if (softDot != null) return softDot;
            const int size = 12;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float a = d < 0.55f ? 1f : d < 0.8f ? 0.75f : d < 1f ? 0.35f : 0f; // centro cheio, borda em degraus
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            softDot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            return softDot;
        }
    }

    private static Gradient Fade(params (float t, Color c)[] keys)
    {
        var g = new Gradient();
        var colors = new GradientColorKey[keys.Length];
        var alphas = new GradientAlphaKey[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            colors[i] = new GradientColorKey(keys[i].c, keys[i].t);
            alphas[i] = new GradientAlphaKey(keys[i].c.a, keys[i].t);
        }
        g.SetKeys(colors, alphas);
        return g;
    }

    private static void ColorAndSize(ParticleSystem ps, Gradient color, AnimationCurve size)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(color);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, size);
    }

    private static void ConfigureFlame(ParticleSystem ps)
    {
        Prepare(ps, 0.28f, 0.5f, 0.22f, 0.42f, 0.1f, 0.5f);
        var em = ps.emission;
        em.rateOverTime = 45f;
        em.rateOverDistance = 22f; // quanto mais rápido, mais denso o rastro
        ColorAndSize(ps, Fade((0f, new Color(1f, 0.97f, 0.7f, 1f)), (0.25f, new Color(1f, 0.75f, 0.2f, 0.95f)),
                              (0.6f, new Color(0.95f, 0.35f, 0.08f, 0.7f)), (1f, new Color(0.45f, 0.1f, 0.05f, 0f))),
                     new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.5f, 0.7f), new Keyframe(1f, 0.15f)));
    }

    private static void ConfigureEmbers(ParticleSystem ps)
    {
        Prepare(ps, 0.45f, 0.9f, 0.05f, 0.11f, 0.8f, 2.2f);
        var em = ps.emission;
        em.rateOverTime = 28f;
        em.rateOverDistance = 4f;
        var noise = ps.noise;
        noise.strength = 1.6f; // faíscas se enrolam mais que a chama
        noise.frequency = 2.2f;
        ColorAndSize(ps, Fade((0f, new Color(1f, 1f, 0.85f, 1f)), (0.4f, new Color(1f, 0.8f, 0.25f, 1f)),
                              (1f, new Color(1f, 0.35f, 0.05f, 0f))),
                     new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f)));
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sortingOrder += 2; // na frente da chama
    }

    private static void ConfigureSmoke(ParticleSystem ps)
    {
        Prepare(ps, 0.6f, 1.0f, 0.3f, 0.5f, 0.1f, 0.35f);
        var em = ps.emission;
        em.rateOverTime = 14f;
        em.rateOverDistance = 5f;
        ColorAndSize(ps, Fade((0f, new Color(0.55f, 0.42f, 0.35f, 0f)), (0.25f, new Color(0.5f, 0.42f, 0.38f, 0.2f)),
                              (1f, new Color(0.4f, 0.37f, 0.36f, 0f))),
                     new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.6f))); // a fumaça cresce
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sortingOrder -= 2; // atrás da chama
    }

    /// <summary>Explosão de faíscas e um clarão onde a bola de fogo acertou.</summary>
    public void Impact(Vector3 position)
    {
        if (childParticleSystem == null) return;
        GameObject fx = Instantiate(childParticleSystem.gameObject, position, Quaternion.identity);
        fx.name = "BolaDeFogoImpacto";
        ParticleSystem ps = fx.GetComponent<ParticleSystem>();
        Prepare(ps, 0.25f, 0.55f, 0.07f, 0.18f, 2.5f, 5.5f);
        var main = ps.main;
        main.loop = false;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 34) });
        ColorAndSize(ps, Fade((0f, new Color(1f, 1f, 0.8f, 1f)), (0.35f, new Color(1f, 0.6f, 0.15f, 0.95f)),
                              (1f, new Color(0.7f, 0.15f, 0.05f, 0f))),
                     new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
        ps.Play();

        Light2D flash = fx.AddComponent<Light2D>();
        flash.lightType = Light2D.LightType.Point;
        flash.color = new Color(1f, 0.6f, 0.2f);
        flash.pointLightOuterRadius = 3f;
        flash.pointLightInnerRadius = 0.2f;
        flash.intensity = 2.5f;
        fx.AddComponent<FireBallImpactFade>().light2D = flash;
        Destroy(fx, 1.2f);
    }

    private void Update()
    {
        if (fading) return;
        // Brilho e tamanho tremulam seguindo o mesmo campo de curl noise
        Vector2 n = CurlNoise.Sample(noiseSeed + new Vector2(Time.time * 3f, Time.time * 1.7f));
        if (childLight2D != null) childLight2D.intensity = baseLightIntensity * (1f + n.x * lightFlicker);
        transform.localScale = Vector3.one * (1f + n.y * 0.06f);
    }

    IEnumerator DestroyAfterLifetime()
    {
        yield return new WaitForSeconds(lifetime - fadeDuration);
        fading = true;
        if (embers != null) embers.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        if (smoke != null) smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);

        if (spriteRenderer != null)
        {
            float elapsedTime = 0f;
            while (elapsedTime < fadeDuration)
            {
                float t = elapsedTime / fadeDuration;
                spriteRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, Mathf.Lerp(1f, 0f, t));
                elapsedTime += Time.deltaTime;
                yield return null;
            }
        }

        if (childParticleSystem != null)
        {
            var mainModule = childParticleSystem.main;
            float initialAlpha = mainModule.startColor.color.a;

            float elapsedTime = 0f;
            while (elapsedTime < fadeDuration)
            {
                float t = elapsedTime / fadeDuration;
                Color color = mainModule.startColor.color;
                color.a = Mathf.Lerp(initialAlpha, 0f, t);
                mainModule.startColor = new ParticleSystem.MinMaxGradient(color);
                elapsedTime += Time.deltaTime;
                yield return null;
            }

            childParticleSystem.Stop();
        }

        if (childLight2D != null)
        {
            float initialIntensity = childLight2D.intensity;

            float elapsedTime = 0f;
            while (elapsedTime < fadeDuration)
            {
                float t = elapsedTime / fadeDuration;
                childLight2D.intensity = Mathf.Lerp(initialIntensity, 0f, t);
                elapsedTime += Time.deltaTime;
                yield return null;
            }

            childLight2D.intensity = 0f;
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, 0f);
        }

        Destroy(gameObject);
    }
}

/// <summary>Apaga o clarão do impacto da bola de fogo.</summary>
public class FireBallImpactFade : MonoBehaviour
{
    public Light2D light2D;
    private float t;

    private void Update()
    {
        t += Time.deltaTime;
        if (light2D != null) light2D.intensity = Mathf.Lerp(2.5f, 0f, t / 0.35f);
    }
}
