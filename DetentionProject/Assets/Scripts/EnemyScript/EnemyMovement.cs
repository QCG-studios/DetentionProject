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
    private Coroutine action;
    private SpriteRenderer sprite;
    private Color baseColor = Color.white;
    private Vector3 baseScale;
    private float recentHitTime = -10f;
    private int recentHits;
    private float holdUntil;

    // Personalidade
    private float speedMul, waitMin, waitMax, feintChance, ringJitter;
    private int strafeSign;

    protected void Awake()
    {
        rigidbody2D = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        agent = GetComponent<NavMeshAgent>();
        agent.updateRotation = false;
        agent.updateUpAxis = false;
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
        EnemyMovement m = collider.GetComponentInParent<EnemyMovement>();
        return m == null || !m.enabled || m.DealsContactDamage;
    }

    private void Init()
    {
        initialized = true;
        baseSpeed = agent.speed; // o SlimeMovement já sorteou a dele no Start
        home = transform.position;
        baseScale = transform.localScale;
        if (sprite != null) baseColor = sprite.color;
        speedMul = Random.Range(0.88f, 1.1f);
        waitMin = Random.Range(0.6f, 1.1f);
        waitMax = waitMin + Random.Range(0.6f, 1.2f);
        feintChance = Random.Range(0.1f, 0.3f);
        ringJitter = Random.Range(-0.2f, 0.35f);
        strafeSign = Random.value < 0.5f ? -1 : 1;
        nextAttackTime = Time.time + Random.Range(0.4f, 1.4f);
    }

    protected void OnDisable()
    {
        EnemyCoordinator.Leave(this);
        if (action != null) { StopCoroutine(action); action = null; }
        ResetLook();
    }

    protected void Update()
    {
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
        if (!engaged && distance <= chaseRadius) { state = State.Engage; EnemyCoordinator.Join(this, IsRanged); }
        else if (engaged && distance > chaseRadius * 1.6f) { Disengage(); }

        switch (state)
        {
            case State.Wander: Wander(); break;
            case State.Engage: Engage(distance); break;
            case State.Recover:
            case State.Stagger:
                if (Time.time >= stateUntil) { agent.isStopped = false; state = State.Engage; }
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

        if (IsRanged)
        {
            // Mantém distância: se o player chegou perto, foge para longe dele
            Vector3 goal = distance < 3f
                ? player + (transform.position - player).normalized * EnemyCoordinator.RangedRing
                : EnemyCoordinator.GetSlot(this, player, true, ringJitter);
            agent.speed = baseSpeed * speedMul * (distance < 3f ? 1.1f : 0.7f);
            if (Time.time < holdUntil) { agent.isStopped = true; return; }
            agent.isStopped = false;
            MoveTo(goal + Strafe(player, 0.8f));
            return;
        }

        Vector3 slot = EnemyCoordinator.GetSlot(this, player, false, ringJitter);
        float toSlot = Vector2.Distance(transform.position, slot);
        // Longe da posição: corre; perto dela: ronda de lado, mais devagar
        agent.speed = baseSpeed * speedMul * (toSlot > 1.2f || distance > 4f ? 0.95f : 0.5f) * SpeedPulse;
        agent.isStopped = false;

        // Se a posição está do outro lado, dá a volta pelo anel (não passa na frente da espada)
        Vector2 me = transform.position - player, slotDir = slot - player;
        float myAngle = Mathf.Atan2(me.y, me.x);
        float diff = Mathf.DeltaAngle(myAngle * Mathf.Rad2Deg, Mathf.Atan2(slotDir.y, slotDir.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        Vector3 dest = slot;
        if (Mathf.Abs(diff) > 0.9f)
        {
            float a = myAngle + Mathf.Sign(diff) * 0.8f;
            float r = Mathf.Max(EnemyCoordinator.MeleeRing + ringJitter, me.magnitude);
            dest = player + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
        }
        else if (toSlot < 0.7f) dest = slot + Strafe(player, 0.6f);
        MoveTo(dest);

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

    private void MoveTo(Vector3 goal)
    {
        if (Time.time < nextRepath) return;
        nextRepath = Time.time + 0.12f;
        if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 1.2f, NavMesh.AllAreas)) goal = hit.position;
        agent.SetDestination(goal);
    }

    private IEnumerator Attack()
    {
        // Preparar: para, achata e pisca (o player vê que vem golpe)
        state = State.Windup;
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
            Recover(0.5f, 1.6f);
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
        agent.isStopped = false;
        agent.speed = baseSpeed * speedMul * 0.8f;
        nextRepath = 0f;
        MoveTo(transform.position + (Vector3)(diag * 2.2f));
    }

    /// <summary>Chamado pelo EnemyLife ao tomar dano.</summary>
    public void OnDamaged()
    {
        if (!initialized || !isActiveAndEnabled) return;
        // No meio do avanço o pulo termina normalmente (cortar a corrotina deixava o empurrão pela metade)
        if (state == State.Lunge) { recentHitTime = Time.time; return; }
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
            Recover(1f, 1.6f);
            nextAttackTime += 0.8f;
            return;
        }
        state = State.Stagger;
        stateUntil = Time.time + 0.25f;
        nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.6f);
        if (EnsureNavMesh()) agent.isStopped = true;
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
        bool moving = v.sqrMagnitude > 0.01f || state == State.Lunge;
        animator.SetBool("isMoving", moving);
        Vector3 dir = state == State.Lunge ? (lungeTarget - transform.position).normalized : v.normalized;
        animator.SetFloat("Horizontal", dir.x);
        animator.SetFloat("Vertical", dir.y);
        if (state != State.Windup && state != State.Lunge && Mathf.Abs(dir.x) > 0.05f) Face(dir);
    }

    private void DetectPlayer()
    {
        if (target != null && target.gameObject.activeInHierarchy) { isTargetDefined = true; return; }
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        target = player != null ? player.transform : null;
        isTargetDefined = target != null;
    }
}
