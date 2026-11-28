using UnityEngine;

/// <summary>
/// Partícula simples dos efeitos dos chefes (poeira, lascas de pedra, onda de choque).
/// Anda, freia, sobe e cai num arco falso (visão de cima), muda de tamanho, some aos poucos
/// e se destrói sozinha. Criada pelo BossFx.
/// </summary>
public class BossFxParticle : MonoBehaviour
{
    public Vector2 velocity;
    public float drag = 3f;
    public float lifetime = 0.6f;
    public Vector3 startScale = Vector3.one;
    public Vector3 endScale = Vector3.one;
    [Tooltip("Velocidade inicial para cima do arco (0 = sem arco).")]
    public float jump;
    public float gravity = 18f;
    public float spin;
    [Tooltip("Parte da vida (0-1) em que começa a sumir.")]
    public float fadeStart = 0.4f;

    private SpriteRenderer sr;
    private float age;
    private float height;
    private float heightVelocity;
    private Vector2 ground;
    private float baseAlpha = 1f;

    private void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) baseAlpha = sr.color.a;
        ground = transform.position;
        heightVelocity = jump;
        transform.localScale = startScale;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        float k = lifetime > 0 ? Mathf.Clamp01(age / lifetime) : 1f;

        ground += velocity * dt;
        velocity *= Mathf.Clamp01(1f - drag * dt);

        if (jump > 0f)
        {
            heightVelocity -= gravity * dt;
            height = Mathf.Max(0f, height + heightVelocity * dt);
        }
        transform.position = new Vector3(ground.x, ground.y + height, transform.position.z);
        transform.localScale = Vector3.Lerp(startScale, endScale, 1f - (1f - k) * (1f - k));
        if (spin != 0f) transform.Rotate(0f, 0f, spin * dt);

        if (sr != null)
        {
            Color c = sr.color;
            c.a = k < fadeStart ? baseAlpha : baseAlpha * (1f - Mathf.InverseLerp(fadeStart, 1f, k));
            sr.color = c;
        }

        if (age >= lifetime) Destroy(gameObject);
    }
}
