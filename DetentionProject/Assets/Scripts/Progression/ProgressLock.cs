using UnityEngine;

public enum ProgressRequirement
{
    AliceQuestDone,
    LauraQuestDone,
    GolemCore,
    QueenBeeDefeated,
    GolemDefeated,
    CampusBossesDefeated,
    NoBossFight            // aberta só quando não há luta de chefe acontecendo (saídas das arenas)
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

    private BoxCollider2D blocker;
    private float lastMessage = -10f;

    private void Start()
    {
        // Só as passagens de andar (MapTransition) precisam de parede: portas e escadas são por interação.
        if (GetComponent<MapTransition>() == null) return;
        Collider2D trigger = GetComponent<Collider2D>();
        if (trigger == null) return;

        // Parede sólida do tamanho da passagem; enquanto ela estiver fechada o player não atravessa
        // (antes dava para andar pelo vão e sair do mapa).
        GameObject go = new GameObject("Bloqueio (" + name + ")");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        Bounds b = trigger.bounds;
        go.transform.position = new Vector3(b.center.x, b.center.y, 0);
        blocker = go.AddComponent<BoxCollider2D>();
        blocker.size = new Vector2(Mathf.Max(0.5f, b.size.x), Mathf.Max(0.5f, b.size.y));
        go.AddComponent<ProgressLockBlocker>().owner = this;
        blocker.enabled = !IsUnlocked();
    }

    private void Update()
    {
        if (blocker != null)
        {
            bool closed = !IsUnlocked();
            if (blocker.enabled != closed) blocker.enabled = closed;
        }
    }

    private void OnDestroy()
    {
        if (blocker != null) Destroy(blocker.gameObject);
    }

    /// <summary>Encostou na parede da passagem fechada: mostra o motivo (sem repetir toda hora).</summary>
    public void ShowLockedMessage()
    {
        if (Time.time - lastMessage < 3f) return;
        lastMessage = Time.time;
        GameUI.Instance.ShowMessage(messageProvider != null ? messageProvider() : lockedMessage);
    }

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
            case ProgressRequirement.AliceQuestDone: return d.aliceStep == AliceStep.Done;
            case ProgressRequirement.LauraQuestDone: return d.lauraQuest == QuestState.Done;
            case ProgressRequirement.GolemCore: return d.hasGolemCore;
            case ProgressRequirement.QueenBeeDefeated: return d.queenBeeDefeated;
            case ProgressRequirement.GolemDefeated: return d.golemDefeated;
            case ProgressRequirement.CampusBossesDefeated: return GameProgress.CampusBossesDefeated;
            case ProgressRequirement.NoBossFight: return !BossController.FightRunning;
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

/// <summary>Parede de uma passagem fechada: avisa o motivo quando o player encosta.</summary>
public class ProgressLockBlocker : MonoBehaviour
{
    public ProgressLock owner;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (owner != null && collision.collider.CompareTag("Player")) owner.ShowLockedMessage();
    }
}
