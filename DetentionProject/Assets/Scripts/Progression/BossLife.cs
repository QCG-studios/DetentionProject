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

    public BossId Id => bossId;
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
        if (controller != null && controller.IsGuarded) WarnGuarded();
        // Golem cansado/preso (núcleo exposto) toma dano extra: é a hora de bater nele.
        if (controller != null) amount = Mathf.Max(1, Mathf.RoundToInt(amount * controller.DamageMultiplier));
        base.TakeDamage(amount, Vector2.zero); // chefes não sofrem knockback
        GameUI.Instance.SetBossHealth(currentHealth / maxHealth);
    }

    private float guardWarned = -100f;

    /// <summary>Avisa (no máximo a cada 12 s) que as abelhas estão protegendo a Rainha.</summary>
    private void WarnGuarded()
    {
        if (Time.time - guardWarned < 12f) return;
        guardWarned = Time.time;
        GameUI.Instance.ShowMessage("As abelhas estão protegendo a Rainha!\nDerrote as abelhas para o golpe valer inteiro.", 2.5f);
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

        GameUI.Instance.ShowBanner(GameProgress.BossDisplayName(bossId), bossId == BossId.QueenBee ? "foi derrotada!" : "foi derrotado!", 2.6f);
        GameAudio.BossDefeated();
        HitStop.SlowMotion(0.2f, 0.8f);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(9f, 0.8f);
        GameUI.Instance.StartCoroutine(RewardAfterDelay(GameProgress.BossReward(bossId), transform.position));

        if (endsGameOnDeath)
            GameUI.Instance.StartCoroutine(EndingAfterDelay());

        StartCoroutine(FadeOut());
    }

    /// <summary>O item do chefe aparece depois que ele some (momento de obtenção).</summary>
    private static IEnumerator RewardAfterDelay(KeyItem reward, Vector3 from)
    {
        // O item já entra no progresso agora (fechar o jogo aqui não o perde); a cena dele vem depois
        KeyItems.Grant(reward, from, false);
        yield return new WaitForSeconds(2.4f);
        KeyItems.Grant(reward, from);
    }

    private static IEnumerator EndingAfterDelay()
    {
        yield return new WaitForSeconds(3f);
        while (ItemCutscene.IsPlaying) yield return null; // cutscene do Crânio de Dragão
        yield return new WaitForSeconds(1f);
        yield return GameUI.Instance.PlayEnding();
    }

    /// <summary>
    /// Queda do chefe: estouros pelo corpo e, por tipo, o Golem desmorona em lascas, a Rainha perde
    /// altura e o Diretor queima (o mesmo fogo pixelado da bola de fogo).
    /// </summary>
    private IEnumerator FadeOut()
    {
        SpriteRenderer sr = _spriteRenderer;
        Color start = sr != null ? sr.color : Color.white;
        Vector3 origin = transform.position, scale = transform.localScale;
        Color tone = HitFx.ColorOf(this);
        PixelFireTrail fire = null;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        PlayerMovement move = p != null ? p.GetComponent<PlayerMovement>() : null;
        ParticleSystemRenderer dust = move != null && move.dust != null ? move.dust.GetComponent<ParticleSystemRenderer>() : null;
        if (bossId == BossId.Director && dust != null && sr != null)
            fire = PixelFireTrail.Create("FogoFinal", dust.sharedMaterial, sr.sortingLayerID, sr.sortingOrder + 5, gameObject.scene);

        FightCamera view = p != null ? FightCamera.Frame(p.transform, transform, Vector3.zero) : null; // a queda aparece na tela
        float duration = fadeOutDuration * 1.5f, nextBurst = 0f, fireTime = 0f;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            Bounds body = sr != null ? sr.bounds : new Bounds(origin, Vector3.one);
            if (k > 0.8f && view != null) { view.Release(); view = null; }
            if (t >= nextBurst && k < 0.85f)
            {
                nextBurst = t + 0.16f;
                Vector3 at = body.center + new Vector3(Random.Range(-0.3f, 0.3f) * body.size.x, Random.Range(-0.3f, 0.3f) * body.size.y, 0f);
                HitFx.Burst(at, tone, 14, 6f, 3f);
                GameAudio.Explosion(0.45f);
                if (bossId == BossId.Golem) BossFx.Chips(at, 8, 5f, null);
                if (bossId == BossId.Golem) BossFx.Dust(at, 4, 0.5f, 2f);
            }
            fireTime += Time.deltaTime * 170f * (1f - k);
            for (; fire != null && fireTime >= 1f; fireTime -= 1f)
            {
                Vector2 at = Random.insideUnitCircle;
                fire.Spray(body.center + new Vector3(at.x * 0.4f * body.size.x, at.y * 0.4f * body.size.y, 0f),
                               new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(1f, 3f)), Random.Range(0.4f, 0.9f), Random.Range(2f, 5f), 1f);
            }

            transform.position = origin + new Vector3(Random.Range(-0.05f, 0.05f), bossId == BossId.QueenBee ? -1.1f * k * k : 0f, 0f);
            if (bossId == BossId.Golem) transform.localScale = new Vector3(scale.x * (1f + 0.15f * k), scale.y * (1f - 0.45f * k), scale.z);
            if (sr != null) sr.color = new Color(start.r, start.g, start.b, 1f - Mathf.Clamp01((k - 0.45f) / 0.55f));
            yield return null;
        }
        if (view != null) view.Release();
        if (fire != null) fire.StopEmitting();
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
