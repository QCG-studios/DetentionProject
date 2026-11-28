using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Missão da Alice: 3 slimes surgem do chão no corredor da escola.
/// </summary>
public static class QuestSlimes
{
    private static readonly Vector2[] Offsets =
    {
        new Vector2(-3.5f, -2.5f),
        new Vector2(0.5f, -3.5f),
        new Vector2(4f, -2f),
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        EnemyLife.OnEnemyKilled -= OnEnemyKilled;
        EnemyLife.OnEnemyKilled += OnEnemyKilled;
    }

    /// <summary>Cria os slimes que faltam (também ao voltar para o corredor no meio da missão).</summary>
    public static void Spawn()
    {
        ProgressData d = GameProgress.Data;
        if (d.aliceStep != AliceStep.FightSlimes) return;

        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets == null || assets.slimePrefab == null) return;

        Scene scene = SceneManager.GetActiveScene();
        GameObject alice = null;
        foreach (QuestGiver g in Object.FindObjectsOfType<QuestGiver>())
            if (g.npc == QuestNpc.Alice) alice = g.gameObject;
        Vector3 center = alice != null ? alice.transform.position : Vector3.zero;

        int remaining = GameProgress.AliceSlimes - d.aliceSlimeKills;
        int alive = Object.FindObjectsOfType<QuestSlimeMarker>().Length;
        int toSpawn = remaining - alive;

        for (int i = 0; i < toSpawn && i < Offsets.Length; i++)
        {
            Vector3 pos = center + (Vector3)Offsets[i];
            pos.z = 0;
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                pos = new Vector3(hit.position.x, hit.position.y, 0);

            GameObject slime = Object.Instantiate(assets.slimePrefab, pos, Quaternion.identity);
            slime.name = "QuestSlime " + (i + 1);
            SceneManager.MoveGameObjectToScene(slime, scene);
            slime.AddComponent<QuestSlimeMarker>();
            EnemySpawnAnimation anim = slime.AddComponent<EnemySpawnAnimation>();
            anim.delay = 0.25f * i;
            anim.effectPrefab = assets.spawnEffectPrefab;
        }
    }

    private static void OnEnemyKilled(EnemyLife enemy)
    {
        if (enemy.GetComponent<QuestSlimeMarker>() == null) return;
        ProgressData d = GameProgress.Data;
        if (d.aliceStep != AliceStep.FightSlimes) return;

        d.aliceSlimeKills++;
        if (d.aliceSlimeKills >= GameProgress.AliceSlimes)
        {
            d.aliceStep = AliceStep.Report;
            GameUI.Instance.ShowMessage("Os slimes foram derrotados! Fale com a Alice.");
        }
        GameProgress.Save();
    }
}

/// <summary>Marca os slimes da missão da Alice.</summary>
public class QuestSlimeMarker : MonoBehaviour { }

/// <summary>
/// Animação de surgimento de inimigos: sai do chão esticando/achatando (squash &amp; stretch),
/// com um "poof" de partículas. Enquanto surge, não se move nem causa/toma dano.
/// </summary>
public class EnemySpawnAnimation : MonoBehaviour
{
    public float delay;
    public float duration = 0.7f;
    public GameObject effectPrefab;

    private Behaviour[] paused;
    private Collider2D[] colliders;
    private NavMeshAgent agent;
    private SpriteRenderer sr;
    private Vector3 baseScale;

    private void Awake()
    {
        baseScale = transform.localScale;
        sr = GetComponent<SpriteRenderer>();
        agent = GetComponent<NavMeshAgent>();
        paused = System.Array.FindAll(GetComponents<Behaviour>(), b =>
            b != this && b.enabled && (b is EnemyMovement || b is EnemyAttack));
        colliders = GetComponentsInChildren<Collider2D>();

        foreach (Behaviour b in paused) b.enabled = false;
        foreach (Collider2D c in colliders) c.enabled = false;
        if (agent != null) agent.enabled = false;

        transform.localScale = new Vector3(baseScale.x * 1.4f, 0.01f, baseScale.z);
        if (sr != null) sr.enabled = false;
    }

