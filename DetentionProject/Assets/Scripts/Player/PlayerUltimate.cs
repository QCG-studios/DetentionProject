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
        // A bola de fogo só fica disponível depois de pegar a espada.
        if (canCast && GameProgress.HasSword)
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
        float elapsedTime = 0f;
        while (elapsedTime < fadeoutDuration)
        {
            float t = elapsedTime / fadeoutDuration;
            rb.velocity = initialDirection * Mathf.Lerp(fireballSpeed, 0f, t);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        rb.velocity = Vector2.zero; 
    }
}