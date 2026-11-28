using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Padrões de ataque roteirizados dos chefes (TCC 3.4.16: "as batalhas contra eles são
/// roteirizadas, seguindo padrões pré-definidos").
///
/// Reaproveita o que já existe nas cenas: o projétil e os pontos dos BulletSpawners
/// (RangedEnemyAttack) e os lacaios do MinionSpawner (RandomSpawner). Os spawners
/// antigos são desligados e passam a ser usados pelo padrão de ataque.
///
/// Abelha Rainha: voa ao redor do player, leque de ferrões, investida e invoca Abelhas Soldado.
/// Golem: anda devagar pelo NavMesh; golpe pesado no chão, arremesso de pedra, chuva de pedras
///        e investida, sempre anunciados (carrega o golpe). Depois do golpe pesado, da chuva e
///        da investida que erra ele fica cansado/preso com o núcleo exposto (toma dano dobrado).
/// Diretor: fase humana (teletransporte + bolas de fogo + caveiras); abaixo de 50% vira dragão
///          (rajadas circulares, espiral de fogo, investida e mais caveiras).
/// </summary>
[RequireComponent(typeof(BossLife))]
public class BossController : MonoBehaviour
{
    [SerializeField] private BossId bossId;
    [Tooltip("Distância do player para a luta começar.")]
    [SerializeField] private float aggroDistance = 13f;
    [Tooltip("Raio, a partir da posição inicial, em que o chefe pode se mover.")]
    [SerializeField] private float moveRadius = 5f;
    [SerializeField] private int maxMinions = 4;

    private BossLife life;
    private SpriteRenderer sr;
    private Transform player;
    private Vector3 home;
    private GameObject bulletPrefab;
    private readonly List<Transform> shootPoints = new List<Transform>();
    private readonly List<GameObject> minionPrefabs = new List<GameObject>();
    private readonly List<GameObject> minions = new List<GameObject>();
    private bool phaseTwo;
    private bool fightStarted;
    private Color baseColor = Color.white;

    public bool IsInvulnerable { get; private set; }
    public bool FightStarted => fightStarted;
    /// <summary>Encostar no chefe machuca? (Rainha: só durante a investida; o Golem nunca, só pelos golpes.)</summary>
    public bool DealsContactDamage => bossId != BossId.QueenBee || Time.time < queenContactUntil;
    private float queenContactUntil;
    /// <summary>Contadores do teste automático.</summary>
    public static readonly int[] GolemAttackCounts = new int[4];
    public static int TiredCount;
    private int queenAttacksSinceTired;

    /// <summary>Multiplicador do dano recebido (Golem cansado toma dano dobrado).</summary>
    public float DamageMultiplier => damageMultiplier;

    public void Configure(BossId id, float aggro, float radius, int minionCap)
    {
        bossId = id;
        aggroDistance = aggro;
        moveRadius = radius;
        maxMinions = minionCap;
    }

    private void Awake()
    {
        life = GetComponent<BossLife>();
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) baseColor = sr.color;
        home = transform.position;
        CollectSceneAttacks();
    }

    /// <summary>Pega projétil/pontos/lacaios dos spawners da cena e desliga os spawners antigos.</summary>
    private void CollectSceneAttacks()
    {
        foreach (RangedEnemyAttack shooter in FindObjectsOfType<RangedEnemyAttack>(true))
        {
            if (shooter.gameObject.scene != gameObject.scene) continue;
            if (bulletPrefab == null) bulletPrefab = shooter.BulletPrefab;
            shootPoints.Add(shooter.SpawnPoint);
            shooter.enabled = false;
        }
        foreach (RandomSpawner spawner in FindObjectsOfType<RandomSpawner>(true))
        {
            if (spawner.gameObject.scene != gameObject.scene) continue;
            if (spawner.Prefabs != null)
                foreach (GameObject p in spawner.Prefabs)
                    if (p != null && !minionPrefabs.Contains(p)) minionPrefabs.Add(p);
            spawner.gameObject.SetActive(false);
        }
    }

    private void Start()
    {
        // Configure() roda depois do Awake: só aqui o bossId já está certo.
        if (bossId == BossId.Golem) SetupGolem();
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        if (bossId == BossId.QueenBee)
        {
            ProgressionAssets assets = ProgressionAssets.Instance;
            if (assets != null && assets.queenMinionPrefab != null)
            {
                minionPrefabs.Clear();
                minionPrefabs.Add(assets.queenMinionPrefab);
            }
        }

        // Espera o player chegar perto
        while (!fightStarted)
        {
            FindPlayer();
            if (player != null && Vector2.Distance(player.position, transform.position) <= aggroDistance)
                fightStarted = true;
            yield return new WaitForSeconds(0.2f);
        }

        GameUI.Instance.ShowBossBar(GameProgress.BossDisplayName(bossId));
        GameUI.Instance.ShowMessage(IntroText(), 2.5f);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(4f, 0.6f);
        yield return new WaitForSeconds(1.5f);

        while (!life.IsDead)
        {
            FindPlayer();
            if (player == null) { yield return null; continue; }

            if (!phaseTwo && life.HealthFraction <= 0.5f)
            {
                phaseTwo = true;
                yield return PhaseTransition();
                continue;
            }

            switch (bossId)
            {
                case BossId.QueenBee: yield return QueenBeeTurn(); break;
                case BossId.Golem: yield return GolemTurn(); break;
                case BossId.Director: yield return DirectorTurn(); break;
            }
        }
    }

    private string IntroText()
    {
        switch (bossId)
        {
            case BossId.QueenBee: return "A Abelha Rainha protege a floresta!";
            case BossId.Golem: return "O Golem Guardião despertou!";
            default: return "O Diretor: \"Você não deveria estar aqui, aluno.\"";
        }
    }

    #region turns
    private IEnumerator QueenBeeTurn()
    {
        yield return FlyNearPlayer(phaseTwo ? 0.7f : 1f);
        queenAttacksSinceTired++;

        int roll = Random.Range(0, 3);
        if (roll == 0)
        {
            int volleys = phaseTwo ? 3 : 2;
            for (int i = 0; i < volleys; i++)
            {
                yield return Telegraph(0.3f);
                FireFan(transform.position, phaseTwo ? 7 : 5, 50f, 8f);
                yield return new WaitForSeconds(0.45f);
            }
        }
        else if (roll == 1)
        {
            yield return Telegraph(0.6f);
            queenContactUntil = Time.time + 0.65f; // a investida machuca quem encostar
            yield return Dash(phaseTwo ? 17f : 13f, 0.55f);
            queenContactUntil = 0f;
            // Depois da investida ela fica tonta: hora de bater
            yield return QueenTired(phaseTwo ? 1.5f : 2.1f);
        }
        else
        {
            yield return Telegraph(0.5f);
            Summon(phaseTwo ? 3 : 2);
            FireRadial(transform.position, 10, 6f, Random.Range(0f, 36f));
        }

        // Mesmo sem investida, de tempos em tempos ela cansa
        if (queenAttacksSinceTired >= 3) yield return QueenTired(phaseTwo ? 1.3f : 1.8f);

        yield return new WaitForSeconds(phaseTwo ? 0.6f : 1f);
    }

    /// <summary>
    /// Rainha cansada: para no ar meio baixa, escurece, ganha estrelinhas e toma dano dobrado.
    /// </summary>
    private IEnumerator QueenTired(float duration)
    {
        TiredCount++;
        queenAttacksSinceTired = 0;
        damageMultiplier = 2f;
        Vector3 rest = transform.position;

        GameObject stars = new GameObject("EstrelasRainha");
        stars.transform.SetParent(transform, false);
        float top = sr != null && sr.sprite != null ? sr.sprite.bounds.max.y : 2f;
        stars.transform.localPosition = new Vector3(0f, top * 0.9f, 0f);
        SpriteRenderer[] stars2 = new SpriteRenderer[3];
        for (int i = 0; i < stars2.Length; i++)
            stars2[i] = BossFx.MakeSprite("Estrela", BossFx.Star, stars.transform.position, new Color(1f, 0.92f, 0.35f), "Player",
                                          (sr != null ? sr.sortingOrder : 0) + 6, stars.transform);

        Color tired = new Color(0.6f, 0.58f, 0.75f, baseColor.a);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (life.IsDead) break;
            float sink = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / 0.3f));
            transform.position = rest + new Vector3(0f, -0.35f * sink + Mathf.Sin(t * 5f) * 0.08f, 0f);
            if (sr != null) sr.color = Color.Lerp(baseColor, tired, sink);
            for (int i = 0; i < stars2.Length; i++)
            {
                float a = t * 4f + i * Mathf.PI * 2f / stars2.Length;
                if (stars2[i] != null) stars2[i].transform.localPosition = new Vector3(Mathf.Cos(a) * 0.9f, Mathf.Sin(a) * 0.3f, 0f);
            }
            yield return null;
        }
        Destroy(stars);
        damageMultiplier = 1f;
        if (sr != null) sr.color = baseColor;
        transform.position = rest;
    }

    private IEnumerator DirectorTurn()
    {
        if (!phaseTwo)
        {
            yield return Teleport();
            for (int i = 0; i < 3; i++)
            {
                yield return Telegraph(0.25f);
                FireFan(transform.position, 3, 30f, 7.5f);
                yield return new WaitForSeconds(0.35f);
            }
            if (Random.value < 0.5f) Summon(2);
            yield return new WaitForSeconds(1.1f);
            yield break;
        }

        int roll = Random.Range(0, 3);
        if (roll == 0)
        {
            // Espiral de fogo
            float angle = Random.Range(0f, 360f);
            for (int i = 0; i < 14; i++)
            {
                FireRadial(transform.position, 4, 6.5f, angle);
                angle += 13f;
                yield return new WaitForSeconds(0.15f);
            }
        }
        else if (roll == 1)
        {
            yield return Telegraph(0.6f);
            yield return Dash(15f, 0.6f);
            FireRadial(transform.position, 12, 6f, 0f);
        }
        else
        {
            yield return Telegraph(0.5f);
            Summon(3);
            for (int i = 0; i < 2; i++)
            {
                FireFan(transform.position, 5, 45f, 8f);
                yield return new WaitForSeconds(0.5f);
            }
        }
        yield return new WaitForSeconds(0.8f);
    }

    private IEnumerator PhaseTransition()
    {
        IsInvulnerable = true;
        if (bossId == BossId.Director)
        {
            GameUI.Instance.ShowMessage("O Diretor revela sua verdadeira forma!", 2.5f);
            Animator anim = GetComponent<Animator>();
            if (anim != null) anim.SetTrigger("Death"); // no Animator do Diretor, "Death" leva à forma de dragão
            if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(10f, 1f);
            yield return new WaitForSeconds(1.5f);
            life.RefitColliderToSprite();
        }
        else
        {
            GameUI.Instance.ShowMessage(GameProgress.BossDisplayName(bossId) + " está furioso!", 2f);
            if (bossId == BossId.Golem) yield return GolemRage();
            else yield return Telegraph(1f, true);
        }
        IsInvulnerable = false;
    }
    #endregion

    #region movement
    private void FindPlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy) return;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        player = p != null ? p.transform : null;
    }

    private Vector3 ClampHome(Vector3 pos)
    {
        Vector3 offset = pos - home;
        offset.z = 0;
        if (offset.magnitude > moveRadius) offset = offset.normalized * moveRadius;
        return home + offset;
    }

    private IEnumerator MoveTo(Vector3 target, float speed, float maxTime)
    {
        target = ClampHome(target);
        float t = 0;
        while (t < maxTime && Vector2.Distance(transform.position, target) > 0.1f && !life.IsDead)
        {
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            Face(target);
            t += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator FlyNearPlayer(float duration)
    {
        Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(3f, 5f);
        Vector3 target = player.position + (Vector3)offset;
        yield return MoveTo(target, 7f, duration);
    }

    private IEnumerator Dash(float speed, float duration)
    {
        Vector3 dir = (player.position - transform.position);
        dir.z = 0;
        dir.Normalize();
        yield return MoveTo(transform.position + dir * speed * duration, speed, duration);
    }

    private IEnumerator Teleport()
    {
        yield return Fade(1f, 0f, 0.3f);
        Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(4f, 6f);
        transform.position = ClampHome(player.position + (Vector3)offset);
        yield return Fade(0f, 1f, 0.3f);
    }

    private void Face(Vector3 target)
    {
        if (sr == null) return;
        float dx = target.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.2f) sr.flipX = dx < 0;
    }
    #endregion

    #region attacks
    private IEnumerator Telegraph(float duration, bool shake = false)
    {
        Vector3 baseScale = transform.localScale;
        float t = 0;
        while (t < duration && !life.IsDead)
        {
            float k = Mathf.PingPong(t * 8f, 1f);
            if (sr != null) sr.color = Color.Lerp(baseColor, new Color(1f, 0.35f, 0.35f, baseColor.a), k);
            if (shake) transform.localScale = baseScale * (1f + 0.06f * k);
            t += Time.deltaTime;
            yield return null;
        }
        if (sr != null) sr.color = baseColor;
        transform.localScale = baseScale;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (sr == null) yield break;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            Color c = sr.color;
            c.a = Mathf.Lerp(from, to, t / duration);
            sr.color = c;
            yield return null;
        }
        Color end = sr.color;
        end.a = to;
        sr.color = end;
    }

    private void FireFan(Vector3 origin, int count, float spreadDegrees, float speed)
    {
        if (player == null) return;
        Vector2 toPlayer = (player.position - origin);
        float baseAngle = Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float a = count == 1 ? baseAngle : baseAngle - spreadDegrees / 2f + spreadDegrees * i / (count - 1);
            Fire(origin, a, speed);
        }
    }

    private void FireRadial(Vector3 origin, int count, float speed, float startAngle)
    {
        for (int i = 0; i < count; i++) Fire(origin, startAngle + 360f * i / count, speed);
    }

    private void FireAt(Vector3 origin, Vector3 target, float speed)
    {
        Vector2 d = target - origin;
        Fire(origin, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, speed);
    }

    private void Fire(Vector3 origin, float angleDegrees, float speed)
    {
        if (bulletPrefab == null) return;
        Vector2 dir = new Vector2(Mathf.Cos(angleDegrees * Mathf.Deg2Rad), Mathf.Sin(angleDegrees * Mathf.Deg2Rad));
        GameObject b = Instantiate(bulletPrefab, origin + (Vector3)(dir * 0.8f), Quaternion.identity);
        EnemyBullet eb = b.GetComponent<EnemyBullet>();
        if (eb != null) eb.Launch(dir, speed);
    }

    private void Summon(int count)
    {
        minions.RemoveAll(m => m == null);
        if (minionPrefabs.Count == 0) return;

        for (int i = 0; i < count && minions.Count < maxMinions; i++)
        {
            Vector3 pos = transform.position + (Vector3)(Random.insideUnitCircle.normalized * Random.Range(2f, 4f));
            pos.z = 0;
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                pos = new Vector3(hit.position.x, hit.position.y, 0);
            else
                continue; // sem NavMesh por perto: o lacaio ficaria travado

            GameObject prefab = minionPrefabs[Random.Range(0, minionPrefabs.Count)];
            minions.Add(Instantiate(prefab, pos, Quaternion.identity));
        }
    }
    #endregion

    #region golem
    // ---------------------------------------------------------------------------------------
    // Golem Guardião: "golpes físicos de grande intensidade, em movimentos lentos, e atira pedras".
    // Todo ataque é carregado com aviso claro (área no chão, mira, sombra das pedras) e os
    // golpes grandes deixam o Golem cansado/preso por um tempo: é a janela para bater nele.
    // ---------------------------------------------------------------------------------------

    /// <summary>Aviso de área no chão (borda + preenchimento que enche durante a carga + luz).</summary>
    private class GroundWarning
    {
        public GameObject root;
        public SpriteRenderer ring;
        public SpriteRenderer fill;
        public Light2D light;
        public float radius;
    }

    private static readonly Color GlowOrange = new Color(1f, 0.5f, 0.2f);
    private static readonly Color GlowRed = new Color(1f, 0.22f, 0.12f);
    private static readonly Color CoreBlue = new Color(0.4f, 0.85f, 1f);
    private static readonly Color WarnColor = new Color(1f, 0.28f, 0.15f);

    private const float GolemChestHeight = 1.1f;   // peito em relação ao pivô (que fica nos pés)
    private const float GolemSlamDamageRadiusBonus = 0.15f;

    private NavMeshAgent agent;
    private PlayerLife playerLife;
    private Light2D golemGlow;      // brilho de "carregando o golpe"
    private Light2D golemCore;      // núcleo exposto quando cansado
    private SpriteRenderer coreSprite;
    private Sprite rockSprite;
    private readonly List<GameObject> golemFx = new List<GameObject>();
    private Vector3 baseScale = Vector3.one;
    private bool planted;
    private Vector3 anchor;
    private float damageMultiplier = 1f;
    private int lastGolemAttack = -1;

    /// <summary>O Golem pode andar um pouco mais que o raio padrão (a arena é grande).</summary>
    private float GolemLeash => Mathf.Max(moveRadius, 10f);
    private bool AgentReady => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
    private float IdleGlow => phaseTwo ? 0.6f : 0f;
    private Color IdleGlowColor => phaseTwo ? GlowRed : GlowOrange;

    private void SetupGolem()
    {
        baseScale = transform.localScale;

        agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            // Mesma configuração 2D dos outros inimigos (NavMeshPlus)
            agent.updateRotation = false;
            agent.updateUpAxis = false;
            agent.baseOffset = 0f;   // o pivô do sprite já é o pé do Golem
            agent.radius = 1.1f;
            agent.height = 2f;
            agent.acceleration = 20f;
            agent.angularSpeed = 0f;
            agent.stoppingDistance = 0.2f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;

            if (agent.enabled && !agent.isOnNavMesh)
            {
                // ligou antes do NavMeshSurface: religa para ele achar a malha
                agent.enabled = false;
                agent.enabled = true;
            }
            if (agent.isActiveAndEnabled && NavMesh.SamplePosition(home, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
                home = hit.position;
            }
            if (!AgentReady) Debug.LogWarning("Golem fora do NavMesh: vai andar sem pathfinding.");
        }

        golemGlow = MakeGolemLight("BrilhoDoGolpe", GlowOrange, 3f);
        golemCore = MakeGolemLight("Nucleo", CoreBlue, 2.4f);
        coreSprite = BossFx.MakeSprite("NucleoExposto", BossFx.SoftDisc, golemCore.transform.position,
                                       new Color(CoreBlue.r, CoreBlue.g, CoreBlue.b, 0f),
                                       "Player", (sr != null ? sr.sortingOrder : 0) + 1, golemCore.transform);
        if (sr != null) coreSprite.sortingLayerID = sr.sortingLayerID;
        coreSprite.transform.localScale = Vector3.one * 0.9f;

        if (bulletPrefab != null)
        {
            SpriteRenderer rockRenderer = bulletPrefab.GetComponentInChildren<SpriteRenderer>(true);
            if (rockRenderer != null) rockSprite = rockRenderer.sprite;
        }
    }

    private Light2D MakeGolemLight(string name, Color color, float radius)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, GolemChestHeight, 0f);
        return BossFx.AddLight(go, color, 0f, radius);
    }

    private void CleanupGolem()
    {
        damageMultiplier = 1f;
        foreach (GameObject go in golemFx)
            if (go != null) Destroy(go);
        golemFx.Clear();
        if (golemGlow != null) Destroy(golemGlow.gameObject);
        if (golemCore != null) Destroy(golemCore.gameObject);
        if (planted) transform.position = anchor;
        transform.localScale = baseScale;
        if (AgentReady)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }
    }

    // Saquinho embaralhado: os 4 golpes aparecem todos antes de repetir (antes, perto do player,
    // ele só usava o golpe pesado). Conta os golpes para cansar de vez em quando, não sempre.
    private readonly List<int> golemBag = new List<int>();
    private int attacksSinceTired;

    private int NextGolemAttack(float distance)
    {
        if (golemBag.Count == 0)
        {
            golemBag.AddRange(new[] { 0, 1, 2, 3 });
            for (int i = golemBag.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (golemBag[i], golemBag[j]) = (golemBag[j], golemBag[i]);
            }
        }
        int pick = 0;
        // Golpe pesado precisa do player perto; longe, usa outro do saquinho
        if (distance > 5f)
            for (int i = 0; i < golemBag.Count; i++) if (golemBag[i] != 0) { pick = i; break; }
        int attack = golemBag[pick];
        golemBag.RemoveAt(pick);
        lastGolemAttack = attack;
        GolemAttackCounts[attack]++;
        attacksSinceTired++;
        return attack;
    }

    /// <summary>Já fez golpes suficientes para cansar? (janela de vulnerabilidade menos frequente)</summary>
    private bool ShouldTire()
    {
        if (attacksSinceTired < (phaseTwo ? 4 : 3)) return false;
        attacksSinceTired = 0;
        return true;
    }

    private IEnumerator GolemTurn()
    {
        yield return GolemApproach(phaseTwo ? 2.2f : 3f, 3.4f);
        if (life.IsDead || player == null) yield break;

        float dist = Vector2.Distance(transform.position, player.position);
        int attack = NextGolemAttack(dist);

        switch (attack)
        {
            case 0: yield return GolemSlam(false); break;
            case 1: yield return GolemThrow(); break;
            case 2: yield return GolemRockRain(); break;
            default: yield return GolemCharge(); break;
        }
        if (life.IsDead) yield break;

        Unplant();
        yield return new WaitForSeconds(phaseTwo ? 0.35f : 0.6f);
    }

    // ----- movimento -----------------------------------------------------------------------

    /// <summary>Anda devagar até o player pelo NavMesh, com passos pesados.</summary>
    private IEnumerator GolemApproach(float maxTime, float stopDistance)
    {
        Unplant();
        float speed = phaseTwo ? 2f : 1.4f;
        const float stepTime = 0.55f;
        float t = 0f, step = 0f, repath = 0f;
        while (t < maxTime && player != null && !life.IsDead)
        {
            if (Vector2.Distance(transform.position, player.position) <= stopDistance) break;

            Vector3 target = ClampGolemTarget(player.position);
            if (t > 0.6f && Vector2.Distance(transform.position, target) < 0.35f) break; // no limite da arena

            if (AgentReady)
            {
                agent.speed = speed;
                agent.isStopped = false;
                repath -= Time.deltaTime;
                if (repath <= 0f)
                {
                    agent.SetDestination(target);
                    repath = 0.2f;
                }
            }
            else
            {
                Vector3 next = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
                next.z = transform.position.z;
                transform.position = next;
            }
            Face(player.position);

            // Passos pesados: balanço do corpo, poeira e uma tremidinha a cada passo
            step += Time.deltaTime;
            float s = 1f - Mathf.Abs(Mathf.Sin(step / stepTime * Mathf.PI));
            transform.localScale = new Vector3(baseScale.x * (1f + 0.025f * s), baseScale.y * (1f - 0.045f * s), baseScale.z);
            if (step >= stepTime)
            {
                step -= stepTime;
                GolemStep();
            }

            t += Time.deltaTime;
            yield return null;
        }
        StopGolemAgent();
        transform.localScale = baseScale;
    }

    private void GolemStep()
    {
        float side = Random.value < 0.5f ? -1f : 1f;
        BossFx.Dust(transform.position + new Vector3(0.7f * side, -0.55f, 0f), 2, 0.2f, 1.2f);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(1f, 0.08f);
    }

    private Vector3 ClampGolemTarget(Vector3 pos)
    {
        Vector3 offset = pos - home;
        offset.z = 0f;
        if (offset.magnitude > GolemLeash) offset = offset.normalized * GolemLeash;
        Vector3 target = home + offset;
        if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMesh.AllAreas)) target = hit.position;
        return target;
    }

    private void StopGolemAgent()
    {
        if (!AgentReady) return;
        agent.isStopped = true;
        agent.ResetPath();
        agent.velocity = Vector3.zero;
    }

    /// <summary>Para no lugar: a partir daqui o corpo é animado em volta da âncora (tremer, subir, afundar).</summary>
    private void Plant()
    {
        if (planted) return;
        StopGolemAgent();
        planted = true;
        anchor = transform.position;
        if (agent != null) agent.updatePosition = false;
    }

    /// <summary>Volta a andar pelo NavMesh a partir da âncora (que pode ter mudado na investida).</summary>
    private void Unplant()
    {
        if (!planted) return;
        planted = false;
        transform.localScale = baseScale;
        transform.position = anchor;
        if (agent != null && agent.isActiveAndEnabled)
        {
            agent.updatePosition = true;
            if (NavMesh.SamplePosition(anchor, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
                transform.position = hit.position;
            }
        }
    }

    /// <summary>Pose do corpo parado: deslocamento em volta da âncora e esticar/achatar (a partir dos pés).</summary>
    private void Pose(Vector3 offset, float stretchY, float stretchX)
    {
        transform.position = anchor + offset;
        transform.localScale = new Vector3(baseScale.x * stretchX, baseScale.y * stretchY, baseScale.z);
    }

    private void Tint(Color c)
    {
        if (sr == null) return;
        c.a = sr.color.a;
        sr.color = c;
    }

    private void Glow(float intensity, float radius, Color color)
    {
        if (golemGlow == null) return;
        golemGlow.intensity = intensity;
        golemGlow.pointLightOuterRadius = radius;
        golemGlow.color = color;
    }

    private void IdleLook()
    {
        Tint(baseColor);
        Glow(IdleGlow, 2.5f, IdleGlowColor);
    }

    // ----- dano no player ------------------------------------------------------------------

    private bool PlayerWithin(Vector3 center, float radius)
    {
        if (player == null) return false;
        Vector2 d = player.position - center;
        return d.magnitude <= radius + GolemSlamDamageRadiusBonus;
    }

    private void HurtPlayer(int amount, Vector3 from)
    {
        if (player == null) return;
        if (playerLife == null || playerLife.gameObject != player.gameObject) playerLife = player.GetComponent<PlayerLife>();
        if (playerLife == null || playerLife.IsDead) return;
        playerLife.TakeDamage(amount, ((Vector2)(player.position - from)).normalized);
    }

    // ----- avisos e efeitos ----------------------------------------------------------------

    private GroundWarning SpawnWarning(Vector3 center, float radius)
    {
        GroundWarning w = new GroundWarning { radius = radius };
        w.root = new GameObject("AvisoDoGolpe");
        w.root.transform.position = new Vector3(center.x, center.y, 0f);
        golemFx.Add(w.root);

        w.fill = BossFx.MakeSprite("Carga", BossFx.Disc, center, new Color(WarnColor.r, WarnColor.g, WarnColor.b, 0.25f),
                                   BossFx.GroundLayer, 500, w.root.transform);
        w.fill.transform.localScale = Vector3.zero;
        w.ring = BossFx.MakeSprite("Borda", BossFx.Ring, center, new Color(WarnColor.r, WarnColor.g, WarnColor.b, 0.5f),
                                   BossFx.GroundLayer, 501, w.root.transform);
        w.ring.transform.localScale = Vector3.one * radius * 2f;
        w.light = BossFx.AddLight(w.root, WarnColor, 0f, radius * 1.3f);
        return w;
    }

    /// <summary>k = 0..1: o preenchimento cresce até a borda; no fim a borda pisca (vai bater!).</summary>
    private void UpdateWarning(GroundWarning w, float k)
    {
        if (w == null || w.root == null) return;
        w.fill.transform.localScale = Vector3.one * w.radius * 2f * k;
        w.fill.color = new Color(WarnColor.r, WarnColor.g, WarnColor.b, 0.22f + 0.23f * k);
        float blink = k > 0.75f && Mathf.PingPong(Time.time * 14f, 1f) > 0.5f ? 1f : 0f;
        w.ring.color = new Color(1f, WarnColor.g + 0.55f * blink, WarnColor.b + 0.4f * blink, 0.5f + 0.5f * k);
        if (w.light != null) w.light.intensity = 1.4f * k;
    }

    private void DestroyFx(GameObject go)
    {
        if (go == null) return;
        golemFx.Remove(go);
        Destroy(go);
    }

    private float RockScale(float worldSize)
    {
        if (rockSprite == null) return worldSize;
        return worldSize / Mathf.Max(0.01f, Mathf.Max(rockSprite.bounds.size.x, rockSprite.bounds.size.y));
    }

    private Sprite RockOrDisc => rockSprite != null ? rockSprite : BossFx.Disc;
    private Color RockColor => rockSprite != null ? Color.white : new Color(0.45f, 0.45f, 0.5f);

    private void ImpactFx(Vector3 center, float radius, float shake, float hitStop)
    {
        ProgressionAssets sfx = ProgressionAssets.Instance;
        if (sfx != null) GameSfx.Play(radius > 1.5f ? sfx.slamSound : sfx.rockSound, radius > 1.5f ? 1f : 0.6f, 0.8f, 0.95f);
        BossFx.Shockwave(center, radius * 1.1f, new Color(1f, 0.85f, 0.65f, 0.9f), 0.35f);
        BossFx.Scorch(center, radius * 0.75f, 1.8f);
        BossFx.Dust(center, Mathf.RoundToInt(6 + radius * 4), radius * 0.6f, radius * 2.2f);
        BossFx.Chips(center, Mathf.RoundToInt(3 + radius * 2), 4.5f, rockSprite);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(shake, 0.35f);
        if (hitStop > 0f) HitStop.Trigger(hitStop);
    }

    private void FireRock(Vector3 origin, float angleDegrees, float speed, float scale)
    {
        if (bulletPrefab == null) return;
        Vector2 dir = new Vector2(Mathf.Cos(angleDegrees * Mathf.Deg2Rad), Mathf.Sin(angleDegrees * Mathf.Deg2Rad));
        GameObject b = Instantiate(bulletPrefab, origin + (Vector3)(dir * 0.8f), Quaternion.identity);
        b.transform.localScale *= scale;
        EnemyBullet eb = b.GetComponent<EnemyBullet>();
        if (eb != null)
        {
            eb.SetLaunchSound(ProgressionAssets.Instance != null ? ProgressionAssets.Instance.rockSound : null);
            eb.Launch(dir, speed);
        }
    }

    // ----- ataques -------------------------------------------------------------------------

    /// <summary>
    /// Golpe pesado: levanta os braços brilhando enquanto o círculo de aviso enche (1,1 s; 0,85 s na
    /// fase 2), desce com tudo. Só machuca dentro do círculo. Depois fica preso no chão (janela).
    /// Na fase 2 o impacto solta um anel de pedras e às vezes vem um segundo golpe (ele continua
    /// brilhando em vez de apagar: sinal de que não acabou).
    /// </summary>
    private IEnumerator GolemSlam(bool followUp)
    {
        Plant();
        if (player != null) Face(player.position);
        Vector2 dir = player != null ? (Vector2)(player.position - anchor) : Vector2.down;
        if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;
        dir.Normalize();

        float radius = phaseTwo ? 2.7f : 2.4f;
        Vector3 center = anchor + (Vector3)(dir * 1.6f);
        center.z = 0f;
        float windup = followUp ? 0.65f : (phaseTwo ? 0.85f : 1.1f);

        GroundWarning w = SpawnWarning(center, radius);
        for (float t = 0f; t < windup; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / windup;
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 1.25f));
            Vector2 shake = Random.insideUnitCircle * 0.08f * k * k;
            Pose(new Vector3(shake.x, 0.3f * rise + shake.y, 0f), 1f + 0.14f * rise, 1f - 0.06f * rise);
            Tint(Color.Lerp(baseColor, new Color(1f, 0.6f, 0.45f), k));
            Glow(2.6f * k, 2f + 2.5f * k, GlowOrange);
            UpdateWarning(w, k);
            yield return null;
        }

        // Desce com tudo
        for (float t = 0f; t < 0.07f; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / 0.07f;
            Pose(new Vector3(0f, 0.3f * (1f - k), 0f), Mathf.Lerp(1.14f, 0.9f, k), Mathf.Lerp(0.94f, 1.08f, k));
            yield return null;
        }
        DestroyFx(w.root);
        Pose(Vector3.zero, 0.84f, 1.12f);
        ImpactFx(center, radius, 9f, 0.08f);
        if (PlayerWithin(center, radius)) HurtPlayer(2, center);
        if (phaseTwo) FireRadial(center, 10, 5f, Random.Range(0f, 36f));
        Glow(3.2f, 4.5f, GlowOrange);

        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / 0.2f;
            Pose(Vector3.zero, Mathf.Lerp(0.84f, 1f, k), Mathf.Lerp(1.12f, 1f, k));
            Glow(Mathf.Lerp(3.2f, phaseTwo ? 1.6f : 0f, k), 4f, phaseTwo ? GlowRed : GlowOrange);
            yield return null;
        }

        if (phaseTwo && !followUp && player != null && Random.value < 0.35f)
        {
            yield return new WaitForSeconds(0.15f);
            if (life.IsDead || player == null) yield break;
            yield return GolemSlam(true);
            yield break;
        }

        // Punho preso no chão: às vezes ele cansa (janela para bater), às vezes já volta a lutar
        if (ShouldTire()) yield return GolemTired(phaseTwo ? 1.6f : 2.1f, false);
        else { IdleLook(); yield return new WaitForSeconds(0.45f); }
    }

    /// <summary>
    /// Cansado/preso: afunda, escurece, estrelinhas na cabeça e o núcleo azul acende no peito.
    /// Toma dano dobrado. Nos últimos 0,4 s treme para avisar que vai levantar.
    /// </summary>
    private IEnumerator GolemTired(float duration, bool stunned)
    {
        TiredCount++;
        Plant();
        damageMultiplier = 2f;
        Glow(0f, 2f, GlowOrange);
        BossFx.Dust(anchor, 6, 0.8f, 1.6f);

        // Estrelinhas girando sobre a cabeça
        int starCount = stunned ? 4 : 3;
        GameObject stars = new GameObject("Estrelas");
        stars.transform.SetParent(transform, false);
        stars.transform.localPosition = new Vector3(0f, 2.35f, 0f);
        golemFx.Add(stars);
        SpriteRenderer[] starSprites = new SpriteRenderer[starCount];
        int order = (sr != null ? sr.sortingOrder : 0) + 6;
        for (int i = 0; i < starCount; i++)
        {
            starSprites[i] = BossFx.MakeSprite("Estrela", BossFx.Star, stars.transform.position,
                                               new Color(1f, 0.92f, 0.35f), "Player", order, stars.transform);
            if (sr != null) starSprites[i].sortingLayerID = sr.sortingLayerID;
        }

        Color tiredTint = new Color(0.58f, 0.6f, 0.7f);
        float puff = 0.3f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float sink = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / 0.25f));
            float breath = Mathf.Sin(t * 5f) * 0.025f;
            Vector3 offset = new Vector3(0f, -0.12f * sink, 0f);
            if (duration - t < 0.4f) offset += (Vector3)(Random.insideUnitCircle * 0.05f); // vai levantar
            Pose(offset, 1f - 0.1f * sink + breath, 1f + 0.05f * sink);
            Tint(Color.Lerp(baseColor, tiredTint, sink));

            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7f);
            if (golemCore != null) golemCore.intensity = (1f + 0.7f * pulse) * sink;
            if (coreSprite != null) coreSprite.color = new Color(CoreBlue.r, CoreBlue.g, CoreBlue.b, (0.45f + 0.4f * pulse) * sink);

            for (int i = 0; i < starCount; i++)
            {
                if (starSprites[i] == null) continue;
                float a = t * (stunned ? 5f : 3.5f) + i * Mathf.PI * 2f / starCount;
                starSprites[i].transform.localPosition = new Vector3(Mathf.Cos(a) * 0.75f, Mathf.Sin(a) * 0.25f, 0f);
                starSprites[i].sortingOrder = order + (Mathf.Sin(a) < 0f ? 1 : -8); // passa na frente/atrás da cabeça
            }

            puff -= Time.deltaTime;
            if (puff <= 0f)
            {
                puff = 0.5f;
                BossFx.Dust(anchor + new Vector3(Random.Range(-0.9f, 0.9f), -0.5f, 0f), 1, 0.1f, 0.6f);
            }
            yield return null;
        }

        DestroyFx(stars);
        damageMultiplier = 1f;
        if (golemCore != null) golemCore.intensity = 0f;
        if (coreSprite != null) coreSprite.color = new Color(CoreBlue.r, CoreBlue.g, CoreBlue.b, 0f);

        // Levanta
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / 0.3f;
            Pose(new Vector3(0f, -0.12f * (1f - k), 0f), Mathf.Lerp(0.9f, 1f, k), Mathf.Lerp(1.05f, 1f, k));
            Tint(Color.Lerp(tiredTint, baseColor, k));
            yield return null;
        }
        Pose(Vector3.zero, 1f, 1f);
        IdleLook();
    }

    /// <summary>
    /// Arremesso: ergue uma pedra que cresce sobre a cabeça e mostra a linha de mira, que segue o
    /// player e trava (e pisca) pouco antes de jogar. Fase 2: 3 arremessos de 3 pedras em leque.
    /// </summary>
    private IEnumerator GolemThrow()
    {
        Plant();
        int throws = phaseTwo ? 3 : 2;
        int order = (sr != null ? sr.sortingOrder : 0) + 6;
        for (int i = 0; i < throws; i++)
        {
            if (life.IsDead || player == null) yield break;
            float windup = (phaseTwo ? 0.6f : 0.85f) + (i == 0 ? 0.2f : 0f);
            float lockAt = windup * 0.7f;

            SpriteRenderer rock = BossFx.MakeSprite("PedraErguida", RockOrDisc, anchor + Vector3.up * 2.4f, RockColor, "Player", order);
            if (sr != null) rock.sortingLayerID = sr.sortingLayerID;
            golemFx.Add(rock.gameObject);
            SpriteRenderer line = BossFx.MakeSprite("Mira", BossFx.Pixel, anchor, new Color(WarnColor.r, WarnColor.g, WarnColor.b, 0f),
                                                    BossFx.GroundLayer, 502);
            golemFx.Add(line.gameObject);

            Vector3 origin = anchor + Vector3.up * GolemChestHeight;
            Vector2 aim = Vector2.down;
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                if (life.IsDead) yield break;
                float k = t / windup;
                bool locked = t >= lockAt;
                if (!locked && player != null)
                {
                    Vector2 to = player.position - origin;
                    if (to.sqrMagnitude > 0.01f) aim = to.normalized;
                    Face(player.position);
                }

                Vector2 shake = Random.insideUnitCircle * 0.04f * k;
                rock.transform.position = anchor + new Vector3(shake.x, 2.3f + 0.5f * k + shake.y, 0f);
                rock.transform.localScale = Vector3.one * RockScale(Mathf.Lerp(0.4f, 1.3f, k));

                const float len = 11f;
                line.transform.position = origin + (Vector3)(aim * len * 0.5f);
                line.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
                line.transform.localScale = new Vector3(len, locked ? 0.16f : 0.08f, 1f);
                float alpha = locked ? (Mathf.PingPong(t * 14f, 1f) > 0.5f ? 0.85f : 0.35f) : 0.2f + 0.3f * k;
                line.color = new Color(WarnColor.r, WarnColor.g, WarnColor.b, alpha);

                Pose(new Vector3(0f, 0.15f * k, 0f), 1f + 0.08f * k, 1f - 0.04f * k);
                Tint(Color.Lerp(baseColor, new Color(1f, 0.7f, 0.55f), 0.6f * k));
                Glow(1.6f * k, 3f, GlowOrange);
                yield return null;
            }
            DestroyFx(rock.gameObject);
            DestroyFx(line.gameObject);

            float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            int count = phaseTwo ? 3 : 1;
            for (int j = 0; j < count; j++)
            {
                float a = count == 1 ? baseAngle : baseAngle - 16f + 32f * j / (count - 1);
                FireRock(origin, a, phaseTwo ? 10f : 9f, 1.6f);
            }
            Pose((Vector3)(aim * 0.15f), 0.92f, 1.06f);
            BossFx.Dust(anchor, 4, 0.5f, 1.5f);
            if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(3f, 0.15f);
            IdleLook();

            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                if (life.IsDead) yield break;
                float k = t / 0.4f;
                Pose((Vector3)(aim * 0.15f * (1f - k)), Mathf.Lerp(0.92f, 1f, k), Mathf.Lerp(1.06f, 1f, k));
                yield return null;
            }
        }
        yield return new WaitForSeconds(0.4f);
    }

    /// <summary>
    /// Chuva de pedras: carrega levantando os braços, pisa forte e o teto desaba. Cada pedra mostra
    /// a sombra crescendo no chão antes de cair (1,2 s; 1 s na fase 2). O pisão cansa o Golem: ele
    /// fica vulnerável enquanto as pedras caem e mais um pouco depois.
    /// </summary>
    private IEnumerator GolemRockRain()
    {
        Plant();
        float windup = phaseTwo ? 0.65f : 0.85f;
        for (float t = 0f; t < windup; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / windup;
            Vector2 shake = Random.insideUnitCircle * 0.06f * k;
            Pose(new Vector3(shake.x, 0.25f * k + shake.y, 0f), 1f + 0.12f * k, 1f - 0.05f * k);
            Tint(Color.Lerp(baseColor, new Color(1f, 0.6f, 0.45f), k));
            Glow(2.2f * k, 2f + 2f * k, GlowOrange);
            yield return null;
        }

        Pose(Vector3.zero, 0.86f, 1.1f);
        ImpactFx(anchor, 1.8f, 7f, 0f);
        IdleLook();

        int count = phaseTwo ? 9 : 6;
        float fall = phaseTwo ? 1f : 1.2f;
        const float interval = 0.22f;
        StartCoroutine(RockRainSpawner(count, interval, fall));

        // Enquanto as pedras caem ele só espera; depois, às vezes, fica cansado
        for (float t = 0f; t < count * interval + fall && !life.IsDead; t += Time.deltaTime) yield return null;
        if (life.IsDead) yield break;
        if (ShouldTire()) yield return GolemTired(phaseTwo ? 1.6f : 2.1f, false);
    }

    private IEnumerator RockRainSpawner(int count, float interval, float fall)
    {
        for (int i = 0; i < count; i++)
        {
            if (life.IsDead || player == null) yield break;
            // A primeira cai onde o player está; as outras em volta dele
            Vector3 spot = player.position + (i == 0 ? Vector3.zero : (Vector3)(Random.insideUnitCircle * 3.2f));
            spot.z = 0f;
            if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) spot = hit.position;
            spot.z = 0f;
            StartCoroutine(FallingRock(spot, fall));
            yield return new WaitForSeconds(interval);
        }
    }

    private IEnumerator FallingRock(Vector3 spot, float fall)
    {
        const float radius = 0.95f;
        const float height = 10f;
        GameObject root = new GameObject("PedraCaindo");
        root.transform.position = spot;
        golemFx.Add(root);
        SpriteRenderer shadow = BossFx.MakeSprite("Sombra", BossFx.SoftDisc, spot, new Color(0f, 0f, 0f, 0f), BossFx.GroundLayer, 503, root.transform);
        SpriteRenderer mark = BossFx.MakeSprite("Aviso", BossFx.Ring, spot, new Color(WarnColor.r, WarnColor.g, WarnColor.b, 0f), BossFx.GroundLayer, 504, root.transform);
        mark.transform.localScale = Vector3.one * radius * 2f;
        SpriteRenderer rock = BossFx.MakeSprite("Pedra", RockOrDisc, spot + Vector3.up * height, RockColor, BossFx.AirLayer, 100, root.transform);
        rock.transform.localScale = Vector3.one * RockScale(1.1f);

        for (float t = 0f; t < fall; t += Time.deltaTime)
        {
            if (life.IsDead) { DestroyFx(root); yield break; }
            float k = t / fall;
            shadow.transform.localScale = new Vector3(radius * 2.2f, radius * 1.4f, 1f) * Mathf.Lerp(0.3f, 1f, k);
            shadow.color = new Color(0f, 0f, 0f, 0.6f * k);
            float blink = k > 0.7f && Mathf.PingPong(Time.time * 14f, 1f) > 0.5f ? 0.4f : 0f;
            mark.color = new Color(WarnColor.r, WarnColor.g + blink, WarnColor.b + blink, 0.25f + 0.6f * k);
            rock.transform.position = spot + new Vector3(0f, height * (1f - k * k), 0f); // acelera ao cair
            rock.transform.Rotate(0f, 0f, 200f * Time.deltaTime);
            yield return null;
        }
        DestroyFx(root);

        BossFx.Shockwave(spot, radius * 1.1f, new Color(1f, 0.85f, 0.65f, 0.8f), 0.25f);
        BossFx.Dust(spot, 5, 0.4f, 2.5f);
        BossFx.Chips(spot, 4, 3.5f, rockSprite);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(2.5f, 0.12f);
        if (PlayerWithin(spot, radius)) HurtPlayer(1, spot);
    }

    /// <summary>
    /// Investida: abaixa, treme e cava o chão enquanto a faixa de aviso enche (1,05 s; 0,8 s na fase 2).
    /// A mira segue o player e trava em 65% da carga. Se bater na parede fica tonto; se errar fica
    /// sem fôlego; nos dois casos é janela para bater.
    /// </summary>
    private IEnumerator GolemCharge()
    {
        Plant();
        float windup = phaseTwo ? 0.8f : 1.05f;
        float lockAt = windup * 0.65f;
        const float width = 3f;          // faixa de aviso (o golpe acerta quem estiver nela)
        const float hitRadius = width * 0.5f;

        Vector2 dir = Vector2.down;
        float length = 6f;
        bool hitsWall = false;

        GameObject lane = new GameObject("AvisoDaInvestida");
        golemFx.Add(lane);
        SpriteRenderer laneBg = BossFx.MakeSprite("Faixa", BossFx.Pixel, anchor, new Color(WarnColor.r, WarnColor.g, WarnColor.b, 0f), BossFx.GroundLayer, 500, lane.transform);
        SpriteRenderer laneFill = BossFx.MakeSprite("Carga", BossFx.Pixel, anchor, new Color(WarnColor.r, WarnColor.g, WarnColor.b, 0f), BossFx.GroundLayer, 501, lane.transform);

        float dust = 0f;
        for (float t = 0f; t < windup; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / windup;
            if (t < lockAt && player != null)
            {
                Vector2 to = player.position - anchor;
                if (to.sqrMagnitude > 0.01f) dir = to.normalized;
                ComputeChargePath(dir, to.magnitude, out length, out hitsWall);
                Face(player.position);
            }

            Quaternion rot = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            laneBg.transform.SetPositionAndRotation(anchor + (Vector3)(dir * length * 0.5f), rot);
            laneBg.transform.localScale = new Vector3(length, width, 1f);
            laneBg.color = new Color(WarnColor.r, WarnColor.g, WarnColor.b, 0.15f + 0.1f * k);
            laneFill.transform.SetPositionAndRotation(anchor + (Vector3)(dir * length * k * 0.5f), rot);
            laneFill.transform.localScale = new Vector3(length * k, width, 1f);
            float blink = t >= lockAt && Mathf.PingPong(Time.time * 14f, 1f) > 0.5f ? 0.25f : 0f;
            laneFill.color = new Color(WarnColor.r, WarnColor.g + blink, WarnColor.b + blink, 0.3f + 0.2f * k);

            Vector2 shake = Random.insideUnitCircle * 0.07f * k;
            Pose(new Vector3(shake.x, shake.y, 0f), 1f - 0.1f * k, 1f + 0.06f * k);
            Tint(Color.Lerp(baseColor, new Color(1f, 0.5f, 0.45f), k));
            Glow(2.2f * k, 3.5f, GlowRed);

            dust -= Time.deltaTime;
            if (dust <= 0f)
            {
                dust = 0.15f;
                BossFx.Dust(anchor - (Vector3)(dir * 0.9f) + Vector3.down * 0.5f, 2, 0.2f, 1.5f);
            }
            yield return null;
        }
        DestroyFx(lane);

        // Corre
        Vector3 start = anchor;
        float speed = phaseTwo ? 14f : 12f;
        float travelled = 0f;
        bool hitPlayer = false;
        dust = 0f;
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(2f, 0.2f);
        while (travelled < length)
        {
            if (life.IsDead) yield break;
            travelled = Mathf.Min(length, travelled + speed * Time.deltaTime);
            anchor = start + (Vector3)(dir * travelled);
            Pose(Vector3.zero, 1.04f, 0.96f);
            if (!hitPlayer && player != null && Vector2.Distance(anchor, player.position) <= hitRadius)
            {
                hitPlayer = true;
                HurtPlayer(2, anchor);
                if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(6f, 0.25f);
            }
            dust -= Time.deltaTime;
            if (dust <= 0f)
            {
                dust = 0.06f;
                BossFx.Dust(anchor + Vector3.down * 0.5f, 1, 0.3f, 1f);
            }
            yield return null;
        }
        IdleLook();

        if (hitsWall)
        {
            // Bateu na parede: fica tonto
            Pose(Vector3.zero, 0.86f, 1.1f);
            ImpactFx(anchor + (Vector3)(dir * 1.3f), 1.6f, 9f, 0.08f);
            attacksSinceTired = 0; // bateu na parede: sempre tonto, quem atraiu o golem é recompensado
            yield return GolemTired(phaseTwo ? 1.9f : 2.5f, true);
        }
        else if (!hitPlayer)
        {
            // Errou: derrapa e fica sem fôlego
            BossFx.Dust(anchor, 6, 0.6f, 2f);
            if (ShouldTire()) yield return GolemTired(phaseTwo ? 1.5f : 1.9f, false);
            else yield return new WaitForSeconds(0.5f);
        }
        else
        {
            yield return new WaitForSeconds(0.6f);
        }
    }

    /// <summary>Até onde a investida vai: passa um pouco do player e para na parede (borda do NavMesh).</summary>
    private void ComputeChargePath(Vector2 dir, float distanceToPlayer, out float length, out bool hitsWall)
    {
        length = Mathf.Clamp(distanceToPlayer + 3f, 5f, 11f);
        hitsWall = false;
        Vector3 target = anchor + (Vector3)(dir * length);
        if (NavMesh.SamplePosition(anchor, out NavMeshHit from, 1f, NavMesh.AllAreas) &&
            NavMesh.Raycast(from.position, target, out NavMeshHit hit, NavMesh.AllAreas))
        {
            hitsWall = true;
            length = Mathf.Max(0.5f, Vector2.Distance(anchor, hit.position) - 0.6f);
        }
        else if (!AgentReady)
        {
            // Sem NavMesh: não sai do raio da arena
            Vector3 clamped = ClampGolemTarget(target);
            length = Mathf.Max(0.5f, Vector2.Distance(anchor, clamped));
        }
    }

    /// <summary>Troca de fase: treme e brilha vermelho cada vez mais forte e dá um pisão enorme.</summary>
    private IEnumerator GolemRage()
    {
        Plant();
        float dust = 0f;
        for (float t = 0f; t < 1.4f; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / 1.4f;
            Vector2 shake = Random.insideUnitCircle * 0.1f * k;
            Pose(new Vector3(shake.x, 0.2f * k + shake.y, 0f), 1f + 0.12f * k, 1f - 0.05f * k);
            Tint(Color.Lerp(baseColor, new Color(1f, 0.45f, 0.4f), Mathf.PingPong(t * 4f, 1f) * k));
            Glow(3f * k, 2f + 3f * k, GlowRed);
            dust -= Time.deltaTime;
            if (dust <= 0f)
            {
                dust = 0.2f;
                BossFx.Dust(anchor + (Vector3)(Random.insideUnitCircle * 1.5f), 2, 0.3f, 1.2f);
            }
            yield return null;
        }
        Pose(Vector3.zero, 0.84f, 1.12f);
        ImpactFx(anchor, 4f, 10f, 0.1f);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / 0.4f;
            Pose(Vector3.zero, Mathf.Lerp(0.84f, 1f, k), Mathf.Lerp(1.12f, 1f, k));
            yield return null;
        }
        IdleLook();
        Unplant();
    }
    #endregion

    public void OnBossDied()
    {
        StopAllCoroutines();
        if (sr != null) sr.color = baseColor;
        foreach (GameObject m in minions)
            if (m != null) Destroy(m);
        minions.Clear();
        if (bossId == BossId.Golem) CleanupGolem();
    }
}
