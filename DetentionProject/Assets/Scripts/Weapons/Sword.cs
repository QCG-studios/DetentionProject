using System.Collections;
using UnityEngine;

/// <summary>
/// Ataque com a espada.
///
/// Mudanças em relação à versão original:
/// - Hitbox em arco gerado por código, centrado na direção da mira (a polígono antigo
///   era muito comprido e deslocado para cima, acertando onde a espada não passava);
/// - A hitbox fica ativa só na parte do golpe em que a lâmina passa (janela ativa);
/// - O player continua andando (mais devagar) durante o golpe, em vez de travar os controles;
/// - Buffer de ataque: apertar perto do fim do golpe já encadeia o próximo;
/// - Cada golpe tem um id (SwingId) para cada inimigo tomar no máximo 1 dano por golpe,
///   sem a espera de invencibilidade comer golpes seguidos;
/// - Esquivar no meio do golpe não deixa mais a espada travada.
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

    [Header("Hitbox (arco)")]
    [SerializeField] private float hitboxInnerRadius = 0.15f;
    [SerializeField] private float hitboxOuterRadius = 1.75f;
    [SerializeField] private float hitboxArcDegrees = 150f;
    [SerializeField] private float hitboxHeightOffset = 0.25f;

    /// <summary>Incrementado a cada golpe (usado pelo EnemyLife para 1 dano por golpe).</summary>
    public static int SwingId { get; private set; }

    private SpriteRenderer playerSpriteRenderer;
    private SpriteRenderer weaponSpriteRenderer;
    private PlayerMovement movement;

    private bool canAttack = true;
    private bool isAttacking = false;
    private bool bufferedAttack;
    private float swingTimer;

    private void OnEnable()
    {
        input.AttackEvent += OnAttack;
    }

    private void OnDisable()
    {
        input.AttackEvent -= OnAttack;
        ResetSwing(); // ex.: esquiva desativa a arma no meio do golpe
    }

    private void OnAttack()
    {
        if (PlayerItems.IsDrinking) return; // bebendo café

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

        ShowWeapon();
        playerHand.SetActive(true);
        SwordTrail.SetActive(true);
        _swordAnimator.SetTrigger("Attack");

        // Mouse: mira no cursor. Controle: analógico direito (ou a direção do movimento).
        Vector3 direction = AimDirection();

        if (direction.x > 0)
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

        if (movement != null) movement.attackSpeedFactor = moveSpeedWhileAttacking;
        StartCoroutine(SwingRoutine());
    }

    private IEnumerator SwingRoutine()
    {
        yield return new WaitForSeconds(activeStart);
        swordCollision.SetActive(true);
        yield return new WaitForSeconds(activeEnd - activeStart);
        swordCollision.SetActive(false);
        yield return new WaitForSeconds(Mathf.Max(0, swingDuration - activeEnd));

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
        if (movement != null) movement.attackSpeedFactor = 1f;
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
