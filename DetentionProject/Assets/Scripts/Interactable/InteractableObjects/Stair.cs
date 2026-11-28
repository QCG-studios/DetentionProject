using UnityEngine;

public class Stair : InteractableObject
{
    [SerializeField] private int spawnPoint;
    [SerializeField] private Loader.Scene _mapToGo;

    public Loader.Scene Destination => _mapToGo;

    public void Awake()
    {
        _renderer = GetComponent<SpriteRenderer>();
    }
    public void Update()
    {
        isInRange = GetComponentInChildren<Interactor>().isInRange;
        if (isInRange && !hasInteracted)
        {
            UpdateOutline(true);
        }
        else
        {
            UpdateOutline(false);
        }
    }
    public void Climb()
    {
        if (!isInRange || hasInteracted) return;
        if (!ProgressLock.CanPass(gameObject)) return;

        hasInteracted = true;
        ProgressionManager.SetPendingSpawn(spawnPoint);
        Loader.Load(_mapToGo);
    }

    public new void Interact()
    {
        Climb();
    }
}
