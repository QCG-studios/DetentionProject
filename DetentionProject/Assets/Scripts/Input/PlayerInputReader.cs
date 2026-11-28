using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;

[CreateAssetMenu(menuName = "Events/Player Input Reader", fileName = "Input Reader")]
public class PlayerInputReader : InputReader
{

    public event UnityAction<Vector2> MovementEvent;
    public event UnityAction InteractEvent;
    public event UnityAction DodgeEvent;
    public event UnityAction AttackEvent;
    public event UnityAction RunEvent;
    public event UnityAction RunCancelledEvent;
    public event UnityAction UltimateEvent;
    public event UnityAction UseItemEvent;

    private InputAction _useItemAction;

    private InputAction _ultimateAction;
    private InputAction _movementAction;
    private InputAction _interactAction;
    private InputAction _dodgeAction;
    private InputAction _runAction;
    private InputAction _attackAction;

    protected override void OnEnable()
    {
        #region ultimate
        _ultimateAction = _inputasset.FindAction("Ultimate");

        _ultimateAction.started += OnUltimate;
        _ultimateAction.performed += OnUltimate;
        _ultimateAction.canceled += OnUltimate;

        _ultimateAction.Enable();
        #endregion

        #region movement
        _movementAction = _inputasset.FindAction("Movement");

        _movementAction.started += OnMovement;
        _movementAction.performed += OnMovement;
        _movementAction.canceled += OnMovement;

        _movementAction.Enable();
        #endregion

        #region interact
        _interactAction = _inputasset.FindAction("Interact");

        _interactAction.started += OnInteract;
        _interactAction.performed += OnInteract;
        _interactAction.canceled += OnInteract;

        _interactAction.Enable();
        #endregion

        #region run

        _runAction = _inputasset.FindAction("Run");

        _runAction.started += OnRun;
        _runAction.performed += OnRun;
        _runAction.canceled += OnRun;

        _runAction.Enable();
        #endregion

        #region dodge

        _dodgeAction = _inputasset.FindAction("DodgeRoll");

        _dodgeAction.started += OnDodge;
        _dodgeAction.performed += OnDodge;
        _dodgeAction.canceled += OnDodge;

        _dodgeAction.Enable();
        #endregion

        #region attack

        _attackAction = _inputasset.FindAction("Attack");

        _attackAction.started += OnAttack;
        _attackAction.performed += OnAttack;
        _attackAction.canceled += OnAttack;

        _attackAction.Enable();
        #endregion

        #region use item
        _useItemAction = _inputasset.FindAction("UseItem1");
        if (_useItemAction != null)
        {
            _useItemAction.started += OnUseItem;
            _useItemAction.Enable();
        }
        #endregion
    }

    private void OnUseItem(InputAction.CallbackContext context)
    {
        if (UseItemEvent != null && context.started)
        {
            UseItemEvent.Invoke();
        }
    }

    protected override void OnDisable()
    {
        #region ultimate
        _ultimateAction.started -= OnUltimate;
        _ultimateAction.performed -= OnUltimate;
        _ultimateAction.canceled -= OnUltimate;

        _ultimateAction.Disable();
        #endregion

        #region movement
        _movementAction.started -= OnMovement;
        _movementAction.performed -= OnMovement;
        _movementAction.canceled -= OnMovement;

        _movementAction.Disable();
        #endregion

        #region interact

        _interactAction.started -= OnInteract;
        _interactAction.performed -= OnInteract;
        _interactAction.canceled -= OnInteract;

        _interactAction.Disable();
        #endregion

        #region run

        _runAction.started -= OnRun;
        _runAction.performed -= OnRun;
        _runAction.canceled -= OnRun;

        _runAction.Disable();
        #endregion

        #region dodge

        _dodgeAction.started -= OnDodge;
        _dodgeAction.performed -= OnDodge;
        _dodgeAction.canceled -= OnDodge;

        _dodgeAction.Disable();
        #endregion

        #region attack

        _attackAction.started -= OnAttack;
        _attackAction.performed -= OnAttack;
        _attackAction.canceled -= OnAttack;

        _attackAction.Disable();
        #endregion

        if (_useItemAction != null)
        {
            _useItemAction.started -= OnUseItem;
            _useItemAction.Disable();
        }
    }

    private void OnMovement(InputAction.CallbackContext context)
    {
        MovementEvent?.Invoke(context.ReadValue<Vector2>());
    }

    private void OnUltimate(InputAction.CallbackContext context)
    {
        if (UltimateEvent != null && context.started)
        {
            UltimateEvent.Invoke();
        }
    }

    private void OnAttack(InputAction.CallbackContext context)
    {
        if (AttackEvent != null && context.started)
        {
            AttackEvent.Invoke();
        }
    }

    private void OnInteract(InputAction.CallbackContext context)
    {
        if (InteractEvent != null && context.started)
        {
            InteractEvent.Invoke();
        }
    }

    private void OnDodge(InputAction.CallbackContext context) 
    {
        if (DodgeEvent != null && context.started)
        {
            DodgeEvent.Invoke();
        }
    }
    private void OnRun(InputAction.CallbackContext context)
    {
        if (RunEvent != null && context.started)
        {
            RunEvent.Invoke();
        }

        if (RunCancelledEvent != null && context.canceled)
        {
            RunCancelledEvent.Invoke();
        }
    }

    /// <summary>Os controles do player estão ativos (desligados em diálogos, cutscenes e menus).</summary>
    public bool IsPlayerActionEnabled => _inputasset != null && _inputasset.FindActionMap("Player").enabled;

    public void DisablePlayerAction()
    {
        _inputasset.FindActionMap("Player").Disable();
    }

    public void EnablePlayerAction()
    {
        _inputasset.FindActionMap("Player").Enable();
    }
}