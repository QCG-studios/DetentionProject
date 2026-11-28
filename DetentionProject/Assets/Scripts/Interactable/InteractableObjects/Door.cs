using UnityEngine;

public class Door : InteractableObject
{
    [SerializeField] private int spawnPoint;
    [SerializeField] private Loader.Scene _mapToGo;

    public Loader.Scene Destination => _mapToGo;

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
    public void OpenDoor()
    {
        if (!isInRange || hasInteracted) return;
        if (!ProgressLock.CanPass(gameObject)) return;

        hasInteracted = true;
        _animator.SetTrigger("DoorOpened");
        ProgressionManager.SetPendingSpawn(spawnPoint);
        Loader.Load(_mapToGo);
    }

    public new void Interact()
    {
        OpenDoor();
    }
}
