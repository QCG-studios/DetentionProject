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
        if (icon != null) go.transform.localScale = Vector3.one * (0.75f / Mathf.Max(0.01f, icon.bounds.size.x));
    }

    private void LateUpdate()
    {
        if (marker == null) return;
        bool show = HasPending();
        if (marker.enabled != show) marker.enabled = show;
        if (!show) return;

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

    /// <summary>O NPC tem algo a fazer com o player agora?</summary>
    private bool HasPending()
    {
        ProgressData d = GameProgress.Data;
        switch (npc)
        {
            case QuestNpc.Alice: return d.aliceStep != AliceStep.Done;
            case QuestNpc.Laura: return d.aliceStep == AliceStep.Done && (d.lauraQuest != QuestState.Done || (!d.lauraGaveOrb && d.orbsOwned < GameProgress.OrbsMax));
            case QuestNpc.Ronalda: return d.ronaldaQuest != QuestState.Done;
            case QuestNpc.Bruno: return !d.hasAmulet;
            case QuestNpc.Gabriela: return d.aliceStep == AliceStep.Done && (d.gabrielaStep == GabrielaStep.NotStarted || d.gabrielaStep == GabrielaStep.Report);
            case QuestNpc.Marcelo: return d.gabrielaStep == GabrielaStep.FindMarcelo;
            case QuestNpc.Otton: return !d.ottoGaveOrbs;
        }
        return false;
    }
}
