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
/// Diretor: escamas em brasa (não toma dano); a cada três padrões o outro personagem aparece (CutIn +
///          PartnerAssist), dá uma espadada e ele fica atordoado por alguns segundos: é a hora de bater.
///          Padrões estilo bullet hell. Fase 1: leques alternados, espiral, anéis com brecha e
///          teletransportes. Abaixo de 50%: espiral que inverte, paredes de fogo, flor, investidas
///          com rastro, caveiras + leques, jaula, mais anéis e raios de portais de fogo.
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

    private ArenaGate gate;
    private static BossController current;
    /// <summary>Há uma luta de chefe acontecendo? (tranca as saídas da arena)</summary>
    public static bool FightRunning => current != null && current.isActiveAndEnabled && current.fightStarted && !current.life.IsDead;
    /// <summary>Encostar no chefe machuca? (Rainha: só durante a investida; o Golem nunca, só pelos golpes.)</summary>
    public bool DealsContactDamage => bossId == BossId.Director ? !directorOpen : bossId != BossId.QueenBee || Time.time < queenContactUntil;
    private float queenContactUntil;
    /// <summary>Contadores do teste automático.</summary>
    public static readonly int[] GolemAttackCounts = new int[4];
    public static int TiredCount;
    private int queenAttacksSinceTired;

    /// <summary>Multiplicador do dano recebido (Golem cansado toma dano dobrado).</summary>
    public float DamageMultiplier => damageMultiplier * (IsGuarded ? 0.5f : 1f);

    /// <summary>Rainha com duas abelhas ou mais em volta: elas a protegem e o golpe vale metade.</summary>
    public bool IsGuarded
    {
        get
        {
            if (bossId != BossId.QueenBee || damageMultiplier > 1f) return false;
            int alive = 0;
            foreach (GameObject m in minions) if (m != null) alive++;
            return alive >= 2;
        }
    }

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
        current = this;
        gate = FindObjectOfType<ArenaGate>();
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
            // Arena com entrada: a luta começa quando o player passa por ela (e as pedras fecham atrás dele)
            if (player != null && (gate != null ? gate.IsInside(player.position)
                                                : Vector2.Distance(player.position, transform.position) <= aggroDistance))
                fightStarted = true;
            yield return new WaitForSeconds(0.2f);
        }

        if (bossId == BossId.Director)
        {
            // O Diretor fala e vira dragão antes da luta
            DirectorIntro intro = FindObjectOfType<DirectorIntro>();
            IsInvulnerable = true;
            if (intro != null) yield return intro.Reveal();
            IsInvulnerable = false;
            GameUI.Instance.ShowBossBar(GameProgress.BossDisplayName(bossId));
            GameAudio.BossIntro();
            yield return new WaitForSeconds(0.9f);
        }
        else
        {
            GameUI.Instance.ShowBossBar(GameProgress.BossDisplayName(bossId));
            GameUI.Instance.ShowBanner(GameProgress.BossDisplayName(bossId), IntroText(), 2.4f);
            GameAudio.BossIntro();
            if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(4f, 0.6f);
            FightCamera intro = player != null ? FightCamera.Frame(player, transform, Vector3.zero) : null;
            yield return new WaitForSeconds(1.5f);
            if (intro != null) intro.Release();
        }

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
            default: return "";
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
                int stings = phaseTwo ? 7 : 5;
                yield return WarnFan(stings, 50f, 0.45f);
                FireFan(transform.position, stings, 50f, 8f, aimAngle);
                yield return new WaitForSeconds(0.3f);
            }
        }
        else if (roll == 1)
        {
            float dashSpeed = phaseTwo ? 17f : 13f;
            yield return WarnDash(dashSpeed, 0.55f, 0.65f, 0f);
            queenContactUntil = Time.time + 0.65f; // a investida machuca quem encostar
            yield return DashTo(dashTarget, dashSpeed, 0.55f);
            queenContactUntil = 0f;
            // Depois da investida ela fica tonta: hora de bater
            yield return QueenTired(phaseTwo ? 1.5f : 2.1f);
        }
        else
        {
            List<Vector3> spots = PickSummonPoints(phaseTwo ? 3 : 2);
            float burst = Random.Range(0f, 36f);
            yield return WarnBurst(10, burst, 0.65f, spots);
            SummonAt(spots);
            FireRadial(transform.position, 10, 6f, burst);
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
        golemFx.Add(stars);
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
        DestroyFx(stars);
        damageMultiplier = 1f;
        if (sr != null) sr.color = baseColor;
        transform.position = rest;
    }

    // ----- Diretor: padrões estilo bullet hell ---------------------------------------------
    // Muitos tiros com brechas, sempre anunciados em vermelho. Não repete o mesmo padrão
    // duas vezes seguidas; a cada três, o outro personagem abre uma brecha (DirectorOpening). Ficam lentos
    // de propósito: os anéis entre espirais, a flor (as pétalas dependem da curva), o rastro da
    // investida e a jaula (precisa dar tempo de sair).

    private int lastPattern = -1;
    private int patternsSincePause;
    /// <summary>Teste automático: quantas vezes cada padrão foi usado (0-3 fase 1, 4-13 fase 2).</summary>
    public static readonly int[] DirectorPatternCounts = new int[14];
    /// <summary>Teste automático: força um padrão (índice de DirectorPatternCounts).</summary>
    public static int ForcedPattern = -1;

    private IEnumerator DirectorTurn()
    {
        int first = phaseTwo ? 4 : 0, count = phaseTwo ? 10 : 4;
        int pattern;
        do pattern = first + Random.Range(0, count);
        while (pattern == lastPattern);
        if (ForcedPattern >= 0) pattern = ForcedPattern;
        lastPattern = pattern;
        DirectorPatternCounts[pattern]++;

        switch (pattern)
        {
            case 0: yield return CrossFans(); break;
            case 1: yield return Spiral(3, 26, 12f, 0.11f, 5.8f, false); break;
            case 2: yield return GapRings(3, 5.6f); break;
            case 3: yield return TeleportVolleys(); break;
            case 4: yield return Spiral(4, 20, 11f, 0.11f, 6.4f, true); break;
            case 5: yield return FireWalls(); break;
            case 6: yield return Flower(); break;
            case 7: yield return MeteorDashes(); break;
            case 8: yield return SummonFans(); break;
            case 9: yield return Cage(); break;
            case 10: yield return GapRings(5, 6.2f); break;
            case 11: yield return BlasterBarrage(); break;
            case 12: yield return BlasterCross(); break;
            case 13: yield return BlasterSpiral(); break;
        }

        // Fase furiosa: raios rápidos no intervalo entre um padrão e outro
        if (phaseTwo && pattern < 11 && Random.value < 0.6f) yield return Blasters(3, 0.3f);

        if (!phaseTwo && Random.value < 0.35f)
        {
            List<Vector3> spots = PickSummonPoints(2);
            yield return WarnSummon(spots, 0.6f);
            SummonAt(spots);
        }

        patternsSincePause++;
        if (patternsSincePause >= PatternsPerOpening && ForcedPattern < 0)
        {
            patternsSincePause = 0;
            yield return new WaitForSeconds(0.5f);
            yield return DirectorOpening();
        }
        else yield return new WaitForSeconds(phaseTwo ? 0.9f : 1.2f);
    }

    // ----- Diretor: escamas em brasa e a brecha aberta pelo outro personagem ------------------
    // Grudar nele e bater sem parar não funciona: fora da brecha os golpes ricocheteiam e empurram.

    private const int PatternsPerOpening = 3; // a ajuda aparece umas três vezes na luta
    private const float OpeningTime = 7f;
    private const int PartnerDamage = 16;
    private bool directorOpen;
    private PixelFireTrail scaleFire;
    private float scaleEmit, lastShieldHit = -10f;
    private bool shieldHintShown;
    /// <summary>Teste automático.</summary>
    public static int OpeningCount, ShieldHits;

    /// <summary>Escamas em brasa: não toma dano (só o Diretor, fora da brecha).</summary>
    public bool IsShielded => bossId == BossId.Director && fightStarted && !directorOpen && !IsInvulnerable && !life.IsDead;

    private PixelFireTrail ScaleFire
    {
        get
        {
            if (scaleFire == null)
                scaleFire = PixelFireTrail.Create("EscamasEmBrasa", BossFx.MakeSprite("Molde", BossFx.Pixel, home, Color.clear, "Default", 0, FxRoot("MoldeDoFogo").transform).sharedMaterial,
                                                  sr.sortingLayerID, sr.sortingOrder + 1, gameObject.scene);
            return scaleFire;
        }
    }

    /// <summary>Caixa do corpo. (O colisor desliga por um instante quando leva golpe e o "bounds" dele zera.)</summary>
    private Bounds BodyBox
    {
        get
        {
            BoxCollider2D box = Body as BoxCollider2D;
            if (box == null) return Body.bounds;
            return new Bounds(transform.position + (Vector3)box.offset, box.size);
        }
    }

    private void Update()
    {
        if (bossId != BossId.Director || !IsShielded || sr == null || sr.color.a < 0.6f) return;
        // Brasas subindo em volta do corpo: mostra que ele está protegido
        Bounds b = BodyBox;
        for (scaleEmit += Time.deltaTime * 38f; scaleEmit >= 1f; scaleEmit -= 1f)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector2 p = new Vector2(b.center.x + Mathf.Cos(a) * b.extents.x * 1.05f, b.min.y + b.extents.y * 0.35f + Mathf.Sin(a) * b.extents.y * 0.4f);
            ScaleFire.Spray(p, new Vector2(-Mathf.Sin(a) * 2f, Random.Range(1.5f, 3.5f)), Random.Range(0.5f, 1f), Random.Range(1f, 3.5f), 0.5f);
        }
    }

    /// <summary>Golpe nas escamas: ricocheteia, solta faíscas e empurra o player (sem dano).</summary>
    public void OnShieldHit()
    {
        if (Time.time - lastShieldHit < 0.1f) return;
        lastShieldHit = Time.time;
        ShieldHits++;
        FindPlayer();
        Vector3 at = BodyBox.center;
        if (player != null)
        {
            Vector3 p = PlayerCenter;
            at = BodyBox.ClosestPoint(p);
            Vector2 away = p - BodyBox.center;
            if (Vector2.Distance(p, at) < 2.2f) PushPlayer(away, 2.2f);
        }
        ScaleFire.Burst(at, 16, 6f);
        BossFx.Shockwave(at, 0.9f, new Color(1f, 0.75f, 0.3f, 0.9f), 0.25f);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(2f, 0.12f);
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets != null) GameSfx.Play(assets.rockSound, 0.5f, 1.5f, 1.7f);
        if (shieldHintShown) return;
        shieldHintShown = true;
        GameUI.Instance.ShowMessage("A espada não atravessa as escamas em brasa!\nAguente os ataques até surgir uma brecha.", 3f);
    }

    private void PushPlayer(Vector2 direction, float distance)
    {
        PlayerMovement movement = player != null ? player.GetComponent<PlayerMovement>() : null;
        if (movement == null) return;
        if (direction.sqrMagnitude < 0.01f) direction = Vector2.down;
        movement.Push(direction, distance, 0.16f);
    }

    /// <summary>
    /// Brecha: os tiros somem, o outro personagem aparece no cut-in, golpeia o Diretor e ele fica
    /// atordoado (toma dano e não machuca encostando). No fim as escamas reacendem e afastam o player.
    /// </summary>
    private IEnumerator DirectorOpening()
    {
        FindPlayer();
        if (player == null || life.IsDead) yield break;
        OpeningCount++;
        foreach (EnemyBullet b in FindObjectsOfType<EnemyBullet>())
        {
            BossFx.Shockwave(b.transform.position, 0.4f, new Color(1f, 0.7f, 0.4f, 0.8f), 0.2f);
            Destroy(b.gameObject);
        }

        FightCamera view = FightCamera.Frame(player, transform, Vector3.up * 2f);
        yield return CutIn.Play(PartnerAssist.PartnerName);
        FindPlayer();
        if (player == null) yield break;
        yield return PartnerAssist.Strike(player, new Vector3(transform.position.x, transform.position.y + 0.6f, 0f), home.x - 10.5f, home.x + 10.5f, sr);

        directorOpen = true;
        Vector3 chest = BodyBox.center;
        ScaleFire.Burst(chest, 110, 11f);
        BossFx.Shockwave(chest, 3.5f, new Color(1f, 0.8f, 0.45f, 0.9f), 0.4f);
        int hit = Mathf.Min(PartnerDamage, Mathf.CeilToInt(life.Health) - 1); // o golpe final é do player
        if (hit > 0) life.TakeDamage(hit, Vector2.zero);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(8f, 0.35f);
        view.Invoke(nameof(FightCamera.Release), 0.7f);
        yield return DirectorStunned(OpeningTime);
        directorOpen = false;
        if (life.IsDead) yield break;

        // As escamas reacendem
        ScaleFire.Burst(BodyBox.center, 70, 8f);
        BossFx.Shockwave(transform.position, 4f, new Color(1f, 0.5f, 0.25f, 0.9f), 0.4f);
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets != null) GameSfx.Play(assets.fireballSound, 0.8f, 0.7f, 0.8f);
        FindPlayer();
        if (player != null && Vector2.Distance(PlayerCenter, BodyBox.ClosestPoint(PlayerCenter)) < 2.4f)
            PushPlayer(PlayerCenter - BodyBox.center, 3.2f);
        yield return new WaitForSeconds(0.6f);
    }

    private IEnumerator DirectorStunned(float duration)
    {
        Animator anim = GetComponent<Animator>();
        if (anim != null) anim.speed = 0.3f;
        Vector3 rest = transform.position;
        GameObject stars = FxRoot("EstrelasDiretor");
        SpriteRenderer[] star = new SpriteRenderer[4];
        for (int i = 0; i < star.Length; i++)
            star[i] = BossFx.MakeSprite("Estrela", BossFx.Star, rest, new Color(1f, 0.92f, 0.35f), sr.sortingLayerName, sr.sortingOrder + 6, stars.transform);

        Color tired = new Color(0.55f, 0.55f, 0.72f, baseColor.a), hot = new Color(1f, 0.45f, 0.35f, baseColor.a);
        float smoke = 0f;
        for (float t = 0f; t < duration && !life.IsDead; t += Time.deltaTime)
        {
            float left = duration - t;
            bool waking = left < 0.9f; // aviso de que as escamas vão reacender
            transform.position = rest + (waking ? new Vector3(Mathf.Round(Mathf.Sin(t * 60f)) / 16f, 0f, 0f)
                                                : new Vector3(0f, -0.15f * Mathf.SmoothStep(0f, 1f, t / 0.3f), 0f));
            sr.color = waking ? Color.Lerp(tired, hot, Mathf.PingPong(left * 9f, 1f)) : Color.Lerp(baseColor, tired, t / 0.25f);
            for (int i = 0; i < star.Length; i++)
            {
                float a = t * 4f + i * Mathf.PI * 2f / star.Length;
                star[i].transform.position = rest + new Vector3(Mathf.Cos(a) * 1.1f, 4.3f + Mathf.Sin(a) * 0.35f, 0f);
                star[i].enabled = !waking;
            }
            if ((smoke -= Time.deltaTime) <= 0f)
            {
                smoke = 0.5f;
                BossFx.Dust(rest + new Vector3(Random.Range(-1.4f, 1.4f), Random.Range(0.2f, 2f), 0f), 1, 0.3f, 0.8f);
            }
            yield return null;
        }
        DestroyFx(stars);
        if (anim != null) anim.speed = 1f;
        transform.position = rest;
        sr.color = baseColor;
    }

    /// <summary>De onde saem os tiros: o centro do corpo no Diretor; o pivô nos outros.</summary>
    private Vector3 Muzzle => bossId == BossId.Director ? transform.position + BodyOffset : transform.position;

    private void BulletAt(Vector3 position, float angleDegrees, float speed, float turn = 0f, float accel = 0f)
    {
        if (bulletPrefab == null) return;
        Vector2 dir = new Vector2(Mathf.Cos(angleDegrees * Mathf.Deg2Rad), Mathf.Sin(angleDegrees * Mathf.Deg2Rad));
        GameObject b = Instantiate(bulletPrefab, position, Quaternion.identity);
        EnemyBullet eb = b.GetComponent<EnemyBullet>();
        if (eb == null) return;
        eb.Launch(dir, speed);
        if (turn != 0f || accel != 0f) eb.SetMotion(turn, accel);
    }

    private IEnumerator GoHome()
    {
        if (Vector2.Distance(transform.position, home) > 1f) yield return TeleportTo(home);
    }

    /// <summary>Leques alternados (5 e 6 tiros): a brecha de um é o tiro do outro.</summary>
    private IEnumerator CrossFans()
    {
        yield return Teleport();
        for (int i = 0; i < 5; i++)
        {
            int count = i % 2 == 0 ? 5 : 6;
            yield return WarnFan(count, 62f, i == 0 ? 0.5f : 0.36f);
            FireFan(Muzzle, count, 62f, 8.5f, aimAngle);
            yield return new WaitForSeconds(0.1f);
        }
    }

    /// <summary>Espiral do centro da arena; na fase 2 ela para, inverte o sentido e solta anéis lentos.</summary>
    private IEnumerator Spiral(int arms, int steps, float stepDegrees, float interval, float speed, bool reverses)
    {
        yield return GoHome();
        float angle = Random.Range(0f, 360f);
        float sign = Random.value < 0.5f ? -1f : 1f;
        for (int pass = 0; pass < (reverses ? 2 : 1); pass++)
        {
            yield return WarnLines(RadialLines(arms, angle), pass == 0 ? 0.75f : 0.45f, 5f);
            for (int i = 0; i < steps; i++)
            {
                if (life.IsDead) yield break;
                FireRadial(Muzzle, arms, speed, angle);
                if (reverses && i == steps / 2) FireRadial(Muzzle, 10, 3f, angle + 18f);
                angle += stepDegrees * sign;
                yield return new WaitForSeconds(interval);
            }
            sign = -sign;
        }
    }

    /// <summary>Anéis fechados com uma brecha que anda: o chão mostra onde NÃO vai passar tiro.</summary>
    private IEnumerator GapRings(int rings, float speed)
    {
        yield return GoHome();
        float gap = AngleToPlayer() + Random.Range(-35f, 35f);
        float sign = Random.value < 0.5f ? -1f : 1f;
        const int count = 26;
        for (int r = 0; r < rings; r++)
        {
            List<Vector3> lines = new List<Vector3>(); // x, y = posição; z = ângulo
            for (int i = 0; i < count; i++)
            {
                float a = gap + 360f * i / count;
                if (Mathf.Abs(Mathf.DeltaAngle(a, gap)) < 24f) continue;
                Vector3 m = Muzzle + (Vector3)(AngleDir(a) * 0.8f);
                lines.Add(new Vector3(m.x, m.y, a));
            }
            yield return WarnLines(lines, r == 0 ? 0.85f : 0.65f, 3.5f);
            if (life.IsDead) yield break;
            foreach (Vector3 l in lines) BulletAt(new Vector3(l.x, l.y, 0f), l.z, speed);
            yield return new WaitForSeconds(0.2f);
            if (Random.value < 0.3f) sign = -sign;
            gap += sign * Random.Range(35f, 52f);
        }
    }

    /// <summary>Aparece em três lugares; cada chegada solta um anel e três tiros no player.</summary>
    private IEnumerator TeleportVolleys()
    {
        for (int i = 0; i < 3; i++)
        {
            yield return Teleport();
            float angle = Random.Range(0f, 30f);
            yield return WarnLines(RadialLines(12, angle), 0.35f, 3f);
            FireRadial(Muzzle, 12, 6.4f, angle);
            yield return WarnFan(3, 26f, 0.35f);
            FireFan(Muzzle, 3, 26f, 9.5f, aimAngle);
        }
    }

    /// <summary>Paredes de fogo que cruzam a sala, de cima e de baixo, com uma passagem.</summary>
    private IEnumerator FireWalls()
    {
        yield return GoHome();
        float gap = player != null ? PlayerCenter.x : home.x;
        bool fromTop = Random.value < 0.5f;
        for (int w = 0; w < 4; w++)
        {
            gap = Mathf.Clamp(gap + Random.Range(2f, 4f) * (Random.value < 0.5f ? -1f : 1f), home.x - 9.5f, home.x + 9.5f);
            float y = home.y + (fromTop ? 7.2f : -7.2f);
            float a = fromTop ? -90f : 90f;
            List<Vector3> lines = new List<Vector3>();
            for (float x = home.x - 12f; x <= home.x + 12f; x += 1.2f)
                if (Mathf.Abs(x - gap) > 1.6f) lines.Add(new Vector3(x, y, a));
            yield return WarnLines(lines, w == 0 ? 1.1f : 0.85f, 4f);
            if (life.IsDead) yield break;
            foreach (Vector3 l in lines) BulletAt(new Vector3(l.x, l.y, 0f), l.z, 6.8f);
            yield return new WaitForSeconds(0.55f);
            fromTop = !fromTop;
        }
    }

    /// <summary>Flor: dois anéis por vez, um curvando para cada lado; os tiros se cruzam em pétalas.</summary>
    private IEnumerator Flower()
    {
        yield return GoHome();
        float angle = Random.Range(0f, 360f);
        yield return WarnLines(RadialLines(12, angle), 0.8f, 4f);
        for (int i = 0; i < 5; i++)
        {
            if (life.IsDead) yield break;
            for (int b = 0; b < 12; b++)
            {
                float a = angle + 30f * b;
                Vector3 m = Muzzle + (Vector3)(AngleDir(a) * 0.8f);
                BulletAt(m, a, 4f, 28f);
                BulletAt(m, a, 4f, -28f);
            }
            angle += 15f;
            yield return new WaitForSeconds(0.65f);
        }
    }

    /// <summary>Três investidas seguidas deixando um rastro de fogo para os lados e um anel no fim.</summary>
    private IEnumerator MeteorDashes()
    {
        for (int d = 0; d < 3; d++)
        {
            yield return WarnDash(15f, 0.6f, d == 0 ? 0.8f : 0.6f, 1.8f);
            Vector2 path = dashTarget - transform.position;
            float side = Mathf.Atan2(path.y, path.x) * Mathf.Rad2Deg + 90f;
            float nextDrop = 0.06f;
            for (float t = 0f; t < 0.6f && Vector2.Distance(transform.position, dashTarget) > 0.05f && !life.IsDead; t += Time.deltaTime)
            {
                transform.position = Vector3.MoveTowards(transform.position, dashTarget, 15f * Time.deltaTime);
                if (t >= nextDrop)
                {
                    nextDrop += 0.1f;
                    BulletAt(Muzzle, side, 1.2f, 0f, 2.2f);
                    BulletAt(Muzzle, side + 180f, 1.2f, 0f, 2.2f);
                }
                yield return null;
            }
            if (life.IsDead) yield break;
            FireRadial(Muzzle, 12, 7f, Random.Range(0f, 30f));
            yield return new WaitForSeconds(0.25f);
        }
    }

    /// <summary>Invoca caveiras e atira três leques largos.</summary>
    private IEnumerator SummonFans()
    {
        List<Vector3> spots = PickSummonPoints(3);
        yield return WarnFan(7, 80f, 0.65f, spots);
        SummonAt(spots);
        FireFan(Muzzle, 7, 80f, 9f, aimAngle);
        for (int i = 0; i < 2; i++)
        {
            int count = i == 0 ? 6 : 7;
            yield return WarnFan(count, 80f, 0.45f);
            FireFan(Muzzle, count, 80f, 9f, aimAngle);
        }
        yield return new WaitForSeconds(0.3f);
    }

    /// <summary>Jaula: um círculo de fogo se fecha em volta de onde o player estava, com uma saída.</summary>
    private IEnumerator Cage()
    {
        for (int c = 0; c < 2; c++)
        {
            Vector3 center = player != null ? PlayerCenter : home;
            float gap = Random.Range(0f, 360f);
            List<Vector3> lines = new List<Vector3>();
            for (int i = 0; i < 24; i++)
            {
                float a = 15f * i;
                if (Mathf.Abs(Mathf.DeltaAngle(a, gap)) < 34f) continue;
                Vector3 pos = center + (Vector3)(AngleDir(a) * 6f);
                lines.Add(new Vector3(pos.x, pos.y, a + 180f));
            }
            yield return WarnLines(lines, 0.95f, 1.8f);
            if (life.IsDead) yield break;
            foreach (Vector3 l in lines) BulletAt(new Vector3(l.x, l.y, 0f), l.z, 2.4f, 0f, 1.2f);
            yield return new WaitForSeconds(0.9f);
            yield return WarnFan(3, 30f, 0.4f);
            FireFan(Muzzle, 3, 30f, 9f, aimAngle);
        }
        yield return new WaitForSeconds(0.8f);
    }

    // ----- raios (só na fase furiosa) --------------------------------------------------------
    // Um portal de fogo aparece do nada, mira, trava e solta um raio enorme e rápido.

    /// <summary>Teste automático: raios disparados e raios que acertaram.</summary>
    public static int BlastsFired, BlastsHit;

    /// <summary>Vários portais em sequência, cada um de um lado do player.</summary>
    private IEnumerator Blasters(int count, float interval)
    {
        float around = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            if (life.IsDead) yield break;
            around += Random.Range(80f, 150f);
            Vector3 from = PlayerCenter + (Vector3)(AngleDir(around) * Random.Range(4.5f, 6f));
            StartCoroutine(Blast(from, null, 1.5f, 0.22f, 0.24f, 0.24f));
            yield return new WaitForSeconds(interval);
        }
    }

    /// <summary>Rajada: oito portais quase emendados; no fim, um raio gigante da boca do Diretor.</summary>
    private IEnumerator BlasterBarrage()
    {
        yield return Blasters(8, 0.3f);
        yield return new WaitForSeconds(0.35f);
        yield return Blast(Muzzle, null, 3f, 0.3f, 0.35f, 0.4f);
    }

    /// <summary>
    /// Grade e xis: quatro raios cercam o player (fique no meio), depois um xis passa por cima dele
    /// (saia do lugar), e de novo.
    /// </summary>
    private IEnumerator BlasterCross()
    {
        for (int v = 0; v < 4; v++)
        {
            if (life.IsDead) yield break;
            Vector3 c = PlayerCenter;
            if (v % 2 == 0)
            {
                const float gap = 2.1f, reach = 6.5f;
                StartCoroutine(Blast(c + new Vector3(-gap, reach, 0f), -90f, 1.5f, 0.25f, 0.2f, 0.3f));
                StartCoroutine(Blast(c + new Vector3(gap, -reach, 0f), 90f, 1.5f, 0.25f, 0.2f, 0.3f));
                StartCoroutine(Blast(c + new Vector3(-reach, -gap, 0f), 0f, 1.5f, 0.25f, 0.2f, 0.3f));
                yield return Blast(c + new Vector3(reach, gap, 0f), 180f, 1.5f, 0.25f, 0.2f, 0.3f);
            }
            else
            {
                const float reach = 6f;
                StartCoroutine(Blast(c + (Vector3)(AngleDir(45f) * reach), 225f, 1.5f, 0.25f, 0.2f, 0.35f));
                yield return Blast(c + (Vector3)(AngleDir(135f) * reach), 315f, 1.5f, 0.25f, 0.2f, 0.35f);
            }
        }
    }

    /// <summary>Espiral de tiros do centro enquanto portais giram em volta atirando no player.</summary>
    private IEnumerator BlasterSpiral()
    {
        yield return GoHome();
        StartCoroutine(Blasters(7, 0.5f));
        yield return Spiral(2, 26, 13f, 0.13f, 5f, false);
        yield return new WaitForSeconds(0.4f);
    }

    /// <summary>
    /// Um raio: o portal surge (appear), mira com uma linha fina (aim, acompanha o player se "angle"
    /// for nulo), trava piscando (locked) e dispara. Machuca uma vez quem estiver na faixa.
    /// </summary>
    private IEnumerator Blast(Vector3 from, float? angle, float width, float appear, float aim, float locked)
    {
        const float length = 26f;
        from.z = 0f;
        GameObject root = FxRoot("RaioDoDiretor");
        root.transform.position = from;

        // Portal: anel, miolo escuro e estrela girando (proporcionais à largura do raio)
        SpriteRenderer portal = BossFx.MakeSprite("Portal", BossFx.Disc, from, Color.clear, BossFx.AirLayer, 820, root.transform);
        SpriteRenderer ring = BossFx.MakeSprite("Anel", BossFx.Ring, from, Color.clear, BossFx.AirLayer, 822, root.transform);
        SpriteRenderer star = BossFx.MakeSprite("Estrela", BossFx.Star, from, Color.clear, BossFx.AirLayer, 823, root.transform);
        Light2D glow = BossFx.AddLight(root, WarnRed, 0f, 3.5f * width);
        SpriteRenderer line = BossFx.MakeSprite("Mira", BossFx.Pixel, from, Color.clear, BossFx.GroundLayer, 503, root.transform);
        SpriteRenderer lane = BossFx.MakeSprite("Faixa", BossFx.Pixel, from, Color.clear, BossFx.GroundLayer, 502, root.transform);

        float direction = angle ?? AngleFrom(from);
        float total = appear + aim + locked;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            if (!angle.HasValue && t < appear + aim) direction = AngleFrom(from);
            float pop = Mathf.Clamp01(t / appear);
            float overshoot = pop < 1f ? Mathf.Sin(pop * Mathf.PI * 0.75f) / Mathf.Sin(Mathf.PI * 0.75f) : 1f;
            float charge = Mathf.Clamp01((t - appear) / (aim + locked));
            bool isLocked = t >= appear + aim;
            float blink = isLocked && Mathf.PingPong(Time.time * 22f, 1f) > 0.5f ? 1f : 0f;

            portal.transform.localScale = Vector3.one * width * 0.9f * overshoot;
            portal.color = new Color(0.12f, 0.01f, 0.03f, 0.9f * pop);
            ring.transform.localScale = Vector3.one * width * (1.15f + 0.12f * Mathf.Sin(t * 30f) * charge) * overshoot;
            ring.color = new Color(1f, 0.15f + 0.85f * blink, 0.12f + 0.8f * blink, pop);
            star.transform.localScale = Vector3.one * width * (0.8f + 1.4f * charge);
            star.transform.rotation = Quaternion.Euler(0f, 0f, t * 720f);
            star.color = new Color(1f, 0.5f + 0.5f * charge, 0.3f + 0.6f * charge, 0.4f + 0.6f * charge);
            glow.intensity = 1.5f * pop + 2.5f * charge;

            Vector2 dir = AngleDir(direction);
            PlaceBeam(line, from, dir, length, 0.1f);
            line.color = new Color(1f, 0.2f + 0.6f * blink, 0.2f + 0.6f * blink, 0.85f * pop);
            PlaceBeam(lane, from, dir, length, width);
            lane.color = new Color(WarnRed.r, WarnRed.g, WarnRed.b, (isLocked ? 0.38f : 0.18f) * pop);
            yield return null;
        }
        Destroy(line.gameObject);
        Destroy(lane.gameObject);

        // Disparo
        BlastsFired++;
        Vector2 shot = AngleDir(direction);
        SpriteRenderer halo = BossFx.MakeSprite("Halo", BossFx.Pixel, from, Color.clear, BossFx.AirLayer, 815, root.transform);
        SpriteRenderer body = BossFx.MakeSprite("Raio", BossFx.Pixel, from, Color.clear, BossFx.AirLayer, 816, root.transform);
        SpriteRenderer core = BossFx.MakeSprite("Miolo", BossFx.Pixel, from, Color.clear, BossFx.AirLayer, 817, root.transform);
        SpriteRenderer mouth = BossFx.MakeSprite("Clarao", BossFx.SoftDisc, from, Color.clear, BossFx.AirLayer, 824, root.transform);
        Light2D[] beamLights = new Light2D[4];
        for (int i = 0; i < beamLights.Length; i++)
        {
            GameObject lg = new GameObject("Luz");
            lg.transform.SetParent(root.transform, false);
            lg.transform.position = from + (Vector3)(shot * (2f + 4f * i));
            beamLights[i] = BossFx.AddLight(lg, new Color(1f, 0.35f, 0.25f), 0f, 4.5f);
        }
        ProgressionAssets sfx = ProgressionAssets.Instance;
        if (sfx != null) GameSfx.Play(sfx.fireballSound, width > 2f ? 1f : 0.75f, 0.65f, 0.8f);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(width > 2f ? 8f : 4f, 0.2f);

        const float burn = 0.26f, fade = 0.18f;
        bool hit = false;
        for (float t = 0f; t < burn + fade; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float open = Mathf.Clamp01(t / 0.05f);
            float close = t < burn ? 1f : 1f - (t - burn) / fade;
            float w = width * open * close * (1f + 0.1f * Mathf.Sin(t * 90f));
            PlaceBeam(halo, from, shot, length, w * 1.5f);
            halo.color = new Color(1f, 0.1f, 0.08f, 0.45f * close);
            PlaceBeam(body, from, shot, length, w);
            body.color = new Color(1f, 0.42f, 0.25f, 0.95f * close);
            PlaceBeam(core, from, shot, length, w * 0.55f);
            core.color = new Color(1f, 0.97f, 0.9f, close);
            mouth.transform.localScale = Vector3.one * w * 2.6f;
            mouth.color = new Color(1f, 0.9f, 0.8f, 0.9f * close);
            portal.color = new Color(0.12f, 0.01f, 0.03f, 0.9f * close);
            ring.color = new Color(1f, 0.6f, 0.5f, close);
            star.color = new Color(1f, 1f, 0.9f, close);
            glow.intensity = 5f * close;
            foreach (Light2D l in beamLights) l.intensity = 2.2f * open * close;

            if (!hit && t < burn && player != null)
            {
                Vector2 rel = PlayerCenter - from;
                float along = Vector2.Dot(rel, shot);
                float side = Mathf.Abs(rel.x * shot.y - rel.y * shot.x);
                if (along > 0f && side < width * 0.5f + 0.15f)
                {
                    hit = true;
                    BlastsHit++;
                    HurtPlayer(1, from);
                }
            }
            yield return null;
        }
        DestroyFx(root);
    }

    private float AngleFrom(Vector3 from)
    {
        Vector2 d = PlayerCenter - from;
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    private static void PlaceBeam(SpriteRenderer r, Vector3 from, Vector2 dir, float length, float width)
    {
        r.transform.SetPositionAndRotation(from + (Vector3)(dir * length * 0.5f), Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg));
        r.transform.localScale = new Vector3(length, width, 1f);
    }

    private static Vector2 AngleDir(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

    private List<Vector3> RadialLines(int count, float startAngle)
    {
        List<Vector3> lines = new List<Vector3>();
        for (int i = 0; i < count; i++)
        {
            float a = startAngle + 360f * i / count;
            Vector3 m = Muzzle + (Vector3)(AngleDir(a) * 0.8f);
            lines.Add(new Vector3(m.x, m.y, a));
        }
        return lines;
    }

    /// <summary>Uma faixa fina vermelha por tiro (x, y = de onde sai; z = ângulo).</summary>
    private IEnumerator WarnLines(List<Vector3> lines, float duration, float length)
    {
        GameObject root = FxRoot("AvisoDosTiros");
        Lane[] lanes = new Lane[lines.Count];
        for (int i = 0; i < lanes.Length; i++) lanes[i] = MakeLane(root);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / duration;
            for (int i = 0; i < lanes.Length; i++)
                SetLane(lanes[i], new Vector3(lines[i].x, lines[i].y, 0f), AngleDir(lines[i].z), length, 0.35f, k, k > 0.65f);
            Pulse(t);
            yield return null;
        }
        EndWarn(root, null);
    }

    private IEnumerator PhaseTransition()
    {
        IsInvulnerable = true;
        if (bossId == BossId.Director)
        {
            foreach (EnemyBullet b in FindObjectsOfType<EnemyBullet>()) Destroy(b.gameObject); // começa a fase 2 com a tela limpa
            GameUI.Instance.ShowBanner("O Diretor", "está furioso!", 2f);
            if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(10f, 1f);
            yield return Telegraph(1.5f, true);
        }
        else
        {
            GameUI.Instance.ShowBanner(GameProgress.BossDisplayName(bossId), bossId == BossId.QueenBee ? "está furiosa!" : "está furioso!", 2f);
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

    private IEnumerator Teleport()
    {
        Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(4f, 6f);
        return TeleportTo(ClampHome((player != null ? player.position : transform.position) + (Vector3)offset));
    }

    private IEnumerator TeleportTo(Vector3 to)
    {

        // Círculo vermelho onde ele vai aparecer
        GroundWarning w = SpawnWarning(to + BodyOffset, Mathf.Clamp(BodyWidth * 0.5f, 0.9f, 1.6f));
        const float half = 0.35f;
        for (float t = 0f; t < half * 2f; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            UpdateWarning(w, t / (half * 2f));
            bool arriving = t >= half;
            if (arriving) transform.position = to;
            if (sr != null)
            {
                Color c = sr.color;
                c.a = baseColor.a * (arriving ? (t - half) / half : 1f - t / half);
                sr.color = c;
            }
            yield return null;
        }
        DestroyFx(w.root);
        transform.position = to;
        if (sr != null) sr.color = baseColor;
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

    // ----- avisos vermelhos da Rainha e do Diretor (mesma linguagem dos do Golem) -------------

    private float aimAngle;      // direção travada pelo último WarnFan
    private Vector3 dashTarget;  // fim da investida travado pelo último WarnDash
    private const float AimLineLength = 7f;

    private Collider2D bodyCollider;
    private Collider2D Body => bodyCollider != null ? bodyCollider : (bodyCollider = GetComponent<Collider2D>());
    /// <summary>Centro do corpo em relação ao pivô.</summary>
    private Vector3 BodyOffset
    {
        get
        {
            if (Body == null) return Vector3.zero;
            Vector3 o = Body.bounds.center - transform.position;
            o.z = 0f;
            return o;
        }
    }
    private float BodyWidth => Body == null ? 2f : Mathf.Clamp(Mathf.Min(Body.bounds.size.x, Body.bounds.size.y), 1.2f, 3.2f);

    private static float FanAngle(float center, int count, float spread, int i) =>
        count == 1 ? center : center - spread / 2f + spread * i / (count - 1);

    private float AngleToPlayer()
    {
        if (player == null) return aimAngle;
        Vector2 d = PlayerCenter - Muzzle;
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }

    /// <summary>O corpo pisca em vermelho enquanto prepara (igual ao Telegraph).</summary>
    private void Pulse(float t)
    {
        if (sr != null) sr.color = Color.Lerp(baseColor, new Color(1f, 0.35f, 0.35f, baseColor.a), Mathf.PingPong(t * 8f, 1f));
    }

    /// <summary>Faixa no chão: fundo claro + preenchimento que cresce com k; pisca quando travada.</summary>
    private class Lane
    {
        public SpriteRenderer bg, fill;
    }

    private Lane MakeLane(GameObject root) => new Lane
    {
        bg = BossFx.MakeSprite("Faixa", BossFx.Pixel, transform.position, Color.clear, BossFx.GroundLayer, 500, root.transform),
        fill = BossFx.MakeSprite("Carga", BossFx.Pixel, transform.position, Color.clear, BossFx.GroundLayer, 501, root.transform),
    };

    private static void SetLane(Lane lane, Vector3 from, Vector2 dir, float length, float width, float k, bool locked)
    {
        Quaternion rot = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        lane.bg.transform.SetPositionAndRotation(from + (Vector3)(dir * length * 0.5f), rot);
        lane.bg.transform.localScale = new Vector3(length, width, 1f);
        lane.bg.color = new Color(WarnRed.r, WarnRed.g, WarnRed.b, 0.42f + 0.1f * k);
        lane.fill.transform.SetPositionAndRotation(from + (Vector3)(dir * length * k * 0.5f), rot);
        lane.fill.transform.localScale = new Vector3(length * k, width, 1f);
        float blink = locked && Mathf.PingPong(Time.time * 14f, 1f) > 0.5f ? 0.25f : 0f;
        lane.fill.color = new Color(WarnRed.r, WarnRed.g + blink, WarnRed.b + blink, 0.6f + 0.2f * k);
    }

    private GameObject FxRoot(string fxName)
    {
        GameObject root = new GameObject(fxName);
        golemFx.Add(root);
        return root;
    }

    /// <summary>
    /// Leque: uma linha vermelha por tiro. Acompanha o player, trava perto do fim (aimAngle) e os
    /// tiros saem exatamente por cima das linhas. "spots" = círculos de lacaios ao mesmo tempo.
    /// </summary>
    private IEnumerator WarnFan(int count, float spread, float duration, List<Vector3> spots = null)
    {
        GameObject root = FxRoot("AvisoDoLeque");
        Lane[] lanes = new Lane[count];
        for (int i = 0; i < count; i++) lanes[i] = MakeLane(root);
        List<GroundWarning> circles = SpotWarnings(spots);

        aimAngle = AngleToPlayer();
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / duration;
            bool locked = k > 0.6f;
            if (!locked)
            {
                aimAngle = AngleToPlayer();
                if (player != null) Face(player.position);
            }
            for (int i = 0; i < count; i++)
            {
                float a = FanAngle(aimAngle, count, spread, i) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                SetLane(lanes[i], Muzzle + (Vector3)(dir * 0.8f), dir, AimLineLength, 0.35f, k, locked);
            }
            foreach (GroundWarning c in circles) UpdateWarning(c, k);
            Pulse(t);
            yield return null;
        }
        EndWarn(root, circles);
    }

    /// <summary>
    /// Investida: faixa no chão até onde ele vai parar (dashTarget). Com
    /// "burstRadius", um círculo no fim avisa a rajada que ele solta ao chegar.
    /// </summary>
    private IEnumerator WarnDash(float speed, float dashTime, float duration, float burstRadius)
    {
        GameObject root = FxRoot("AvisoDaInvestida");
        Lane lane = MakeLane(root);
        GroundWarning end = burstRadius > 0f ? SpawnWarning(transform.position, burstRadius) : null;
        Vector3 bodyOffset = BodyOffset;
        float width = BodyWidth;
        dashTarget = transform.position;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / duration;
            bool locked = k > 0.65f;
            if (!locked && player != null)
            {
                dashTarget = AimDash(speed * dashTime);
                Face(player.position);
            }
            Vector3 path = dashTarget - transform.position;
            path.z = 0f;
            Vector2 dir = path.sqrMagnitude > 0.001f ? (Vector2)path.normalized : Vector2.down;
            SetLane(lane, transform.position + bodyOffset, dir, path.magnitude + width * 0.5f, width, k, locked);
            if (end != null)
            {
                Vector3 c = dashTarget + bodyOffset;
                end.root.transform.position = new Vector3(c.x, c.y, 0f);
                UpdateWarning(end, k);
            }
            Pulse(t);
            yield return null;
        }
        EndWarn(root, null);
        if (end != null) DestroyFx(end.root);
    }

    /// <summary>
    /// Fim da investida: o CENTRO do corpo passa exatamente por cima do player e segue um pouco, sem
    /// passar da borda do chão da arena. (Antes o ponto era puxado para o raio de voo do chefe, o que
    /// entortava a direção, e a mira saía dos pés.)
    /// </summary>
    private Vector3 AimDash(float reach)
    {
        Vector3 center = transform.position + BodyOffset;
        Vector2 to = PlayerCenter - center;
        float toPlayer = to.magnitude;
        if (toPlayer < 0.05f) return transform.position;
        Vector2 dir = to / toPlayer;

        float distance = reach;
        if (NavMesh.SamplePosition(PlayerCenter, out NavMeshHit ground, 2f, NavMesh.AllAreas))
        {
            // Depois do player, até a borda do chão
            float beyond = Mathf.Max(0f, reach - toPlayer);
            if (NavMesh.Raycast(ground.position, ground.position + (Vector3)(dir * beyond), out NavMeshHit edge, NavMesh.AllAreas))
                beyond = Mathf.Max(0f, Vector2.Distance(ground.position, edge.position) - 0.5f);
            distance = Mathf.Min(reach, toPlayer + beyond);
        }
        Vector3 end = transform.position + (Vector3)(dir * distance);
        end.z = transform.position.z;
        return end;
    }

    private Vector3 PlayerCenter
    {
        get
        {
            if (player == null) return home;
            Collider2D c = player.GetComponent<Collider2D>();
            Vector3 p = c != null ? c.bounds.center : player.position;
            p.z = 0f;
            return p;
        }
    }

    private IEnumerator DashTo(Vector3 target, float speed, float maxTime)
    {
        for (float t = 0f; t < maxTime && Vector2.Distance(transform.position, target) > 0.05f && !life.IsDead; t += Time.deltaTime)
        {
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            yield return null;
        }
    }

    /// <summary>Rajada em volta: círculo no chefe e uma linha curta por direção de tiro.</summary>
    private IEnumerator WarnBurst(int count, float startAngle, float duration, List<Vector3> spots)
    {
        GameObject root = FxRoot("AvisoDaRajada");
        Lane[] lanes = new Lane[count];
        for (int i = 0; i < count; i++) lanes[i] = MakeLane(root);
        GroundWarning ring = SpawnWarning(transform.position, 1.5f);
        List<GroundWarning> circles = SpotWarnings(spots);

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            float k = t / duration;
            for (int i = 0; i < count; i++)
            {
                float a = (startAngle + 360f * i / count) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                SetLane(lanes[i], transform.position + (Vector3)(dir * 0.8f), dir, AimLineLength * 0.7f, 0.35f, k, k > 0.65f);
            }
            UpdateWarning(ring, k);
            foreach (GroundWarning c in circles) UpdateWarning(c, k);
            Pulse(t);
            yield return null;
        }
        EndWarn(root, circles);
        DestroyFx(ring.root);
    }

    /// <summary>Só os círculos onde os lacaios vão surgir.</summary>
    private IEnumerator WarnSummon(List<Vector3> spots, float duration)
    {
        List<GroundWarning> circles = SpotWarnings(spots);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (life.IsDead) yield break;
            foreach (GroundWarning c in circles) UpdateWarning(c, t / duration);
            Pulse(t);
            yield return null;
        }
        EndWarn(null, circles);
    }

    private List<GroundWarning> SpotWarnings(List<Vector3> spots)
    {
        List<GroundWarning> circles = new List<GroundWarning>();
        if (spots != null)
            foreach (Vector3 p in spots) circles.Add(SpawnWarning(p, 0.8f));
        return circles;
    }

    private void EndWarn(GameObject root, List<GroundWarning> circles)
    {
        DestroyFx(root);
        if (circles != null)
            foreach (GroundWarning c in circles) DestroyFx(c.root);
        if (sr != null) sr.color = baseColor;
    }

    private void FireFan(Vector3 origin, int count, float spreadDegrees, float speed, float centerAngle)
    {
        for (int i = 0; i < count; i++) Fire(origin, FanAngle(centerAngle, count, spreadDegrees, i), speed);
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

    // Prefab de cada ponto escolhido (mesma ordem da lista devolvida)
    private readonly List<GameObject> summonPrefabs = new List<GameObject>();
    /// <summary>Teste automático: pontos da última invocação.</summary>
    public static readonly List<Vector3> LastSummon = new List<Vector3>();

    /// <summary>
    /// Onde os próximos lacaios vão surgir (já respeitando o limite). O ponto devolvido é o do corpo;
    /// os pés (posição do agente na malha) ficam baseOffset abaixo. Os dois têm de estar no chão da
    /// arena: alguns mapas têm malha solta fora da sala, e o lacaio nascia preso do outro lado da parede.
    /// </summary>
    private List<Vector3> PickSummonPoints(int count)
    {
        List<Vector3> points = new List<Vector3>();
        summonPrefabs.Clear();
        minions.RemoveAll(m => m == null);
        if (minionPrefabs.Count == 0) return points;

        Vector3 floor = player != null ? PlayerCenter : home;
        bool hasFloor = NavMesh.SamplePosition(floor, out NavMeshHit floorHit, 3f, NavMesh.AllAreas);

        for (int tries = 0; tries < count * 10 && points.Count < count && minions.Count + points.Count < maxMinions; tries++)
        {
            GameObject prefab = minionPrefabs[Random.Range(0, minionPrefabs.Count)];
            NavMeshAgent agentPrefab = prefab.GetComponent<NavMeshAgent>();
            float lift = agentPrefab != null ? agentPrefab.baseOffset * Mathf.Abs(prefab.transform.lossyScale.y) : 0f;

            Vector3 body = transform.position + (Vector3)(Random.insideUnitCircle.normalized * Random.Range(2f, 4f));
            body.z = 0f;
            if (hasFloor && !OnArenaFloor(body, floorHit.position, out _)) continue;
            if (!OnArenaFloor(body - Vector3.up * lift, hasFloor ? floorHit.position : (Vector3?)null, out Vector3 feet)) continue;
            body = feet + Vector3.up * lift;
            if (points.Exists(p => Vector2.Distance(p, body) < 2.6f)) continue; // colados, um empurra o outro para fora do círculo
            points.Add(body);
            summonPrefabs.Add(prefab);
        }
        return points;
    }

    private bool OnArenaFloor(Vector3 point, Vector3? connectedTo, out Vector3 onMesh)
    {
        onMesh = point;
        if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 0.6f, NavMesh.AllAreas)) return false;
        onMesh = new Vector3(hit.position.x, hit.position.y, 0f);
        if (gate != null && !gate.IsInside(onMesh)) return false;
        if (!connectedTo.HasValue) return true;
        NavMeshPath path = new NavMeshPath();
        return NavMesh.CalculatePath(connectedTo.Value, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    private void SummonAt(List<Vector3> points)
    {
        LastSummon.Clear();
        for (int i = 0; i < points.Count && i < summonPrefabs.Count; i++)
        {
            minions.Add(Instantiate(summonPrefabs[i], points[i], Quaternion.identity));
            LastSummon.Add(points[i]);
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

    /// <summary>Rainha e Diretor: vermelho mais forte, para aparecer em cima da grama e do piso claro.</summary>
    private static readonly Color WarnRed = new Color(1f, 0.06f, 0.08f);
    private Color Warn => bossId == BossId.Golem ? WarnColor : WarnRed;
    private float WarnBoost => bossId == BossId.Golem ? 0f : 0.2f;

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

    private void ClearFx()
    {
        foreach (GameObject go in golemFx)
            if (go != null) Destroy(go);
        golemFx.Clear();
    }

    private void CleanupGolem()
    {
        damageMultiplier = 1f;
        ClearFx();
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
        if (AudioLibrary.Instance != null) GameSfx.Play(AudioLibrary.Instance.stepStone, 0.7f, 0.5f, 0.6f);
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

        w.fill = BossFx.MakeSprite("Carga", BossFx.Disc, center, new Color(Warn.r, Warn.g, Warn.b, 0.25f),
                                   BossFx.GroundLayer, 500, w.root.transform);
        w.fill.transform.localScale = Vector3.zero;
        w.ring = BossFx.MakeSprite("Borda", BossFx.Ring, center, new Color(Warn.r, Warn.g, Warn.b, 0.5f),
                                   BossFx.GroundLayer, 501, w.root.transform);
        w.ring.transform.localScale = Vector3.one * radius * 2f;
        w.light = BossFx.AddLight(w.root, Warn, 0f, radius * 1.3f);
        return w;
    }

    /// <summary>k = 0..1: o preenchimento cresce até a borda; no fim a borda pisca (vai bater!).</summary>
    private void UpdateWarning(GroundWarning w, float k)
    {
        if (w == null || w.root == null) return;
        w.fill.transform.localScale = Vector3.one * w.radius * 2f * k;
        w.fill.color = new Color(Warn.r, Warn.g, Warn.b, 0.22f + 0.23f * k + WarnBoost);
        float blink = k > 0.75f && Mathf.PingPong(Time.time * 14f, 1f) > 0.5f ? 1f : 0f;
        w.ring.color = new Color(1f, Warn.g + 0.55f * blink, Warn.b + 0.4f * blink, 0.5f + 0.5f * k);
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
        CutIn.Hide();
        if (scaleFire != null) scaleFire.StopEmitting();
        if (sr != null) sr.color = baseColor;
        foreach (GameObject m in minions)
            if (m != null) Destroy(m);
        minions.Clear();
        ClearFx(); // avisos vermelhos no chão
        foreach (EnemyBullet b in FindObjectsOfType<EnemyBullet>()) Destroy(b.gameObject); // tiros no ar
        if (bossId == BossId.Golem) CleanupGolem();
    }
}
