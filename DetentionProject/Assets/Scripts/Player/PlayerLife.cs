using System;
using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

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

    private bool isInTrigger = false;

    private bool isDead = false;

    private int currentHealth = 0;
    private bool canTakeDamage = true;
    private float bulletSafeUntil;
    private Collider2D contactCollider;

    private SpriteRenderer spriteRenderer;
    private Material flashMaterial;

    private Rigidbody2D _playerRigidBody;



    public void Awake()
    {
        _playerRigidBody = GetComponent<Rigidbody2D>();
        currentHealth = maxHealth;
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            // Clone o material para evitar alterações em outros objetos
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

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDead => isDead;

    /// <summary>Recupera vida (café, coroa de favos). Retorna false se não curou nada.</summary>
    public bool Heal(int amount)
    {
        if (isDead || currentHealth >= maxHealth) return false;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        onPlayerHealthChanged.Raise(this, currentHealth);
        return true;
    }

    public void TakeDamage(int damage, Vector2 knockbackDirection)
    {
        if (isDead) return; 

        currentHealth -= damage;
        HitStop.Trigger(EnemyLife.HitStopDuration); // hitstop curto ao sofrer dano
        onPlayerHealthChanged.Raise(this, currentHealth);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(6f, .2f);
        StartCoroutine(FlashEffect());

        if (Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(0.3f, 0.3f);
            Invoke(nameof(StopVibration), 0.3f);
        }

        if (currentHealth <= 0 && !isDead)
        {
            StartCoroutine(Death());
        }
    }

    private IEnumerator Death()
    {
        Animator animator = GetComponent<Animator>();
        animator.SetTrigger("Death");
        isDead = true;
        canTakeDamage = false;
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

        currentHealth = maxHealth;
        isDead = false;
        canTakeDamage = true;
        isInTrigger = false;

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

    public void TriggerStay(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Damager") && canTakeDamage && !isDead)
        {
            if (!isInTrigger)
            {
                StartCoroutine(DamageCooldown());
            }
        }
        if (collision.gameObject.CompareTag("Enemy") && canTakeDamage && !isDead && EnemyMovement.CanHurtOnContact(collision))
        {
            contactCollider = collision;
            if (!isInTrigger)
            {
                StartCoroutine(DamageCooldown());
            }
        }
    }

    public void TriggerEnter(Collider2D collision) {
        // Depois de levar um tiro, meio segundo sem levar outro (numa rajada, vários acertavam no mesmo quadro)
        if (collision.gameObject.CompareTag("EnemyBullet") && canTakeDamage && !isDead && Time.time >= bulletSafeUntil)
        {
            bulletSafeUntil = Time.time + 0.5f;
            TakeDamage(1,Vector2.zero);
        }
    }

    public void TriggerExit(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Damager") ||
            collision.gameObject.CompareTag("Enemy") ||
            collision.gameObject.CompareTag("EnemyBullet"))
        {
            isInTrigger = false;

        }
    }

    private IEnumerator DamageCooldown()
    {
        isInTrigger = true;

        while (isInTrigger && canTakeDamage && !isDead)
        {
            // Contato que deixou de machucar (inimigo parou de avançar): o dano contínuo para
            if (contactCollider != null && contactCollider.CompareTag("Enemy") && !EnemyMovement.CanHurtOnContact(contactCollider))
            {
                isInTrigger = false;
                break;
            }
            TakeDamage(1, Vector2.zero);
            canTakeDamage = false;

            yield return new WaitForSeconds(0.3f);
            canTakeDamage = true;

            if (!isInTrigger || isDead)
            {
                break; 
            }
        }

        isInTrigger = false;
    }



    private IEnumerator FlashEffect()
    {
        if (flashMaterial != null)
        {
            float elapsedTime = 0f;

            while (elapsedTime < flashDuration)
            {
                float t = elapsedTime / flashDuration;
                flashMaterial.SetFloat("_HitEffectAmount", Mathf.Lerp(0f, 1f, t));
                elapsedTime += Time.deltaTime;
                yield return null;
            }

            flashMaterial.SetFloat("_HitEffectAmount", 0f);
        }
    }
    void StopVibration()
    {
        if (Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(0f, 0f); // Para os motores
        }
    }
}
