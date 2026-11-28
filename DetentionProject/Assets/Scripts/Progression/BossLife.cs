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
        if (!dead) GameUI.Instance.ShowBossBar(GameProgress.BossDisplayName(bossId));
    }

    private void EnsurePhysics()
    {
        if (CompareTag("Untagged")) gameObject.tag = "Enemy"; // dano por contato no player

        if (GetComponent<Collider2D>() == null)
        {
            BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                Bounds b = sr.sprite.bounds;
                box.offset = b.center;
                box.size = b.size * autoColliderScale;
            }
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
        base.TakeDamage(amount, Vector2.zero); // chefes não sofrem knockback
        GameUI.Instance.SetBossHealth(currentHealth / maxHealth);
    }

    protected override void Die()
    {
        if (dead) return;
        dead = true;

        GameProgress.SetBossDefeated(bossId);
        GameUI.Instance.HideBossBar();
        StopArenaAttacks();

        if (_collider != null) _collider.enabled = false;
        if (_animator != null && HasParameter(_animator, "Death")) _animator.SetTrigger("Death");

        GameUI.Instance.ShowMessage(
            $"{GameProgress.BossDisplayName(bossId)} foi derrotado!\nVocê obteve: {GameProgress.BossRewardName(bossId)}", 4f);

        if (endsGameOnDeath)
            GameUI.Instance.StartCoroutine(EndingAfterDelay());

        StartCoroutine(FadeOut());
    }

    private static IEnumerator EndingAfterDelay()
    {
        yield return new WaitForSeconds(4f);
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

    private static bool HasParameter(Animator animator, string name)
    {
        if (animator.runtimeAnimatorController == null) return false;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == name) return true;
        }
        return false;
    }
}
