using UnityEngine;

public class Chest : InteractableObject
{
    /// <summary>O baú acabou de ser aberto pelo player.</summary>
    public event System.Action Opened;

    public void Awake()
    {
        _animator = GetComponent<Animator>();
        _renderer = GetComponent<SpriteRenderer>();
    }

    public void Update()
    {
        isInRange = GetComponentInChildren<Interactor>().isInRange;
        if(isInRange && !hasInteracted)
        {
            UpdateOutline(true);
        }
        else
        {
            UpdateOutline(false);
        }
    }

    /// <summary>Perto o bastante para abrir (e ainda fechado).</summary>
    public bool CanOpen => isInRange && !hasInteracted;

    public void OpenChest()
    {
        if (isInRange && !hasInteracted && !GameUI.IsAnyModalOpen) {
            _animator.SetTrigger("ChestOpened");
            hasInteracted = true;
            UpdateOutline(false);
            Opened?.Invoke();
        }
    }

    /// <summary>Já tinha sido aberto antes: aparece aberto.</summary>
    public void SetAlreadyOpen()
    {
        hasInteracted = true;
        if (_animator == null) return;
        _animator.Play("ChestOpen", 0, 1f);
        _animator.Update(0f);
    }

    public new void Interact()
    {
        OpenChest();
    }
}
