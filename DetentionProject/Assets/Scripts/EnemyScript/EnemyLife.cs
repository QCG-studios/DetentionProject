using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class EnemyLife : MonoBehaviour, IDamageable
{
    [Header("General Settings")]
    [SerializeField] protected int maxHealth = 100;

    protected Animator _animator;

    protected float currentHealth;
    protected MaterialPropertyBlock _propertyBlock;
    protected Renderer _renderer;
    protected Collider2D _collider;
    protected Coroutine _hitEffectCoroutine;

    [Header("Flash Effect")]
    [SerializeField] protected float flashDuration = 0.1f;
    [SerializeField] protected float cooldownDuration = 0.3f;

    [Header("Knockback Settings")]
    [SerializeField] private float knockbackForce = 5f;
    [SerializeField] private float knockbackDuration = 0.2f;


    /// <summary>Disparado quando qualquer inimigo comum morre (usado pelas quests).</summary>
    public static event System.Action<EnemyLife> OnEnemyKilled;

    protected bool canTakeDamage = true;
    private int lastSwordSwing = -1;
    private bool ignoreCooldown;
    private float lastHitTime = -100f;
    private bool hitByFireball;
    private int lastFireBall;

    /// <summary>Dano da bola de fogo: mata um slime (5 de vida) de uma vez.</summary>
    public const int FireBallDamage = 5;

    /// <summary>Sem vida (morrendo).</summary>
    public bool IsDefeated => currentHealth <= 0;

    public const float HitStopDuration = HitStop.Light;
    protected bool isFlashing = false;

    protected SpriteRenderer _spriteRenderer;
    protected Rigidbody2D _rigidbody;

    protected virtual void Awake()
    {
        GetComponents();
        currentHealth = maxHealth;
        if (name.Contains("Bee") && !(this is BossLife)) FitBeeHurtbox();
    }

    /// <summary>
    /// As abelhas herdam o colisor do slime (um círculo pequeno no meio do quadro), mas o corpo
    /// delas é alto e fino (cabeça, asas e ferrão ficavam de fora). A área que toma dano passa a
    /// ser uma cápsula vertical que cobre o desenho visível (malha "Tight" do sprite).
    /// </summary>
    private void FitBeeHurtbox()
    {
        if (_spriteRenderer == null || _spriteRenderer.sprite == null) return;
        Vector2[] verts = _spriteRenderer.sprite.vertices;
        if (verts == null || verts.Length < 3) return;
        Bounds body = new Bounds(verts[0], Vector3.zero);
        foreach (Vector2 v in verts) body.Encapsulate(v);

        foreach (CircleCollider2D circle in GetComponents<CircleCollider2D>())
        {
            if (!circle.isTrigger) continue;
            CapsuleCollider2D capsule = gameObject.AddComponent<CapsuleCollider2D>();
            capsule.isTrigger = true;
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.offset = body.center;
            capsule.size = new Vector2(Mathf.Max(0.9f, body.size.x * 0.95f), body.size.y * 0.95f);
            circle.enabled = false;
            if (_collider == circle) _collider = capsule;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("AttackHitBox"))
        {
            // 1 dano por golpe de espada; golpes novos não esperam o tempo de invencibilidade
            if (lastSwordSwing == Sword.SwingId) return;
            lastSwordSwing = Sword.SwingId;

            Vector2 knockbackDirection = (transform.position - collision.transform.position).normalized;
            ignoreCooldown = true;
            TakeDamage(Sword.Damage, knockbackDirection * (Sword.IsFinisher ? 2.6f : 1.6f)); // espada empurra mais
            ignoreCooldown = false;
        }
        if (collision.CompareTag("FireBall"))
        {
            Vector2 knockbackDirection = (transform.position - collision.transform.position).normalized;
            FireBall fireball = collision.GetComponentInParent<FireBall>();
            // Cada bola acerta uma vez (mesmo com vários colisores), e não depende da invencibilidade do último golpe
            int ball = fireball != null ? fireball.GetInstanceID() : 0;
            if (ball != 0 && ball == lastFireBall) return;
            lastFireBall = ball;
            if (fireball != null && currentHealth > 0) fireball.Impact((Vector3)collision.ClosestPoint(transform.position));
            hitByFireball = true;
            ignoreCooldown = ball != 0;
            TakeDamage(FireBallDamage, knockbackDirection * 2);
            ignoreCooldown = false;
            hitByFireball = false;
        }
    }

    /// <summary>Meio do corpo (de onde saem as partículas).</summary>
    public Vector3 BodyCenter => _spriteRenderer != null ? _spriteRenderer.bounds.center : transform.position;

    protected void GetComponents()
    {
        _animator = GetComponent<Animator>();
        _renderer = GetComponent<Renderer>();
        _collider = GetComponent<Collider2D>();
        _rigidbody = GetComponent<Rigidbody2D>();

        if (_renderer != null)
        {
            _propertyBlock = new MaterialPropertyBlock();
        }

        _spriteRenderer = GetComponent<SpriteRenderer>();
    }

    /// <summary>Aumenta a vida (inimigos das áreas finais).</summary>
    public void Toughen(float multiplier)
    {
        maxHealth = Mathf.RoundToInt(maxHealth * multiplier);
        currentHealth = maxHealth;
    }

    public virtual void TakeDamage(int amount, Vector2 knockbackDirection)
    {
        if (currentHealth <= 0) return;

        // Se a rotina do flash foi interrompida (objeto desativado, StopAllCoroutines...),
        // o inimigo ficava invencível para sempre. Libera depois do tempo normal.
        if ((!canTakeDamage || isFlashing) && Time.time - lastHitTime > flashDuration + cooldownDuration + 0.25f)
        {
            canTakeDamage = true;
            isFlashing = false;
            _hitEffectCoroutine = null;
        }
        if ((!canTakeDamage || isFlashing) && !ignoreCooldown) return;
        lastHitTime = Time.time;

        currentHealth -= amount;
        bool killed = currentHealth <= 0;
        bool finisher = ignoreCooldown && !hitByFireball && Sword.IsFinisher;
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(killed ? 4f : finisher ? 3f : 2f, 0.2f);
        if (!hitByFireball) HitStop.Trigger(killed || finisher ? HitStop.Medium : HitStop.Light); // bola de fogo não tem hitstop
        HitFx.Hit(BodyCenter, knockbackDirection, HitFx.ColorOf(this), killed || finisher);
        GameAudio.EnemyHit(this, finisher);

        if (_hitEffectCoroutine == null)
        {
            _hitEffectCoroutine = StartCoroutine(HitEffect());
        }

        ApplyKnockback(knockbackDirection);
        EnemyMovement brain = GetComponent<EnemyMovement>();
        if (brain != null) brain.OnDamaged();

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    protected virtual void ApplyKnockback(Vector2 direction)
    {
        // Inimigos com NavMeshAgent: o agent sobrescreve a física, então o empurrão é feito por ele
        NavMeshAgent agent = GetComponent<NavMeshAgent>();
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            StartCoroutine(AgentKnockback(agent, direction));
            return;
        }
        if (_rigidbody == null) return;
        _rigidbody.AddForce(direction * knockbackForce, ForceMode2D.Impulse);
        StartCoroutine(ResetVelocityAfterKnockback());
    }

    private IEnumerator AgentKnockback(NavMeshAgent agent, Vector2 direction)
    {
        // Distância fixa (o knockbackForce de cada prefab é um impulso de Rigidbody, em outra escala)
        float distance = Mathf.Clamp(direction.magnitude, 0.5f, 2.6f) * 0.65f; // ~0,65 (normal) / ~1 (espada)
        SlimeMovement slime = GetComponent<SlimeMovement>();
        if (slime != null && slime.IsSlime) distance = Mathf.Min(distance * 2.4f, 3.2f); // slimes são leves: voam longe (~2,5 com a espada)
        yield return AgentPush.Push(agent, direction.normalized * distance, knockbackDuration);
    }

    private IEnumerator ResetVelocityAfterKnockback()
    {
        yield return new WaitForSeconds(knockbackDuration);
        if (_rigidbody != null)
        {
            _rigidbody.velocity = Vector2.zero;
        }
    }


    protected virtual void Die()
    {
        OnEnemyKilled?.Invoke(this);
        HitFx.Burst(BodyCenter, HitFx.ColorOf(this), 16, 5f, 2.4f);
        GameAudio.EnemyDeath(this);
        StartCoroutine(DestroyAfterSeconds(0.6f));
        _animator.SetTrigger("Death");
    }

    protected IEnumerator DestroyAfterSeconds(float seconds) 
    {
        yield return new WaitForSeconds(seconds);
        Destroy(gameObject);
    }

    protected IEnumerator HitEffect()
    {
        if (_renderer == null || _collider == null) yield break;

        isFlashing = true;
        canTakeDamage = false;

        float elapsedTime = 0f;

        _collider.enabled = false;

        while (elapsedTime < flashDuration)
        {
            float t = elapsedTime / flashDuration;
            ApplyFlashEffect(Mathf.Lerp(0f, 1f, t));
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        ApplyFlashEffect(0f);
        _collider.enabled = true;

        yield return new WaitForSeconds(cooldownDuration);

        canTakeDamage = true;
        isFlashing = false;
        _hitEffectCoroutine = null;
    }

    private void ApplyFlashEffect(float hitEffectAmount)
    {
        if (_renderer == null) return;
        _renderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetFloat("_HitEffectAmount", hitEffectAmount);
        _renderer.SetPropertyBlock(_propertyBlock);
    }

}
