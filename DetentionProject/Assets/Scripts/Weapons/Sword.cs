using System.Collections;
using UnityEngine;

/// <summary>
/// Ataque com a espada.
///
/// Mudanças em relação à versão original:
/// - Hitbox em arco gerado por código, centrado na direção da mira (a polígono antigo
///   era muito comprido e deslocado para cima, acertando onde a espada não passava);
/// - A hitbox fica ativa só na parte do golpe em que a lâmina passa (janela ativa);
/// - O player anda devagar durante o golpe (quando não há avanço até um inimigo);
/// - Combo: o terceiro golpe seguido tem arco maior, 1 de dano a mais e empurra mais;
/// - Buffer de ataque: apertar perto do fim do golpe já encadeia o próximo;
/// - Cada golpe tem um id (SwingId) para cada inimigo tomar no máximo 1 dano por golpe,
///   sem a espera de invencibilidade comer golpes seguidos;
/// - Esquivar no meio do golpe não deixa mais a espada travada;
/// - Avanço só quando há um inimigo comum (não chefe) na mira: o player gruda nele;
///   sem alvo o golpe sai parado;
/// - A animação do golpe vira para a direção do ataque (cima, baixo ou lado);
/// - Com controle, uma mira (GamepadAimReticle) segue o analógico direito.
/// </summary>
public class Sword : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private PlayerInputReader input;

    [SerializeField] private GameObject player;
    [SerializeField] private GameObject swordCollision;
    [SerializeField] private GameObject playerHand;
    [SerializeField] private GameObject SwordTrail;

    private Animator _swordAnimator;
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private GameObject activeWeapon;

    [Header("Golpe")]
    [SerializeField] private float swingDuration = 0.28f;
    [SerializeField] private float activeStart = 0.03f;
    [SerializeField] private float activeEnd = 0.18f;
    [SerializeField] private float bufferWindow = 0.15f;
    [SerializeField] private float moveSpeedWhileAttacking = 0.45f;

    [Header("Avanço e atração")]
    [Tooltip("Duração do avanço até o inimigo (só existe avanço quando há um alvo).")]
    [SerializeField] private float lungeDuration = 0.08f;
    [Tooltip("Distância máxima para o golpe grudar num inimigo.")]
    [SerializeField] private float magnetRange = 1.75f;
    [SerializeField] private float magnetAngle = 60f;
    [Tooltip("Distância em que o player para na frente do inimigo.")]
    [SerializeField] private float magnetStopDistance = 0.6f;

    [Header("Hitbox (arco)")]
    [SerializeField] private float hitboxInnerRadius = 0.15f;
    [SerializeField] private float hitboxOuterRadius = 1.6f;
    [SerializeField] private float hitboxArcDegrees = 150f;
    [SerializeField] private float hitboxHeightOffset = 0.25f;

    /// <summary>Incrementado a cada golpe (usado pelo EnemyLife para 1 dano por golpe).</summary>
    public static int SwingId { get; private set; }

    /// <summary>Dano do golpe atual: o Núcleo do Golem dobra a força; o terceiro golpe do combo soma 1.</summary>
    public static int Damage => BaseDamage + (IsFinisher ? 1 : 0);
    public static int BaseDamage => GameProgress.Data.hasGolemCore ? 2 : 1;
    /// <summary>O golpe atual é o terceiro do combo.</summary>
    public static bool IsFinisher { get; private set; }

    private const float ComboWindow = 0.35f;
    private int comboStep;
    private float lastSwingEnd = -10f;
    private Vector3 trailScale = Vector3.one, hitboxScale = Vector3.one;

    private SpriteRenderer playerSpriteRenderer;
    private SpriteRenderer weaponSpriteRenderer;
    private PlayerMovement movement;
    private GamepadAimReticle reticle;

    private bool canAttack = true;
    private bool isAttacking = false;
    private bool bufferedAttack;
    private float swingTimer;

    private void OnEnable()
    {
        input.AttackEvent += OnAttack;
        if (Reticle != null) Reticle.SetWeaponEnabled(true);
    }

    private void OnDisable()
    {
        input.AttackEvent -= OnAttack;
        ResetSwing(); // ex.: esquiva desativa a arma no meio do golpe
        if (reticle != null) reticle.SetWeaponEnabled(false);
    }

    private void OnDestroy()
    {
        if (reticle != null) Destroy(reticle.gameObject);
    }

    /// <summary>Mira do controle (recriada se a troca de cena a destruiu).</summary>
    private GamepadAimReticle Reticle
    {
        get
        {
            if (reticle == null && player != null)
            {
                reticle = GamepadAimReticle.Create(player.transform, Vector3.up * hitboxHeightOffset);
                reticle.SetWeaponEnabled(isActiveAndEnabled);
            }
            return reticle;
        }
    }

    private void OnAttack()
    {
        if (PlayerItems.IsDrinking || Loader.IsLoading) return; // bebendo café / trocando de cena
        PlayerLife life = player.GetComponent<PlayerLife>();
        if (life != null && life.IsDead) return;

        if (canAttack && !isAttacking)
        {
            Attack();
        }
        else if (isAttacking && swingTimer >= swingDuration - bufferWindow)
        {
            bufferedAttack = true;
        }
    }

    private void Awake()
    {
        _swordAnimator = GetComponent<Animator>();
        playerSpriteRenderer = player.GetComponent<SpriteRenderer>();
        movement = player.GetComponent<PlayerMovement>();
        weaponSpriteRenderer = activeWeapon.GetComponentInChildren<SpriteRenderer>();
        trailScale = SwordTrail.transform.localScale;
        hitboxScale = swordCollision.transform.localScale;
        BuildArcHitbox();
        HideWeapon();
        swordCollision.SetActive(false);
        playerHand.SetActive(false);
        SwordTrail.SetActive(false);
    }

    /// <summary>Substitui a polígono da hitbox por um arco na frente do player (eixo +X local).</summary>
    private void BuildArcHitbox()
    {
        PolygonCollider2D poly = swordCollision.GetComponent<PolygonCollider2D>();
        if (poly == null) return;

        const int segments = 10;
        Vector2[] points = new Vector2[(segments + 1) * 2];
        float half = hitboxArcDegrees * 0.5f * Mathf.Deg2Rad;
        Vector2 center = Vector2.zero;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(-half, half, i / (float)segments);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            points[i] = center + dir * hitboxOuterRadius;
            points[points.Length - 1 - i] = center + dir * hitboxInnerRadius;
        }
        poly.pathCount = 1;
        poly.SetPath(0, points);
        poly.offset = Vector2.zero;
        swordCollision.transform.localPosition = Vector3.zero;
    }

    private void Update()
    {
        if (!isAttacking)
        {
            MouseFollowWithOffset();
        }
        else
        {
            swingTimer += Time.deltaTime;
        }
        AdjustWeaponSorting();
    }

    private void Attack()
    {
        canAttack = false;
        isAttacking = true;
        bufferedAttack = false;
        swingTimer = 0;
        SwingId++;
        comboStep = Time.time - lastSwingEnd <= ComboWindow ? (comboStep + 1) % 3 : 0;
        IsFinisher = comboStep == 2;
        SwordTrail.transform.localScale = trailScale * (IsFinisher ? 1.3f : 1f);
        swordCollision.transform.localScale = hitboxScale * (IsFinisher ? 1.2f : 1f);

        ShowWeapon();
        playerHand.SetActive(true);
        SwordTrail.SetActive(true);
        _swordAnimator.SetTrigger("Attack");

        // Mouse: mira no cursor. Controle: analógico direito (ou a direção do movimento).
        Vector2 direction = AimDirection();

        // Atração: só com um inimigo comum (não chefe) perto e mais ou menos na direção da mira.
        // A mira trava nele e o player avança até ficar colado (magnetStopDistance).
        // Sem alvo válido não há avanço nenhum: o golpe sai parado.
        float lunge = 0f;
        Vector2 body = player.transform.position + Vector3.up * hitboxHeightOffset;
        EnemyLife target = FindMagnetTarget(body, direction);
        if (target != null)
        {
            Vector2 toTarget = TargetPoint(target) - body;
            if (toTarget.sqrMagnitude > 0.0001f) direction = toTarget.normalized;
            lunge = Mathf.Clamp(toTarget.magnitude - magnetStopDistance, 0f, magnetRange);
        }

        // Vira o player e a animação do golpe (cima/baixo/lado) para a direção do ataque
        if (movement != null)
        {
            movement.FaceDirection(direction);
        }
        else if (direction.x > 0)
        {
            player.transform.eulerAngles = new Vector2(0f, 0f);
        }
        else if (direction.x < 0)
        {
            player.transform.eulerAngles = new Vector2(0f, 180f);
        }

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        activeWeapon.transform.rotation = Quaternion.Euler(0, 0, angle);
        // A hitbox é filha da arma: só precisa acompanhar a rotação dela.
        swordCollision.transform.localRotation = Quaternion.identity;
        // Centro do arco na altura do corpo, qualquer que seja a direção
        swordCollision.transform.position = player.transform.position + Vector3.up * hitboxHeightOffset;

        playerAnimator.SetTrigger("Attack");

        if (movement != null)
        {
            movement.lockedByAttack = true;
            movement.attackSpeedFactor = moveSpeedWhileAttacking;
            movement.StartLunge(direction, lunge, lungeDuration);
        }
        StartCoroutine(SwingRoutine());
    }

    /// <summary>Inimigo comum mais perto dentro do alcance e do ângulo da mira (chefes nunca).</summary>
    private EnemyLife FindMagnetTarget(Vector2 from, Vector2 aim)
    {
        EnemyLife best = null;
        float bestDist = float.MaxValue;
        foreach (Collider2D c in Physics2D.OverlapCircleAll(from, magnetRange))
        {
            EnemyLife e = c.GetComponentInParent<EnemyLife>();
            if (e == null || !e.isActiveAndEnabled || e.IsDefeated) continue;
            if (IsBoss(e)) continue; // chefe: golpe normal, sem grudar
            Vector2 to = TargetPoint(e) - from;
            float dist = to.magnitude;
            if (dist > magnetRange) continue;
            if (dist > 0.0001f && Vector2.Angle(aim, to) > magnetAngle) continue;
            if (dist < bestDist) { bestDist = dist; best = e; }
        }
        return best;
    }

    private static bool IsBoss(EnemyLife e)
    {
        return e is BossLife ||
               e.GetComponentInParent<BossController>() != null ||
               e.GetComponentInChildren<BossController>() != null;
    }

    /// <summary>Centro do corpo do inimigo (colisor dele), ou a posição, se não tiver colisor.</summary>
    private static Vector2 TargetPoint(EnemyLife e)
    {
        Collider2D col = null;
        foreach (Collider2D c in e.GetComponents<Collider2D>())
        {
            if (!c.enabled) continue;
            if (col == null || (col.isTrigger && !c.isTrigger)) col = c; // prefere o colisor sólido
        }
        return col != null ? (Vector2)col.bounds.center : (Vector2)e.transform.position;
    }

    /// <summary>Golpe de demonstração (tutorial), na direção da mira atual.</summary>
    public void DemoAttack()
    {
        if (canAttack && !isAttacking) Attack();
    }

    private IEnumerator SwingRoutine()
    {
        yield return new WaitForSeconds(activeStart);
        swordCollision.SetActive(true);
        yield return new WaitForSeconds(activeEnd - activeStart);
        swordCollision.SetActive(false);
        yield return new WaitForSeconds(Mathf.Max(0, swingDuration - activeEnd));

        lastSwingEnd = Time.time;
        bool chain = bufferedAttack;
        ResetSwing();
        if (chain) Attack();
    }

    private void ResetSwing()
    {
        StopAllCoroutines();
        canAttack = true;
        isAttacking = false;
        bufferedAttack = false;
        if (movement != null)
        {
            movement.attackSpeedFactor = 1f;
            movement.lockedByAttack = false;
            movement.StartLunge(Vector2.zero, 0f, 0f);
        }
        if (swordCollision != null) swordCollision.SetActive(false);
        if (playerHand != null) playerHand.SetActive(false);
        if (SwordTrail != null) SwordTrail.SetActive(false);
        if (weaponSpriteRenderer != null) HideWeapon();
    }

    private void MouseFollowWithOffset()
    {
        if (isAttacking) return;

        Vector3 direction = AimDirection();
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        activeWeapon.transform.rotation = Quaternion.Euler(0, 0, angle);
    }

    private Vector2 AimDirection()
    {
        // Analógico direito (o mesmo que move a mira do controle)
        if (Reticle != null && Reticle.TryGetAim(out Vector2 stickAim)) return stickAim;

        Vector2 fallback = movement != null ? movement.LastDirection : Vector2.right;
        // mira a partir do corpo do player (não do pé)
        return GamepadSupport.GetAimDirection(player.transform.position + Vector3.up * hitboxHeightOffset, fallback);
    }

    private void AdjustWeaponSorting()
    {
        if (playerSpriteRenderer.flipY)
        {
            weaponSpriteRenderer.sortingOrder = playerSpriteRenderer.sortingOrder - 1;
        }
        else
        {
            weaponSpriteRenderer.sortingOrder = playerSpriteRenderer.sortingOrder + 1;
        }
    }

    private void ShowWeapon()
    {
        weaponSpriteRenderer.enabled = true;
    }

    private void HideWeapon()
    {
        weaponSpriteRenderer.enabled = false;
    }
}
