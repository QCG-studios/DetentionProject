using System.Collections;
using UnityEngine;

/// <summary>
/// Vida dos chefes (Abelha Rainha, Golem e Diretor). Reaproveita o EnemyLife
/// (dano da espada/bola de fogo, flash e tremida de câmera) e adiciona:
/// barra de vida no HUD, registro no progresso, item de recompensa e o final do jogo.
/// </summary>
public class BossLife : EnemyLife
{
    public class Config
    {
        public BossId id;
        public int health;
        public bool endsGame;
    }

    /// <summary>Usado pelo SceneRules para configurar o componente antes do Awake.</summary>
    public static Config PendingConfig;

    [Header("Boss")]
    [SerializeField] private BossId bossId;
    [SerializeField] private bool endsGameOnDeath;
    [Tooltip("Proporção do tamanho do sprite usada no colisor criado automaticamente.")]
    [SerializeField] private float autoColliderScale = 0.6f;
    [SerializeField] private float fadeOutDuration = 1.2f;

    private bool dead;
    private BossController controller;

    public bool IsDead => dead;
    public float Health => currentHealth;
    public float HealthFraction => maxHealth > 0 ? currentHealth / maxHealth : 0f;

    protected override void Awake()
    {
        if (PendingConfig != null)
        {
            bossId = PendingConfig.id;
            maxHealth = PendingConfig.health;
            endsGameOnDeath = PendingConfig.endsGame;
        }

        EnsurePhysics();
        base.Awake();

        if (GameProgress.IsBossDefeated(bossId))
        {
            // Chefe já derrotado: a arena fica vazia ao voltar.
            dead = true;
            StopArenaAttacks();
            gameObject.SetActive(false);
        }
    }

    private void Start()
    {
        controller = GetComponent<BossController>();
    }

    /// <summary>Ajusta o colisor criado automaticamente ao sprite atual (ex.: Diretor virando dragão).</summary>
    public void RefitColliderToSprite()
    {
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (box == null || sr == null || sr.sprite == null) return;
        FitBox(box, sr.sprite);
    }

    private void FitBox(BoxCollider2D box, Sprite sprite)
    {
        if (TryGetVisibleBounds(sprite, out Bounds body))
        {
            // Os quadros dos chefes têm muito espaço vazio (ex.: Golem 5x5, asas da Rainha).
            // A hitbox de dano cobre só o corpo visível, um pouco mais estreita que o desenho.
            box.offset = body.center;
            box.size = bossId == BossId.Golem
                ? new Vector2(body.size.x * 0.92f, body.size.y * 0.95f)
                : new Vector2(body.size.x * 0.95f, body.size.y); // Rainha e Diretor: o corpo todo, para dar para acertar
            return;
        }
        Bounds b = sprite.bounds;
        box.offset = b.center;
        box.size = b.size * autoColliderScale;
    }

    /// <summary>
    /// Caixa da parte visível do sprite: usa os vértices da malha "Tight" (que contorna os pixels
    /// opacos) em vez do retângulo do quadro inteiro.
    /// </summary>
    private static bool TryGetVisibleBounds(Sprite sprite, out Bounds bounds)
    {
        bounds = default;
        Vector2[] verts = sprite.vertices;
        if (verts == null || verts.Length < 3) return false;
        bounds = new Bounds(verts[0], Vector3.zero);
        foreach (Vector2 v in verts) bounds.Encapsulate(v);
        // Malha "FullRect": os vértices são o quadro todo, não ajudam
        return bounds.size.x < sprite.bounds.size.x * 0.98f || bounds.size.y < sprite.bounds.size.y * 0.98f;
    }

    private void EnsurePhysics()
    {
        // Dano por contato no player. O Golem não machuca só de encostar: o dano dele vem
        // dos golpes anunciados (BossController), senão bater nele de perto era sempre punido.
        if (CompareTag("Untagged") && bossId != BossId.Golem) gameObject.tag = "Enemy";

        if (GetComponent<Collider2D>() == null)
        {
            BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null) FitBox(box, sr.sprite);
        }

