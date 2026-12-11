using UnityEngine;

/// <summary>
/// Losango laranja das missões (o mesmo ícone do card de missões do HUD, QuestIcon.png)
/// flutuando acima da cabeça de um NPC enquanto ele tiver algo pendente para o player.
/// Adicionado pelo SceneRules nos NPCs de quest.
/// </summary>
public class QuestMarker : MonoBehaviour
{
    public QuestNpc npc;
    public float height = 1.35f;

    private static Sprite icon;
    private SpriteRenderer marker;
    private SpriteRenderer npcSprite;
    private float phase;
    private float baseScale = 1f;

    private enum State { None, New, Active, Ready }

    public static QuestMarker Attach(GameObject npcRoot, QuestNpc npc)
    {
        QuestMarker m = npcRoot.GetComponent<QuestMarker>();
        if (m == null) m = npcRoot.AddComponent<QuestMarker>();
        m.npc = npc;
        return m;
    }

    private void Start()
    {
        if (icon == null) icon = Resources.Load<Sprite>("Sprites/Hud/QuestIcon");
        npcSprite = GetComponentInChildren<SpriteRenderer>();
        phase = Random.value * 6f;

        GameObject go = new GameObject("QuestMarker");
        go.transform.SetParent(transform, false);
        marker = go.AddComponent<SpriteRenderer>();
        marker.sprite = icon;
        if (npcSprite != null)
        {
            marker.sortingLayerID = npcSprite.sortingLayerID;
            marker.sortingOrder = npcSprite.sortingOrder + 50;
        }
        // Ícone com ~0,75 unidade de largura (quase um tile), qualquer que seja o PPU do sprite
        if (icon != null) baseScale = 0.75f / Mathf.Max(0.01f, icon.bounds.size.x);
        go.transform.localScale = Vector3.one * baseScale;
    }

    private void LateUpdate()
    {
        if (marker == null) return;
        State s = CurrentState();
        bool show = s != State.None;
        if (marker.enabled != show) marker.enabled = show;
        if (!show) return;

        // Nova: losango normal. Em andamento: apagado e menor. Pronta: maior, brilhante e pulsando.
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
        marker.color = s == State.Active ? new Color(0.65f, 0.65f, 0.7f, 0.55f) : s == State.Ready ? Color.Lerp(Color.white, new Color(1f, 0.95f, 0.55f), pulse) : Color.white;
        marker.transform.localScale = Vector3.one * baseScale * (s == State.Active ? 0.7f : s == State.Ready ? 1.2f + 0.15f * pulse : 1f);

        float top = npcSprite != null ? VisibleTop(npcSprite) - transform.position.y : height;
        float bob = Mathf.Sin(Time.time * 3f + phase) * 0.08f;
        marker.transform.position = new Vector3(transform.position.x, transform.position.y + top + 0.45f + bob, transform.position.z);
    }

    // Os sprites dos NPCs são células de 48x48 com bastante espaço vazio em cima:
    // o topo da cabeça vem da malha justa (Tight) do sprite, não do retângulo.
    private static readonly System.Collections.Generic.Dictionary<Sprite, float> topCache = new System.Collections.Generic.Dictionary<Sprite, float>();

    private static float VisibleTop(SpriteRenderer r)
    {
        Sprite s = r.sprite;
        if (s == null) return r.bounds.max.y;
        if (!topCache.TryGetValue(s, out float local))
        {
            local = float.MinValue;
            foreach (Vector2 v in s.vertices) local = Mathf.Max(local, v.y);
            if (local == float.MinValue) local = s.bounds.max.y;
            topCache[s] = local;
        }
        return r.transform.position.y + local * r.transform.lossyScale.y;
    }

    private static State FromQuest(int quest) =>
        quest == QuestState.NotStarted ? State.New : quest == QuestState.Active ? State.Active : quest == QuestState.ReadyToTurnIn ? State.Ready : State.None;

    /// <summary>O que o NPC tem para o player agora.</summary>
    private State CurrentState()
    {
        ProgressData d = GameProgress.Data;
        switch (npc)
        {
            case QuestNpc.Alice:
                if (d.aliceStep == AliceStep.Done) return State.None;
                if (d.aliceStep == AliceStep.FightSlimes) return State.Active;
                if (d.aliceStep == AliceStep.Report) return State.Ready;
                if (d.aliceStep == AliceStep.FindSword) return GameProgress.HasSword ? State.Ready : State.Active;
                return State.New;
            case QuestNpc.Laura:
                if (d.aliceStep != AliceStep.Done) return State.None;
                if (d.lauraQuest == QuestState.Done) return !d.lauraGaveOrb && d.orbsOwned < GameProgress.OrbsMax ? State.Ready : State.None;
                return FromQuest(d.lauraQuest);
            case QuestNpc.Ronalda: return FromQuest(d.ronaldaQuest);
            case QuestNpc.Bruno: return d.hasAmulet ? State.None : State.New;
            case QuestNpc.Gabriela:
                if (d.aliceStep != AliceStep.Done) return State.None;
                return d.gabrielaStep == GabrielaStep.NotStarted ? State.New : d.gabrielaStep == GabrielaStep.FindMarcelo ? State.Active
                     : d.gabrielaStep == GabrielaStep.Report ? State.Ready : State.None;
            case QuestNpc.Marcelo:
                if (d.gabrielaStep != GabrielaStep.FindMarcelo) return State.None;
                return d.marceloSlimeKills >= GameProgress.MarceloSlimes ? State.Ready : State.New;
            case QuestNpc.Otton: return d.ottoGaveOrbs ? State.None : FromQuest(d.ottonQuest);
        }
        return State.None;
    }
}
