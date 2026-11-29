using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal; 

public class FireBall : MonoBehaviour
{
    [Header("Fade Out Settings")]
    public float lifetime = 5f;
    public float fadeDuration = 1f;

    [Header("Curl noise (brilho)")]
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

        noiseSeed = new Vector2(Random.value * 100f, Random.value * 100f);
        BuildTrail();
        if (childLight2D != null) baseLightIntensity = childLight2D.intensity;
        StartCoroutine(DestroyAfterLifetime());
    }

    private float baseLightIntensity;
    private bool fading;
    private Vector2 noiseSeed;

    // ------------------------------------------------------------------ rastro
    private PixelFireTrail trail;
    private ParticleSystemRenderer particleRenderer;

    /// <summary>
    /// Rastro pixelado levado por curl noise (PixelFireTrail). As partículas do prefab (macias, com
    /// transparência gradual) são desligadas; só o material e a camada delas são reaproveitados.
    /// </summary>
    private void BuildTrail()
    {
        if (childParticleSystem == null) return;
        particleRenderer = childParticleSystem.GetComponent<ParticleSystemRenderer>();
        childParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        particleRenderer.enabled = false;
        trail = PixelFireTrail.Create("RastroDeFogo", particleRenderer, transform, spriteRenderer);
    }

    private void OnDestroy()
    {
        if (trail != null) trail.StopEmitting();
    }

    /// <summary>Explosão de faíscas e um clarão onde a bola de fogo acertou.</summary>
    public void Impact(Vector3 position)
    {
        if (particleRenderer == null) return;
        PixelFireTrail burst = PixelFireTrail.Create("BolaDeFogoImpacto", particleRenderer, null);
        burst.Burst(position, 40, 6f);

        GameObject fx = new GameObject("BolaDeFogoClarao");
        fx.transform.position = position;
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

        if (trail != null) trail.StopEmitting();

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
