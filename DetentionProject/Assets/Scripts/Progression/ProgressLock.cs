using UnityEngine;

public enum ProgressRequirement
{
    AliceQuestDone,
    LauraQuestDone,
    GolemCore,
    QueenBeeDefeated,
    GolemDefeated,
    CampusBossesDefeated
}

/// <summary>
/// Bloqueia uma passagem (MapTransition, Door ou Stair) até os requisitos de progressão serem cumpridos.
/// Pode ser colocado manualmente no Inspector ou adicionado pelo SceneRules.
/// </summary>
public class ProgressLock : MonoBehaviour
{
    public ProgressRequirement[] requirements = new ProgressRequirement[0];
    [TextArea] public string lockedMessage = "Algo bloqueia a passagem...";

    /// <summary>Opcional: mensagem calculada na hora (muda conforme o progresso).</summary>
    public System.Func<string> messageProvider;

    public bool IsUnlocked()
    {
        foreach (ProgressRequirement r in requirements)
        {
            if (!IsMet(r)) return false;
        }
        return true;
    }

    public static bool IsMet(ProgressRequirement requirement)
    {
        ProgressData d = GameProgress.Data;
        switch (requirement)
        {
            case ProgressRequirement.AliceQuestDone: return d.aliceQuest == QuestState.Done;
            case ProgressRequirement.LauraQuestDone: return d.lauraQuest == QuestState.Done;
            case ProgressRequirement.GolemCore: return d.hasGolemCore;
            case ProgressRequirement.QueenBeeDefeated: return d.queenBeeDefeated;
            case ProgressRequirement.GolemDefeated: return d.golemDefeated;
            case ProgressRequirement.CampusBossesDefeated: return GameProgress.CampusBossesDefeated;
        }
        return true;
    }

    /// <summary>
    /// Retorna true se o objeto pode ser usado. Se estiver bloqueado, mostra a mensagem.
    /// </summary>
    public static bool CanPass(GameObject passage)
    {
        ProgressLock progressLock = passage.GetComponent<ProgressLock>();
        if (progressLock == null || progressLock.IsUnlocked()) return true;

        GameUI.Instance.ShowMessage(progressLock.messageProvider != null ? progressLock.messageProvider() : progressLock.lockedMessage);
        return false;
    }

    public static ProgressLock Add(GameObject target, string message, params ProgressRequirement[] reqs)
    {
        ProgressLock l = target.GetComponent<ProgressLock>();
        if (l != null) return l; // configurado manualmente na cena: respeita
        l = target.AddComponent<ProgressLock>();
        l.requirements = reqs;
        l.lockedMessage = message;
        return l;
    }
}
