using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Movimento e comportamento dos inimigos comuns (pathfinding pelo NavMesh de cada cena).
///
/// Antes eles andavam em linha reta até o player e machucavam só de encostar: ficar parado
/// batendo com a espada resolvia tudo. Agora (EnemyCoordinator distribui as posições e a vez):
///  - Rondar: longe do player, passeia perto de onde nasceu.
///  - Cercar: vai para uma posição em volta do player, logo fora do alcance da espada, e ronda.
///  - Preparar: na sua vez, para, achata e pisca (~0,35 s): é a janela para esquivar ou bater antes.
///  - Avançar: pulo rápido até onde o player estava; só machuca por contato durante o avanço.
///  - Recuar: sai em diagonal e espera um tempo aleatório antes de tentar de novo.
///  - Atordoar: ao tomar dano para um instante; com dois golpes seguidos recua para longe.
/// À distância (abelha soldado): mantém distância, ronda de lado e se afasta se o player chegar perto.
/// Cada inimigo tem uma "personalidade" (velocidade, paciência, lado que ronda, chance de fingir).
/// </summary>
public abstract class EnemyMovement : MonoBehaviour
{
    protected NavMeshAgent agent;
    protected Transform target;
    protected Animator animator;
    [SerializeField] protected float chaseRadius = 10f;
    protected bool isTargetDefined;
    protected new Rigidbody2D rigidbody2D;

    /// <summary>Inimigo de longa distância (fica longe e atira).</summary>
    protected virtual bool IsRanged => false;

    /// <summary>Multiplicador de velocidade a cada instante (o slime anda "aos pulinhos").</summary>
    protected virtual float SpeedPulse => 1f;

    /// <summary>Estado atual (teste automático / depuração).</summary>
    public string StateName => state.ToString();
    public int Lunges { get; private set; }
    public int Feints { get; private set; }
    public static int TotalLunges, TotalFeints, TotalRetreats; // teste automático

    private enum State { Wander, Engage, Windup, Lunge, Recover, Stagger }
    private State state = State.Wander;
    private float stateUntil;
    private bool initialized;
    private float baseSpeed;
    private Vector3 home;
    private Vector3 wanderPoint;
    private float nextWander;
    private float nextRepath;
    private float nextAttackTime;
    private float contactUntil;
    private Vector3 lungeTarget;
    private Vector3 recoverPoint;
    private float lastMoveTime = -10f;
    private bool animMoving;
    private float lastFlip = -10f;
    private Coroutine action;
    private SpriteRenderer sprite;
    private Color baseColor = Color.white;
    private Vector3 baseScale;
    private float recentHitTime = -10f;
    private int recentHits;
    private float holdUntil;
    private bool sleeping;
    private bool frozen;
    private bool hasHome;

    // Personalidade
    private float speedMul, waitMin, waitMax, feintChance, ringJitter;
    private int strafeSign;
    private bool directChase; // gárgulas: perseguem como antes, mas com o ataque novo

    /// <summary>
    /// Tipo do inimigo pela textura do desenho ("gargula", "greenslime"...). Pelo nome não dá: as
    /// gárgulas do Campus Leste estão na cena com o nome "GreenSlime Variant".
    /// </summary>
    private string Kind => sprite != null && sprite.sprite != null && sprite.sprite.texture != null
        ? sprite.sprite.texture.name.ToLower() : name.ToLower();

    public bool IsGargoyle => Kind.Contains("garg");
    public bool IsSlime => Kind.Contains("slime");

    protected void Awake()
    {
        rigidbody2D = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        agent = GetComponent<NavMeshAgent>();
        agent.updateRotation = false;
        agent.updateUpAxis = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance; // muitos inimigos: evita o custo da alta
        sprite = GetComponent<SpriteRenderer>();
    }

    /// <summary>
    /// Só chama o NavMeshAgent quando ele está sobre o NavMesh (senão o SetDestination
    /// gera erro a cada frame). O pathfinding depende do NavMesh assado de cada cena.
    /// </summary>
    protected bool EnsureNavMesh()
    {
        return agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
    }