    private IEnumerator Start()
    {
        if (delay > 0) yield return new WaitForSeconds(delay);

        if (effectPrefab != null)
        {
            GameObject fx = Instantiate(effectPrefab, transform.position, Quaternion.identity);
            Destroy(fx, 2f);
        }
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(1.5f, 0.15f);
        if (sr != null) sr.enabled = true;

        // Sai do chão: achatado -> esticado -> volta ao normal
        Vector3 flat = new Vector3(baseScale.x * 1.4f, baseScale.y * 0.05f, baseScale.z);
        Vector3 tall = new Vector3(baseScale.x * 0.75f, baseScale.y * 1.35f, baseScale.z);
        Vector3 squash = new Vector3(baseScale.x * 1.15f, baseScale.y * 0.85f, baseScale.z);
        float a = duration * 0.45f, b = duration * 0.3f, c = duration * 0.25f;
        yield return Scale(flat, tall, a);
        yield return Scale(tall, squash, b);
        yield return Scale(squash, baseScale, c);

        transform.localScale = baseScale;
        foreach (Collider2D col in colliders) if (col != null) col.enabled = true;
        bool onNavMesh = true;
        if (agent != null)
        {
            agent.enabled = true;
            // Garante que o slime está sobre o NavMesh (senão o SetDestination dá erro todo frame)
            if (!agent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                    agent.Warp(hit.position);
                onNavMesh = agent.isOnNavMesh;
            }
        }
        foreach (Behaviour beh in paused)
            if (beh != null && (onNavMesh || !(beh is EnemyMovement))) beh.enabled = true;

        // Cena sem NavMesh (ex.: corredor da escola): persegue o player em linha reta
        if (agent == null || !onNavMesh)
        {
            if (agent != null) agent.enabled = false;
            foreach (EnemyMovement m in GetComponents<EnemyMovement>()) m.enabled = false;
            gameObject.AddComponent<SimpleChase>();
        }
        Destroy(this);
    }

    private IEnumerator Scale(Vector3 from, Vector3 to, float time)
    {
        for (float t = 0; t < time; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0, 1, t / time);
            transform.localScale = Vector3.LerpUnclamped(from, to, k);
            if (sr != null)
            {
                Color col = sr.color;
                col.a = Mathf.Clamp01(col.a + Time.deltaTime * 4f);
                sr.color = col;
            }
            yield return null;
        }
    }
}

/// <summary>
/// Perseguição simples para inimigos em cenas sem NavMesh: anda direto até o player,
/// com as mesmas variáveis de animação do EnemyMovement.
/// </summary>
public class SimpleChase : MonoBehaviour
{
    public float speed = 2.2f;
    public float chaseRadius = 12f;

    private Rigidbody2D rb;
    private Animator animator;
    private EnemyLife life;
    private Transform target;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        life = GetComponent<EnemyLife>();
    }

    private void FixedUpdate()
    {
        if (target == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            target = p != null ? p.transform : null;
            if (target == null) return;
        }

        Vector2 pos = rb != null ? rb.position : (Vector2)transform.position;
        Vector2 to = (Vector2)target.position - pos;
        bool moving = to.magnitude > 0.4f && to.magnitude < chaseRadius;
        Vector2 dir = moving ? to.normalized : Vector2.zero;

        if (moving)
        {
            Vector2 next = pos + dir * speed * Time.fixedDeltaTime;
            if (rb != null && rb.bodyType != RigidbodyType2D.Static) rb.MovePosition(next);
            else transform.position = next;

            if (Mathf.Abs(dir.x) > 0.01f)
            {
                Vector3 scale = transform.localScale;
                scale.x = Mathf.Abs(scale.x) * (dir.x > 0 ? 1 : -1);
                transform.localScale = scale;
            }
        }

        if (animator != null)
        {
            animator.SetBool("isMoving", moving);
            animator.SetFloat("Horizontal", dir.x);
            animator.SetFloat("Vertical", dir.y);
        }
    }
}
