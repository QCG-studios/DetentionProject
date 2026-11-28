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