    /// <summary>Machuca o player por contato agora? (só durante o avanço, para os comuns)</summary>
    public virtual bool DealsContactDamage => Time.time < contactUntil;

    /// <summary>Usado pelo PlayerLife: inimigos sem este componente (chefes) machucam sempre.</summary>
    public static bool CanHurtOnContact(Collider2D collider)
    {
        BossController boss = collider.GetComponentInParent<BossController>();
        if (boss != null) return boss.DealsContactDamage;
        EnemyMovement m = collider.GetComponentInParent<EnemyMovement>();
        return m == null || !m.enabled || m.DealsContactDamage;
    }

    private void Init()
    {
        initialized = true;
        baseSpeed = agent.speed; // o SlimeMovement já sorteou a dele no Start
        CaptureHome();
        baseScale = transform.localScale;
        if (sprite != null) baseColor = sprite.color;
        speedMul = Random.Range(0.88f, 1.1f);
        waitMin = Random.Range(0.6f, 1.1f);
        waitMax = waitMin + Random.Range(0.6f, 1.2f);
        feintChance = Random.Range(0.1f, 0.3f);
        ringJitter = Random.Range(-0.2f, 0.35f);
        strafeSign = Random.value < 0.5f ? -1 : 1;
        directChase = IsGargoyle;
        nextAttackTime = Time.time + Random.Range(0.4f, 1.4f);
    }

    protected void OnDisable()
    {
        EnemyCoordinator.Leave(this);
        if (action != null) { StopCoroutine(action); action = null; }
        ResetLook();
    }

    /// <summary>Guarda o lugar original (para rondar e para voltar quando o player descansa).</summary>
    protected void CaptureHome()
    {
        if (hasHome) return;
        hasHome = true;
        home = transform.position;
    }

    /// <summary>
    /// Player descansou na cafeteira: todos os inimigos comuns vivos voltam ao lugar original e param
    /// de lutar; os tiros no ar somem.
    /// </summary>
    public static void ReturnAllHome()
    {
        foreach (EnemyMovement e in FindObjectsOfType<EnemyMovement>()) e.ReturnHome();
        foreach (EnemyBullet b in FindObjectsOfType<EnemyBullet>()) Destroy(b.gameObject);
    }

    protected virtual void ReturnHome()
    {
        EnemyLife l = GetComponent<EnemyLife>();
        if (!hasHome || !enabled || dead || (l != null && l.IsDefeated) || GetComponent<BossController>() != null) return;
        if (action != null) { StopCoroutine(action); action = null; }
        EnemyCoordinator.Leave(this);
        ResetLook();
        state = State.Wander;
        contactUntil = 0f;
        recentHits = 0;
        nextWander = Time.time + Random.Range(1f, 3f);
        nextAttackTime = Time.time + Random.Range(0.6f, 1.4f);
        if (EnsureNavMesh())
        {
            AgentPush.Teleport(agent, home);
            agent.isStopped = sleeping || frozen;
        }
        else transform.position = home;
        if (rigidbody2D != null && rigidbody2D.bodyType != RigidbodyType2D.Static) rigidbody2D.velocity = Vector2.zero;
    }

