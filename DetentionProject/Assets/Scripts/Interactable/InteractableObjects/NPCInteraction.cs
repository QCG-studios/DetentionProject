using System.Collections;
using UnityEngine;

public class NPCInteraction : InteractableObject
{
    [SerializeField] private NPCDialogue dialogue;
    private void Start()
    {
        _renderer = GetComponent<SpriteRenderer>();
    }

    public new void Interact()
    {
        if (!isInRange) return;

        // NPCs com quest usam o diálogo da quest (ver Progression/QuestGiver.cs)
        QuestGiver quest = GetComponent<QuestGiver>();
        if (quest != null && quest.TryHandleInteraction()) return;

        if (dialogue != null && dialogue.isInConversation == false)
        {
            dialogue.StartConversation();
        }
    }

    void Update()
    {
        isInRange = GetComponentInChildren<Interactor>().isInRange;
        if (isInRange)
        {
            UpdateOutline(true);
        }
        else
        {
            UpdateOutline(false);
        }
    }
}
