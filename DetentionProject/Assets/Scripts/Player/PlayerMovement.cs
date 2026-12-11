using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Windows;

public class PlayerMovement : MonoBehaviour
{

    public ParticleSystem dust;
    public GameObject activeWeapon;

    [Header("Input")]
    public PlayerInputReader input;

    [Header("Movement")]
    [SerializeField] private float _playerSpd = 5;
    [SerializeField] private float _playerRunSpd = 10;

    /// <summary>Multiplicador de velocidade (o Pudim aumenta permanentemente).</summary>
    [HideInInspector] public float speedMultiplier = 1f;

    /// <summary>Redução temporária de velocidade durante o golpe da espada.</summary>
    [HideInInspector] public float attackSpeedFactor = 1f;

    /// <summary>Redução temporária de velocidade ao usar itens (beber café).</summary>
    [HideInInspector] public float itemSpeedFactor = 1f;

    /// <summary>Durante o golpe da espada o player não anda (só o avanço do ataque o move).</summary>
    [HideInInspector] public bool lockedByAttack;
    private Vector2 lungeVelocity;
    private float lungeTimeLeft;

    // Empurrão que não machuca (escamas do Diretor)
    private Vector2 pushVelocity;
    private float pushTimeLeft;

    /// <summary>Empurra o player por "distance" em "duration" segundos.</summary>
    public void Push(Vector2 direction, float distance, float duration)
    {
        pushVelocity = direction.normalized * (distance / duration);
        pushTimeLeft = duration;
    }

    // Cutscene: o player anda sozinho
    private bool scriptedWalk;
    private Vector2 scriptedVelocity;

    /// <summary>Cutscene: anda sozinho nesta velocidade até StopScriptedWalk.</summary>
    public void StartScriptedWalk(Vector2 velocity)
    {
        scriptedWalk = true;
        scriptedVelocity = velocity;
    }

    public void StopScriptedWalk(Vector2 facing)
    {
        scriptedWalk = false;
        _playerAnimator.SetFloat(_horizontal, 0f);
        _playerAnimator.SetFloat(_vertical, 0f);
        FaceDirection(facing);
    }

    /// <summary>Avanço curto do golpe: percorre "distance" na direção em "duration" segundos.</summary>
    public void StartLunge(Vector2 direction, float distance, float duration)
    {
        if (duration <= 0f || distance <= 0f) { lungeTimeLeft = 0f; return; }
        lungeVelocity = direction.normalized * (distance / duration);
        lungeTimeLeft = duration;
    }

