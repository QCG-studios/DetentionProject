using UnityEngine;

/// <summary>
/// Bloqueia uma passagem (MapTransition, Door ou Stair) até certos chefes serem derrotados.
/// Pode ser colocado manualmente no Inspector ou adicionado pelo ProgressionManager.
/// </summary>
public class ProgressLock : MonoBehaviour
{
    public BossId[] requiredBosses = new BossId[0];
    [TextArea] public string lockedMessage = "Algo bloqueia a passagem...";

    public bool IsUnlocked()
    {
        foreach (BossId boss in requiredBosses)
        {
            if (!GameProgress.IsBossDefeated(boss)) return false;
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

        GameUI.Instance.ShowMessage(progressLock.lockedMessage);
        return false;
    }
}