        if (GetComponent<Rigidbody2D>() == null)
        {
            Rigidbody2D rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.useFullKinematicContacts = true;
            rb.gravityScale = 0;
        }
    }

    public override void TakeDamage(int amount, Vector2 knockbackDirection)
    {
        if (dead) return;
        // Antes da luta começar (player longe) ou durante a troca de fase, o chefe não toma dano.
        if (controller != null && (!controller.FightStarted || controller.IsInvulnerable)) return;
        // Diretor com as escamas em brasa: o golpe ricocheteia
        if (controller != null && controller.IsShielded)
        {
            controller.OnShieldHit();
            return;
        }
        // Golem cansado/preso (núcleo exposto) toma dano extra: é a hora de bater nele.
        if (controller != null) amount = Mathf.Max(1, Mathf.RoundToInt(amount * controller.DamageMultiplier));
        base.TakeDamage(amount, Vector2.zero); // chefes não sofrem knockback
        GameUI.Instance.SetBossHealth(currentHealth / maxHealth);
    }

    /// <summary>Chefes não são empurrados (nem pela espada, nem pelo NavMeshAgent).</summary>
    protected override void ApplyKnockback(Vector2 direction) { }

    protected override void Die()
    {
        if (dead) return;
        dead = true;

        GameProgress.SetBossDefeated(bossId);
        GameUI.Instance.HideBossBar();
        if (controller != null) controller.OnBossDied();
        StopArenaAttacks();

        if (_collider != null) _collider.enabled = false;

        GameUI.Instance.ShowMessage($"{GameProgress.BossDisplayName(bossId)} foi derrotado!", 3f);
        GameUI.Instance.StartCoroutine(RewardAfterDelay(GameProgress.BossReward(bossId), transform.position));

        if (endsGameOnDeath)
            GameUI.Instance.StartCoroutine(EndingAfterDelay());

        StartCoroutine(FadeOut());
    }

    /// <summary>O item do chefe aparece depois que ele some (momento de obtenção).</summary>
    private static IEnumerator RewardAfterDelay(KeyItem reward, Vector3 from)
    {
        yield return new WaitForSeconds(1.6f);
        KeyItems.Grant(reward, from);
    }

    private static IEnumerator EndingAfterDelay()
    {
        yield return new WaitForSeconds(2f);
        while (ItemCutscene.IsPlaying) yield return null; // cutscene do Crânio de Dragão
        yield return new WaitForSeconds(1f);
        yield return GameUI.Instance.PlayEnding();
    }

    private IEnumerator FadeOut()
    {
        SpriteRenderer sr = _spriteRenderer;
        Color start = sr != null ? sr.color : Color.white;
        for (float t = 0; t < fadeOutDuration; t += Time.deltaTime)
        {
            if (sr != null) sr.color = new Color(start.r, start.g, start.b, 1 - t / fadeOutDuration);
            yield return null;
        }
        gameObject.SetActive(false);
    }

    /// <summary>Desliga os atiradores e invocadores da arena e limpa os lacaios/projéteis.</summary>
    private void StopArenaAttacks()
    {
        foreach (RangedEnemyAttack shooter in FindObjectsOfType<RangedEnemyAttack>())
        {
            if (shooter.gameObject.scene == gameObject.scene) shooter.enabled = false;
        }
        foreach (RandomSpawner spawner in FindObjectsOfType<RandomSpawner>())
        {
            if (spawner.gameObject.scene == gameObject.scene) spawner.gameObject.SetActive(false);
        }

        foreach (GameObject bullet in GameObject.FindGameObjectsWithTag("EnemyBullet"))
            Destroy(bullet);

        foreach (EnemyLife enemy in FindObjectsOfType<EnemyLife>())
        {
            if (enemy != this && !(enemy is Dummy)) Destroy(enemy.gameObject);
        }
    }

}
