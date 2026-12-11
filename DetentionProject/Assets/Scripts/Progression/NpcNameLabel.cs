using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Nome do NPC logo abaixo dos pés dele. Adicionado pelo SceneRules em todo NPC da cena
/// (objetos com NPCInteraction, inclusive os criados em tempo de execução: Ronalda, Gabriela, Marcelo).
/// O texto é um objeto separado que segue o NPC, para não espelhar quando ele vira de lado.
/// </summary>
public class NpcNameLabel : MonoBehaviour
{
    private SpriteRenderer npcSprite;
    private TextMeshPro label;
    private Transform player;
    private float alpha;
    private float bottomOffset = float.NaN;

    public static void AttachAll(Scene scene)
    {
        foreach (NPCInteraction npc in Object.FindObjectsOfType<NPCInteraction>(true))
        {
            if (npc.gameObject.scene != scene) continue;
            if (npc.name.ToLower().Contains("statue") || npc.name.ToLower().Contains("estatua")) continue; // estátua não é NPC
            if (npc.GetComponent<NpcNameLabel>() == null) npc.gameObject.AddComponent<NpcNameLabel>();
        }
    }

    /// <summary>"Alice Variant (1)" -> "Alice"; alguns nomes ganham acento.</summary>
    public static string DisplayName(string objectName)
    {
        string n = objectName.Replace("(Clone)", "").Replace(" Variant", "");
        n = Regex.Replace(n, @"\s*\(\d+\)\s*$", "").Trim();
        switch (n)
        {
            case "Miguel Angelo": return "Miguel Ângelo";
            case "Otto": return "Otton";
            case "Laercio": return "Laércio";
        }
        return n;
    }

    private void Start()
    {
        npcSprite = GetComponent<SpriteRenderer>();

        GameObject go = new GameObject("Nome (" + name + ")");
        SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        label = go.AddComponent<TextMeshPro>();
        label.font = GameFont.Asset;
        label.text = DisplayName(name);
        label.fontSize = 2.8f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.outlineWidth = 0.25f;
        label.outlineColor = new Color32(20, 12, 30, 255);
        label.rectTransform.sizeDelta = new Vector2(6f, 0.8f);
        // Camada mais alta: o nome nunca fica atrás de carteira, parede ou árvore
        SortingLayer[] layers = SortingLayer.layers;
        label.renderer.sortingLayerID = layers[layers.Length - 1].id;
        label.renderer.sortingOrder = 50;
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (label == null) return;
        if (float.IsNaN(bottomOffset) && npcSprite != null && npcSprite.sprite != null)
        {
            // Pés: parte mais baixa da malha justa do sprite (os quadros têm espaço vazio embaixo)
            float min = float.MaxValue;
            foreach (Vector2 v in npcSprite.sprite.vertices) min = Mathf.Min(min, v.y);
            bottomOffset = min * transform.lossyScale.y;
        }
        float bottom = float.IsNaN(bottomOffset) ? -0.6f : bottomOffset;
        label.transform.position = new Vector3(transform.position.x, transform.position.y + bottom - 0.22f, transform.position.z);

        // Só aparece por perto; colado no NPC (ou conversando) some, para não ficar em cima do player
        if (player == null) player = GameObject.FindGameObjectWithTag("Player")?.transform;
        float distance = player != null ? Vector2.Distance(player.position, transform.position) : 99f;
        bool below = player != null && player.position.y < transform.position.y && Mathf.Abs(player.position.x - transform.position.x) < 1f;
        bool show = distance < 5f && !(below && distance < 1.7f) && !GameUI.IsTalkingOrCutscene && !NPCDialogue.AnyInConversation;
        alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, Time.deltaTime * 5f);
        label.alpha = alpha;
    }

    private void OnEnable() { if (label != null) label.gameObject.SetActive(true); }
    private void OnDisable() { if (label != null) label.gameObject.SetActive(false); }
    private void OnDestroy() { if (label != null) Destroy(label.gameObject); }
}
