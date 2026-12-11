using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Vida do player. Todo dano (contato, tiro, golpe direto de chefe) passa por TakeDamage, que respeita
/// uma invencibilidade só: 0,6 s depois de levar dano (o player pisca) e durante a esquiva.
/// </summary>
public class PlayerLife : MonoBehaviour, IDamageable
{
    [Header("Input")]
    public PlayerInputReader input;

    [Header("Events")]
    public GameEvent onPlayerHealthChanged;

    [Header("Health")]
    [SerializeField] private int maxHealth;

    [Header("Flash")]
    [SerializeField] private float flashDuration = 0.1f;

    public const float InvulnerableTime = 0.6f;

    private bool isDead;
    private int currentHealth;
    private float invulnerableUntil;
    private bool blinking;

    private SpriteRenderer spriteRenderer;
    private Material flashMaterial;
    private Rigidbody2D _playerRigidBody;
    private PlayerMovement movement;

    public void Awake()
    {
        _playerRigidBody = GetComponent<Rigidbody2D>();
        movement = GetComponent<PlayerMovement>();
        currentHealth = MaxHealth;
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            // Clona o material para não mexer em outros objetos
            flashMaterial = Instantiate(spriteRenderer.material);
            spriteRenderer.material = flashMaterial;
        }
    }

    /// <summary>
    /// Avisa o HUD da cena atual. Cada cena tem a sua barra de vida, que começa cheia: sem isto
    /// parecia que a vida era curada ao trocar de ambiente (a vida real não mudava).
    /// </summary>
    public void BroadcastHealth()
    {
        if (onPlayerHealthChanged != null) onPlayerHealthChanged.Raise(this, currentHealth);
    }

    /// <summary>Vida máxima: a do prefab mais a que veio dos baús.</summary>
    public int MaxHealth => maxHealth + GameProgress.Data.bonusHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDead => isDead;
    public bool IsInvulnerable => Time.time < invulnerableUntil || (movement != null && movement.IsDodging) || Loader.IsLoading;

    /// <summary>Recupera vida (café, coroa de favos). Retorna false se não curou nada.</summary>
    public bool Heal(int amount)
    {
        if (isDead || currentHealth >= MaxHealth) return false;
        currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
        onPlayerHealthChanged.Raise(this, currentHealth);
        return true;
    }

    public void TakeDamage(int damage, Vector2 knockbackDirection)
    {
        if (isDead || IsInvulnerable) return;

        invulnerableUntil = Time.time + InvulnerableTime;
        currentHealth = Mathf.Max(0, currentHealth - damage);
        HitStop.Trigger(HitStop.Heavy);
        onPlayerHealthChanged.Raise(this, currentHealth);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(7f, .25f);
        ScreenFx.Hurt();
        GameAudio.PlayerHurt();
        if (movement != null && currentHealth > 0 && knockbackDirection.sqrMagnitude > 0.01f)
            movement.Push(knockbackDirection, 0.9f, 0.12f);
        StartCoroutine(FlashEffect());

        if (Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(0.3f, 0.3f);
            Invoke(nameof(StopVibration), 0.3f);
        }

        if (currentHealth <= 0) StartCoroutine(Death());
    }

    private void Update()
    {
        bool blink = !isDead && Time.time < invulnerableUntil;
        if (blink)
        {
            blinking = true;
            SetAlpha(Mathf.Repeat(Time.time * 12f, 1f) > 0.5f ? 1f : 0.35f);
        }
        else if (blinking)
        {
            blinking = false;
            SetAlpha(1f);
        }
        // Pouca vida: a borda da tela pulsa em vermelho
        ScreenFx.LowHealth = !isDead && currentHealth <= 3 ? 1f - (currentHealth - 1) * 0.25f : 0f;
    }

    private void OnDisable() => ScreenFx.LowHealth = 0f;

    private void SetAlpha(float a)
    {
        if (spriteRenderer == null) return;
        Color c = spriteRenderer.color;
        c.a = a;
        spriteRenderer.color = c;
    }

    private IEnumerator Death()
    {
        Animator animator = GetComponent<Animator>();
        animator.SetTrigger("Death");
        isDead = true;
        input.DisablePlayerAction();
        _playerRigidBody.bodyType = RigidbodyType2D.Static;

        yield return new WaitForSeconds(2);

        // Recarrega a cena atual; o ProgressionManager chama Revive() quando ela terminar de carregar.
        ProgressionManager.RespawnAfterDeath();
    }

    /// <summary>Restaura o player depois da morte (vida, física, animação e controles).</summary>
    public void Revive()
    {
        StopAllCoroutines();
        CancelInvoke();
        StopVibration();

        currentHealth = MaxHealth;
        isDead = false;
        invulnerableUntil = 0f;

        _playerRigidBody.bodyType = RigidbodyType2D.Dynamic;
        _playerRigidBody.velocity = Vector2.zero;

        Animator animator = GetComponent<Animator>();
        if (animator != null)
        {
            animator.Rebind();
            animator.Update(0f);
        }
        if (flashMaterial != null) flashMaterial.SetFloat("_HitEffectAmount", 0f);

        onPlayerHealthChanged.Raise(this, currentHealth);
        input.EnablePlayerAction();
    }

    // Chamados pelo HitBoxDetection (hitbox filha do player)

    public void TriggerStay(Collider2D collision)
    {
        bool hurts = collision.CompareTag("Damager") ||
                     (collision.CompareTag("Enemy") && EnemyMovement.CanHurtOnContact(collision));
        if (hurts) TakeDamage(1, Away(collision));
    }

    public void TriggerEnter(Collider2D collision)
    {
        if (collision.CompareTag("EnemyBullet")) TakeDamage(1, Away(collision));
    }

    public void TriggerExit(Collider2D collision) { }

    private Vector2 Away(Collider2D from) => ((Vector2)(transform.position - from.bounds.center)).normalized;

    private IEnumerator FlashEffect()
    {
        if (flashMaterial == null) yield break;
        for (float t = 0f; t < flashDuration; t += Time.deltaTime)
        {
            flashMaterial.SetFloat("_HitEffectAmount", Mathf.Lerp(0f, 1f, t / flashDuration));
            yield return null;
        }
        flashMaterial.SetFloat("_HitEffectAmount", 0f);
    }

    private void StopVibration()
    {
        if (Gamepad.current != null) Gamepad.current.SetMotorSpeeds(0f, 0f);
    }
}