    /// <summary>
    /// Congela (para no lugar, cancela o golpe e trava a animação) enquanto o player conversa.
    /// Devolve true se está congelado.
    /// </summary>
    protected bool HandleFreeze()
    {
        if (EnemyFreeze.Active)
        {
            if (!frozen)
            {
                frozen = true;
                contactUntil = 0f;
                if (action != null)
                {
                    StopCoroutine(action);
                    action = null;
                    ResetLook();
                    state = State.Engage;
                }
                EnemyCoordinator.ReleaseToken(this);
                if (animator != null) animator.speed = 0f;
            }
            if (EnsureNavMesh() && agent.updatePosition) { agent.isStopped = true; agent.velocity = Vector3.zero; }
            return true;
        }
        if (frozen)
        {
            frozen = false;
            if (animator != null) animator.speed = 1f;
            if (EnsureNavMesh()) agent.isStopped = sleeping;
            // Não ataca no mesmo instante em que a conversa acaba
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + Random.Range(0.7f, 1.3f));
            holdUntil = 0f;
        }
        return false;
    }

    private EnemyLife life;
    private bool dead;

    /// <summary>Morreu: para de se mover e de atacar (a animação de morte toca por 0,6 s).</summary>
    private void StopForDeath()
    {
        dead = true;
        contactUntil = 0f;
        if (frozen && animator != null) animator.speed = 1f; // a animação de morte precisa tocar
        if (action != null) { StopCoroutine(action); action = null; }
        EnemyCoordinator.Leave(this);
        ResetLook();
        if (EnsureNavMesh()) { agent.isStopped = true; agent.velocity = Vector3.zero; }
    }

    protected void Update()
    {
        if (dead) return;
        if (life == null) life = GetComponent<EnemyLife>();
        if (life != null && life.IsDefeated) { StopForDeath(); return; }
        if (HandleFreeze()) return;
        if (!EnsureNavMesh()) return;
        if (!agent.updatePosition)
        {
            AgentPush.Recover(agent); // empurrão interrompido no meio: devolve o controle
            if (!agent.updatePosition) return; // sendo empurrado (knockback/orbe/avanço)
        }
        if (!initialized) Init();
        DetectPlayer();
        if (!isTargetDefined) return;

        float distance = Vector2.Distance(transform.position, target.position);
        bool engaged = state != State.Wander;
        // Desempenho (áreas cheias de inimigos): longe do player e sem lutar, quase não faz nada
        if (!engaged && distance > 18f)
        {
            if (!sleeping)
            {
                sleeping = true;
                agent.isStopped = true;
                if (animator != null) animator.enabled = false;
            }
            return;
        }
        if (sleeping)
        {
            sleeping = false;
            agent.isStopped = false;
            if (animator != null) animator.enabled = true;
        }

        if (!engaged && distance <= chaseRadius && !LongWayAround())
        {
            state = State.Engage;
            if (!directChase) EnemyCoordinator.Join(this, IsRanged); // gárgula não ocupa lugar no cerco
        }
        else if (engaged && distance > chaseRadius * 1.6f) { Disengage(); }

        switch (state)
        {
            case State.Wander: Wander(); break;
            case State.Engage: Engage(distance); break;
            case State.Recover:
                agent.isStopped = false;
                if (Time.time < stateUntil) MoveTo(recoverPoint);
                else state = State.Engage;
                break;
            case State.Stagger:
                if (Time.time >= stateUntil) { agent.isStopped = false; state = State.Engage; }
                else agent.isStopped = true;
                break;
            // Windup e Lunge são conduzidos por corrotina
        }
        UpdateAnimation();
    }

    private void Disengage()
    {
        state = State.Wander;
        EnemyCoordinator.Leave(this);
        if (action != null) { StopCoroutine(action); action = null; }
        ResetLook();
        agent.isStopped = false;
    }

    // ---------------------------------------------------------------- estados

    private void Wander()
    {
        agent.speed = baseSpeed * 0.35f;
        if (Time.time >= nextWander || (!agent.pathPending && agent.remainingDistance < 0.2f))
        {
            nextWander = Time.time + Random.Range(2f, 4.5f);
            Vector3 p = home + (Vector3)(Random.insideUnitCircle * 2.5f);
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) wanderPoint = hit.position;
            agent.SetDestination(wanderPoint);
        }
    }

    private void Engage(float distance)
    {
        Vector3 player = target.position;

        // Do outro lado de um muro/penhasco: espera olhando, em vez de sair correndo para dar a volta
        if (LongWayAround())
        {
            agent.isStopped = true;
            return;
        }

        if (IsRanged)
        {
            // Mantém distância: se o player chegou perto, foge para longe dele
            Vector3 goal = distance < 3f
                ? player + (transform.position - player).normalized * EnemyCoordinator.RangedRing
                : EnemyCoordinator.GetSlot(this, player, true, ringJitter);
            agent.speed = baseSpeed * speedMul * (distance < 3f ? 1.1f : 0.7f);
            if (Time.time < holdUntil) { agent.isStopped = true; return; }
            agent.isStopped = false;
            MoveTo(InFrontOfWalls(player, goal + Strafe(player, 0.8f)));
            return;
        }

        if (directChase)
        {
            // Movimento antigo: vai direto até o player. Só para um pouco antes para o golpe ter aviso.
            agent.speed = baseSpeed * speedMul;
            bool close = distance < 1.6f;
            agent.isStopped = close;
            if (!close) MoveTo(player);
            if (distance < 2.4f && Time.time >= nextAttackTime && EnemyCoordinator.TryTakeToken(this, false))
                action = StartCoroutine(Attack());
            return;
        }

        Vector3 slot = EnemyCoordinator.GetSlot(this, player, false, ringJitter);
        float toSlot = Vector2.Distance(transform.position, slot);
        // Longe da posição: corre; perto dela: ronda de lado, mais devagar
        agent.speed = baseSpeed * speedMul * (toSlot > 1.2f || distance > 4f ? 0.95f : 0.5f) * SpeedPulse;
        agent.isStopped = false;

        Vector2 me = transform.position - player, slotDir = slot - player;
        float ring = EnemyCoordinator.MeleeRing + ringJitter;
        float myAngle = Mathf.Atan2(me.y, me.x);
        float diff = Mathf.DeltaAngle(myAngle * Mathf.Rad2Deg, Mathf.Atan2(slotDir.y, slotDir.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        Vector3 dest = slot;
        if (distance > ring + 1.3f) dest = player + (Vector3)(me.normalized * ring); // longe: chega perto primeiro, pelo lado em que está
        else if (Mathf.Abs(diff) > 0.9f)
        {
            // A posição está do outro lado: dá a volta pelo anel (não passa na frente da espada)
            float a = myAngle + Mathf.Sign(diff) * 0.8f;
            dest = player + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * ring;
        }
        else if (toSlot < 0.7f) dest = slot + Strafe(player, 0.6f);

        // O player veio para cima: não recua junto com ele (parecia que fugia). Só anda de lado...
        Vector2 toDest = dest - player;
        if (distance < ring && toDest.magnitude > distance)
            dest = player + (Vector3)(toDest.normalized * Mathf.Max(distance, 0.9f));
        // ...e reage logo
        if (distance < 1.5f) nextAttackTime = Mathf.Min(nextAttackTime, Time.time + 0.45f);
        MoveTo(InFrontOfWalls(player, dest));

        bool ready = Time.time >= nextAttackTime && distance < EnemyCoordinator.MeleeRing + 1.2f;
        if (ready && EnemyCoordinator.TryTakeToken(this, false))
            action = StartCoroutine(Attack());
    }

    private Vector3 Strafe(Vector3 player, float amount)
    {
        Vector2 toMe = (transform.position - player).normalized;
        Vector2 side = new Vector2(-toMe.y, toMe.x) * strafeSign;
        return (Vector3)(side * amount * (0.6f + 0.4f * Mathf.Sin(Time.time * 1.7f + ringJitter * 10f)));
    }

    private float nextDetourCheck;
    private bool longWay;
    private static NavMeshPath detourPath;
    /// <summary>Teste automático: inimigo esperando atrás de um muro.</summary>
    public bool WaitingBehindWall => longWay;

    /// <summary>O caminho até o player é muito maior que a distância? (há um muro entre os dois)</summary>
    private bool LongWayAround()
    {
        if (Time.time < nextDetourCheck) return longWay;
        nextDetourCheck = Time.time + Random.Range(0.3f, 0.45f);
        longWay = false;
        // A posição do agent fica fora do plano da malha (z): o Raycast só funciona a partir de um ponto dela
        if (!NavMesh.SamplePosition(agent.nextPosition, out NavMeshHit mine, 1.5f, NavMesh.AllAreas)) return false;
        if (!NavMesh.SamplePosition(target.position, out NavMeshHit at, 1.5f, NavMesh.AllAreas)) return false;
        Vector3 from = mine.position, to = at.position;
        if (!NavMesh.Raycast(from, to, out _, NavMesh.AllAreas)) return false; // caminho livre
        if (detourPath == null) detourPath = new NavMeshPath();
        if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, detourPath) || detourPath.status != NavMeshPathStatus.PathComplete)
            return longWay = true;
        float length = 0f;
        Vector3[] corners = detourPath.corners;
        for (int i = 1; i < corners.Length; i++) length += Vector2.Distance(corners[i - 1], corners[i]);
        return longWay = length > Vector2.Distance(from, to) * 2f + 4f;
    }

    /// <summary>
    /// Traz o destino para o lado de cá da parede. Em lugar apertado a posição em volta do player caía
    /// atrás de um muro: o caminho até ela dava uma volta enorme e o inimigo saía correndo para longe.
    /// </summary>
    private static Vector3 InFrontOfWalls(Vector3 player, Vector3 goal)
    {
        if (!NavMesh.SamplePosition(player, out NavMeshHit at, 1.2f, NavMesh.AllAreas)) return player;
        goal.z = at.position.z;
        if (!NavMesh.Raycast(at.position, goal, out NavMeshHit wall, NavMesh.AllAreas)) return goal;
        Vector3 back = at.position - wall.position;
        return wall.position + Vector3.ClampMagnitude(back, 0.1f);
    }

    private void MoveTo(Vector3 goal)
    {
        if (Time.time < nextRepath) return;
        nextRepath = Time.time + Random.Range(0.14f, 0.22f); // recalcula o caminho aos poucos, não todo mundo no mesmo quadro
        if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)) goal = hit.position;
        agent.SetDestination(goal);
    }

    private IEnumerator Attack()
    {
        // Preparar: para, achata e pisca (o player vê que vem golpe)
        state = State.Windup;
        if (animator != null && IsSlime) animator.SetTrigger("Attack"); // animação de ataque do slime
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        float windup = Random.Range(0.3f, 0.45f);
        bool feint = Random.value < feintChance;
        float elapsed = 0f;
        while (elapsed < windup)
        {
            if (target == null) break;
            Face(target.position - transform.position);
            float k = elapsed / windup;
            SetLook(1f + 0.15f * k, 1f - 0.2f * k, Color.Lerp(baseColor, new Color(1f, 0.55f, 0.5f, baseColor.a), Mathf.PingPong(elapsed * 10f, 1f)));
            if (feint && k > 0.5f) break; // finge: começa e desiste
            elapsed += Time.deltaTime;
            yield return null;
        }
        ResetLook();

        if (feint || target == null)
        {
            Feints++; TotalFeints++;
            EnemyCoordinator.ReleaseToken(this);
            Recover(0.4f, 0.9f);
            action = null;
            yield break;
        }

        // Avançar: pulo rápido até onde o player está (um pouco além), preso à borda do NavMesh
        state = State.Lunge;
        Lunges++; TotalLunges++;
        Vector3 from = transform.position;
        lungeTarget = target.position;
        Vector2 dir = ((Vector2)(lungeTarget - from)).normalized;
        float dist = Mathf.Clamp(Vector2.Distance(from, lungeTarget) + 0.5f, 1f, 3.2f);
        contactUntil = Time.time + 0.32f;
        Face(dir);
        SetLook(0.85f, 1.2f, baseColor); // estica no pulo
        yield return AgentPush.Push(agent, dir * dist, 0.22f);
        ResetLook();

        EnemyCoordinator.ReleaseToken(this);
        Recover(0.5f, 0.9f);
        action = null;
    }

    private void Recover(float minTime, float maxTime)
    {
        state = State.Recover;
        stateUntil = Time.time + Random.Range(minTime, maxTime);
        nextAttackTime = stateUntil + Random.Range(waitMin, waitMax);
        if (target == null || !EnsureNavMesh()) return;
        // Sai em diagonal, para longe do player
        Vector2 away = ((Vector2)(transform.position - target.position)).normalized;
        float turn = Random.Range(30f, 60f) * strafeSign * Mathf.Deg2Rad;
        Vector2 diag = new Vector2(away.x * Mathf.Cos(turn) - away.y * Mathf.Sin(turn), away.x * Mathf.Sin(turn) + away.y * Mathf.Cos(turn));
        recoverPoint = InFrontOfWalls(transform.position, transform.position + (Vector3)(diag * 1.7f));
        agent.speed = baseSpeed * speedMul * 0.8f;
        nextRepath = 0f;
    }

    /// <summary>Chamado pelo EnemyLife ao tomar dano.</summary>
    public void OnDamaged()
    {
        if (!initialized || !isActiveAndEnabled) return;
        // Golpe no meio do avanço: o knockback (AgentPush) assume o empurrão e o avanço é cancelado
        if (action != null) { StopCoroutine(action); action = null; }
        ResetLook();
        EnemyCoordinator.ReleaseToken(this);
        contactUntil = 0f;

        recentHits = Time.time - recentHitTime < 1.5f ? recentHits + 1 : 1;
        recentHitTime = Time.time;
        if (recentHits >= 2)
        {
            // Dois golpes seguidos: recua para longe e deixa outro tentar
            recentHits = 0;
            TotalRetreats++;
            Recover(0.7f, 1.1f);
            nextAttackTime += 0.8f;
            return;
        }
        state = State.Stagger;
        stateUntil = Time.time + 0.3f;
        nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.6f);
        // isStopped fica por conta do empurrão; sem empurrão (ex.: sem NavMesh) o Stagger termina sozinho
    }

    /// <summary>Fica parado um instante (ex.: abelha preparando o tiro).</summary>
    public void HoldStill(float seconds) => holdUntil = Time.time + seconds;

    // ---------------------------------------------------------------- aparência

    private void Face(Vector2 dir)
    {
        if (Mathf.Abs(dir.x) < 0.01f) return;
        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * (dir.x > 0 ? 1 : -1);
        transform.localScale = s;
    }

    private void FaceIfNeeded(Vector2 look)
    {
        bool wantsRight = look.x > 0f;
        bool isRight = transform.localScale.x > 0f;
        if (wantsRight == isRight) return;
        lastFlip = Time.time;
        Face(look);
    }

    private void SetLook(float sx, float sy, Color color)
    {
        float sign = Mathf.Sign(transform.localScale.x);
        transform.localScale = new Vector3(Mathf.Abs(baseScale.x) * sx * sign, baseScale.y * sy, baseScale.z);
        if (sprite != null) sprite.color = color;
    }

    private void ResetLook()
    {
        if (!initialized) return;
        float sign = Mathf.Sign(transform.localScale.x);
        transform.localScale = new Vector3(Mathf.Abs(baseScale.x) * sign, baseScale.y, baseScale.z);
        if (sprite != null) sprite.color = baseColor;
    }

    private void UpdateAnimation()
    {
        if (animator == null) return;
        Vector3 v = agent.velocity;
        if (v.sqrMagnitude > 0.04f || state == State.Lunge) lastMoveTime = Time.time;
        // "andando" só muda depois de um tempinho parado: o slime (aos pulinhos) não fica reiniciando a animação
        bool moving = Time.time - lastMoveTime < 0.3f;
        if (moving != animMoving) { animMoving = moving; animator.SetBool("isMoving", moving); }
        Vector3 dir = v.sqrMagnitude > 0.04f ? v.normalized : Vector3.zero;
        if (dir != Vector3.zero) { animator.SetFloat("Horizontal", dir.x); animator.SetFloat("Vertical", dir.y); }

        // Lutando: olha para o player; andando: para onde vai. Vira no máximo a cada 0,3 s e com folga
        // (antes o lado trocava a cada quadro, espelhando o slime parado)
        if (state == State.Windup || state == State.Lunge) return;
        Vector2 look = state == State.Wander || target == null ? (Vector2)dir : (Vector2)(target.position - transform.position);
        if (Mathf.Abs(look.x) > (state == State.Wander ? 0.3f : 0.35f) && Time.time - lastFlip > 0.3f) FaceIfNeeded(look);
    }

    private void DetectPlayer()
    {
        if (target != null && target.gameObject.activeInHierarchy) { isTargetDefined = true; return; }
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        target = player != null ? player.transform : null;
        isTargetDefined = target != null;
    }
}