    /// <summary>
    /// Vira o player para a direção do golpe: a animação de ataque (e o idle depois dele)
    /// usa LastHorizontal/LastVertical, presos ao eixo dominante (cima, baixo ou lado);
    /// o lado esquerdo/direito vem do giro do transform, como no andar.
    /// </summary>
    public void FaceDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) return;

        Vector2 snapped = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y)
            ? new Vector2(Mathf.Sign(direction.x), 0f)
            : new Vector2(0f, Mathf.Sign(direction.y));

        if (_playerAnimator != null)
        {
            _playerAnimator.SetFloat(_lastHorizontal, snapped.x);
            _playerAnimator.SetFloat(_lastVertical, snapped.y);
        }

        if (direction.x > 0.01f)
        {
            transform.eulerAngles = new Vector2(0f, 0f);
        }
        else if (direction.x < -0.01f)
        {
            transform.eulerAngles = new Vector2(0f, 180f);
        }
    }

    /// <summary>Última direção em que o player andou (mira do controle sem analógico direito).</summary>
    public Vector2 LastDirection => _lastDir;
    private Vector2 _playerDir;
    private Vector2 _lastDir = new Vector2(1,0);

    private Rigidbody2D _playerRigidBody;
    private Animator _playerAnimator;

    private const string _vertical = "Vertical";
    private const string _horizontal = "Horizontal";
    private const string _lastVertical = "LastVertical";
    private const string _lastHorizontal = "LastHorizontal";

    [SerializeField] private int _dodgeDistance;
    [SerializeField] private float _dodgeStaminaCost;
    [SerializeField] private float _dodgeDuration = 0.5f;
    private PlayerData loadedPlayer;

    private bool _isDodging = false;
    /// <summary>Rolando: não toma dano nenhum.</summary>
    public bool IsDodging => _isDodging;
    private bool _isRunning = false;

    [Header("Stamina")]
    [SerializeField] private PlayerStamina playerStamina; 

    #region events

    private void OnEnable()
    {
        input.MovementEvent += OnMovement;
        input.RunEvent += OnRun;
        input.RunCancelledEvent += OnRunCancelled;
        input.DodgeEvent += OnDodge;

    }

    private void OnDisable()
    {
        input.MovementEvent -= OnMovement;
        input.RunEvent -= OnRun;
        input.RunCancelledEvent -= OnRunCancelled;
        input.DodgeEvent -= OnDodge;
    }

    private void OnDodge()
    {
        if (!_isDodging)
        {
            if (playerStamina.GetCurrentStamina() >= _dodgeStaminaCost)
            {
                _playerAnimator.SetTrigger("Dodge");
                StartCoroutine(DodgeRoll());
                playerStamina.UpdateStamina(-_dodgeStaminaCost);
            }
        }
    }

    private void OnMovement(Vector2 movement)
    {
        _playerDir = movement.normalized;

        if (_playerDir != Vector2.zero)
        {
            _lastDir = _playerDir;
        }
    }

    private void OnRun()
    {
        _isRunning = true;
    }

    private void OnRunCancelled()
    {
        _isRunning = false;
    }

    #endregion

    private void Awake()
    {
        _playerAnimator = GetComponent<Animator>();
        _playerRigidBody = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {
        // Morto (corpo estático): não tenta mover
        if (_playerRigidBody.bodyType != RigidbodyType2D.Dynamic) return;

        if (pushTimeLeft > 0f)
        {
            float step = Mathf.Min(pushTimeLeft, Time.fixedDeltaTime);
            _playerRigidBody.MovePosition(_playerRigidBody.position + pushVelocity * step);
            pushTimeLeft -= step;
            return;
        }

        if (scriptedWalk)
        {
            _playerRigidBody.MovePosition(_playerRigidBody.position + scriptedVelocity * Time.fixedDeltaTime);
            FaceDirection(scriptedVelocity);
            Vector2 look = scriptedVelocity.normalized;
            bool sideways = Mathf.Abs(look.x) > Mathf.Abs(look.y);
            _playerAnimator.SetFloat(_horizontal, sideways ? Mathf.Sign(look.x) : 0f);
            _playerAnimator.SetFloat(_vertical, sideways ? 0f : Mathf.Sign(look.y));
            return;
        }

        if (lockedByAttack)
        {
            // Golpe: sem controle de movimento; só o avanço do ataque
            // (o último passo é cortado para não passar da distância pedida)
            if (lungeTimeLeft > 0f)
            {
                float step = Mathf.Min(lungeTimeLeft, Time.fixedDeltaTime);
                _playerRigidBody.MovePosition(_playerRigidBody.position + lungeVelocity * step);
                lungeTimeLeft -= step;
            }
            else if (attackSpeedFactor < 1f && _playerDir != Vector2.zero)
            {
                // Sem avanço: dá para andar devagar enquanto bate
                _playerRigidBody.MovePosition(_playerRigidBody.position + _playerDir * 5f * speedMultiplier * attackSpeedFactor * Time.fixedDeltaTime);
            }
            _playerAnimator.SetFloat(_horizontal, 0f);
            _playerAnimator.SetFloat(_vertical, 0f);
            return;
        }

        Flip();

        if (!_isDodging)
        {
            _playerRigidBody.MovePosition(_playerRigidBody.position + _playerDir * _playerSpd * speedMultiplier * attackSpeedFactor * itemSpeedFactor * Time.fixedDeltaTime);
            _playerAnimator.SetFloat(_horizontal, _playerDir.x);
            _playerAnimator.SetFloat(_vertical, _playerDir.y);     
        }
        Run();
        if (_playerDir != Vector2.zero)
            {
                _playerAnimator.SetFloat(_lastHorizontal, _playerDir.x);
                _playerAnimator.SetFloat(_lastVertical, _playerDir.y);
            }
    }

    #region functions

    private void Flip()
    {
        // Durante o golpe o player fica virado para onde atacou (senão a hitbox espelha no meio do golpe)
        if (attackSpeedFactor < 1f || lockedByAttack) return;

        if (_playerDir.x > 0)
        {
            transform.eulerAngles = new Vector2(0f, 0f);
        }
        else if (_playerDir.x < 0)
        {
            transform.eulerAngles = new Vector2(0f, 180f);
        }
    }

    private void Run()
    {
        if (_isRunning && playerStamina != null && 
            playerStamina.GetCurrentStamina() > 0 && !_isDodging && _playerDir != Vector2.zero)
        {
            _playerSpd = _playerRunSpd;
            CreateDust();
            playerStamina.UseStamina(); 
        }
        else
        {
            _playerSpd = 5;
            if (playerStamina != null && !_isRunning && !_isDodging)
            {
                playerStamina.StartRegen(); 
            }
        }
    }

    private IEnumerator DodgeRoll()
    {
        Vector2 dodgeDirection;

        if (_isDodging) yield break;

        activeWeapon.gameObject.SetActive(false);

        dodgeDirection = _playerDir;
        if (dodgeDirection == Vector2.zero) 
        {
            dodgeDirection = _lastDir;
            _playerDir = dodgeDirection;
        }
        else 
        {
            _lastDir = dodgeDirection;
        }
        _isDodging = true;

        input.DisablePlayerAction();

        CreateDust();

        _playerRigidBody.AddForce(dodgeDirection * _dodgeDistance, ForceMode2D.Impulse);

        DodgeGhosts.Play(GetComponent<SpriteRenderer>(), _dodgeDuration * 0.8f);
        yield return new WaitForSeconds(_dodgeDuration);

        _isDodging = false;
        // Morreu rolando: os controles ficam desligados até renascer
        PlayerLife life = GetComponent<PlayerLife>();
        if (life != null && life.IsDead) yield break;

        _playerRigidBody.velocity = Vector2.zero;

        _playerDir = Vector2.zero;

        // Uma conversa, cutscene ou troca de cena pode ter começado no meio da esquiva
        if (!GameUI.ControlsHeld) input.EnablePlayerAction();

        PlayerData loadedPlayer = SaveManager.LoadPlayerData();

        if (loadedPlayer != null)
        {
            if (loadedPlayer.hasTakenSword)
            {
                activeWeapon.gameObject.SetActive(true);
            }
        }
    }

    private void CreateDust() { 
        dust.Play();
    }


    #endregion
}
