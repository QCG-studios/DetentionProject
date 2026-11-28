using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Padrões de ataque roteirizados dos chefes (TCC 3.4.16: "as batalhas contra eles são
/// roteirizadas, seguindo padrões pré-definidos").
///
/// Reaproveita o que já existe nas cenas: o projétil e os pontos dos BulletSpawners
/// (RangedEnemyAttack) e os lacaios do MinionSpawner (RandomSpawner). Os spawners
/// antigos são desligados e passam a ser usados pelo padrão de ataque.
///
/// Abelha Rainha: voa ao redor do player, leque de ferrões, investida e invoca Abelhas Soldado.
/// Golem: anda devagar, golpe no chão com anel de pedras, chuva de pedras e arremessos.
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
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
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
            case BossId.QueenBee: return "A Abelha Rainha protege sua colmeia!";
            case BossId.Golem: return "O Golem Guardião despertou!";
            default: return "O Diretor: \"Você não deveria estar aqui, aluno.\"";
        }
    }

    #region turns
    private IEnumerator QueenBeeTurn()
    {
        yield return FlyNearPlayer(phaseTwo ? 0.7f : 1f);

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
            yield return Dash(phaseTwo ? 17f : 13f, 0.55f);
        }
        else
        {
            yield return Telegraph(0.5f);
            Summon(phaseTwo ? 3 : 2);
            FireRadial(transform.position, 10, 6f, Random.Range(0f, 36f));
        }

        yield return new WaitForSeconds(phaseTwo ? 0.6f : 1f);
    }

    private IEnumerator GolemTurn()
    {
        yield return WalkTowardPlayer(phaseTwo ? 2.4f : 1.6f, 1.8f);

        int roll = Random.Range(0, 3);
        if (roll == 0)
        {
            // Golpe no chão: anel de pedras
            yield return Telegraph(0.9f, true);
            if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(8f, 0.4f);
            FireRadial(transform.position, phaseTwo ? 16 : 12, 6f, Random.Range(0f, 30f));
            if (phaseTwo)
            {
                yield return new WaitForSeconds(0.35f);
                FireRadial(transform.position, 16, 6f, 11f);
            }
        }
        else if (roll == 1)
        {
            // Chuva de pedras a partir dos pontos da arena
            int waves = phaseTwo ? 3 : 2;
            for (int w = 0; w < waves; w++)
            {
                foreach (Transform p in shootPoints)
                    if (p != null && p != transform) FireAt(p.position, player.position, 7f);
                yield return new WaitForSeconds(0.7f);
            }
        }
        else
        {
            // Arremessos mirados
            int throws = phaseTwo ? 4 : 3;
            for (int i = 0; i < throws; i++)
            {
                yield return Telegraph(0.35f);
                FireFan(transform.position, phaseTwo ? 3 : 1, 25f, 9f);
                yield return new WaitForSeconds(0.4f);
            }
        }

        yield return new WaitForSeconds(phaseTwo ? 0.9f : 1.4f);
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
            yield return Telegraph(1f, true);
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

    private IEnumerator WalkTowardPlayer(float speed, float duration)
    {
        float t = 0;
        while (t < duration && player != null && !life.IsDead)
        {
            if (Vector2.Distance(transform.position, player.position) > 1.5f)
            {
                Vector3 next = Vector3.MoveTowards(transform.position, player.position, speed * Time.deltaTime);
                transform.position = ClampHome(next);
            }
            Face(player.position);
            t += Time.deltaTime;
            yield return null;
        }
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

    public void OnBossDied()
    {
        StopAllCoroutines();
        if (sr != null) sr.color = baseColor;
        foreach (GameObject m in minions)
            if (m != null) Destroy(m);
        minions.Clear();
    }
}
