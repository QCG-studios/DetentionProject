using System.Collections;
using UnityEngine;

public class PlayerUltimate : MonoBehaviour
{
    [Header("Fireball Settings")]
    public GameObject fireballPrefab;
    public Transform fireballSpawnPoint;
    public float fireballSpeed = 10f;
    public float cooldownTime = 5f;
    public float fadeoutDuration = 2f;

    [Header("Curl noise (trajetória)")]
    [Tooltip("Força do desvio de curl noise somado à velocidade.")]
    public float curlStrength = 2.2f;
    [Tooltip("Velocidade com que a bola de fogo percorre o campo de ruído.")]
    public float curlFrequency = 1.6f;

    private bool canCast = true;

    [Header("Input")]
    [SerializeField] private PlayerInputReader input;

    private void OnEnable()
    {
        input.UltimateEvent += OnUltimate;
    }

    private void OnDisable()
    {
        input.UltimateEvent -= OnUltimate;
    }

    private void OnUltimate()
    {
        // A bola de fogo só fica disponível com o Amuleto do Piromante (TCC 3.2.4).
        if (canCast && KeyItems.Has(KeyItem.Amulet))
        {
            StartCoroutine(CastFireball());
        }
    }

    IEnumerator CastFireball()
    {
        canCast = false;

        GameObject fireball = Instantiate(fireballPrefab, fireballSpawnPoint.position, Quaternion.identity);

        // Mouse: mira no cursor. Controle: analógico direito (ou a direção do movimento).
        PlayerMovement movement = GetComponentInParent<PlayerMovement>();
        Vector2 fallback = movement != null ? movement.LastDirection : Vector2.right;
        Vector2 direction = GamepadSupport.GetAimDirection(fireballSpawnPoint.position, fallback);

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        fireball.transform.rotation = Quaternion.Euler(0, 0, angle - 90);

        Rigidbody2D rb = fireball.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            StartCoroutine(FadeOutVelocity(rb, direction));
        }

        yield return new WaitForSeconds(cooldownTime);
        canCast = true;
    }

    IEnumerator FadeOutVelocity(Rigidbody2D rb, Vector2 initialDirection)
    {
        // Cada bola de fogo percorre um trecho diferente do campo de curl noise
        Vector2 seed = new Vector2(Random.Range(0f, 1000f), Random.Range(0f, 1000f));
        float elapsedTime = 0f;
        while (elapsedTime < fadeoutDuration && rb != null)
        {
            float t = elapsedTime / fadeoutDuration;
            Vector2 forward = initialDirection * Mathf.Lerp(fireballSpeed, 0f, t);

            // Desvio que "enrola" suavemente; cresce conforme a bola perde velocidade
            Vector2 curl = CurlNoise.Sample(seed + new Vector2(elapsedTime * curlFrequency, elapsedTime * curlFrequency * 0.37f));
            rb.velocity = forward + curl * curlStrength * Mathf.Lerp(0.4f, 1f, t);

            elapsedTime += Time.deltaTime;
            yield return null;
        }
        if (rb != null) rb.velocity = Vector2.zero;
    }
}