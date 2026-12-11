using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Falas escritas letra por letra, com um sonzinho por pessoa e o losango das missões (QuestIcon)
/// no canto quando a fala termina. A primeira confirmação completa a fala; a segunda avança.
/// </summary>
public class Typewriter : MonoBehaviour
{
    private const float LettersPerSecond = 48f;

    /// <summary>Mostra as falas inteiras de uma vez (teste automático).</summary>
    public static bool Instant;

    private static Sprite arrowSprite;
    private TMP_Text text;
    private Image arrow;
    private float shown;
    private int total;
    private int lastBlip;
    private float pitch = 1f;
    private bool typing;

    public static void Play(TMP_Text target, string content, string speaker)
    {
        if (target == null) return;
        Typewriter w = target.GetComponent<Typewriter>();
        if (w == null)
        {
            w = target.gameObject.AddComponent<Typewriter>();
            w.text = target;
            w.BuildArrow();
        }
        w.Begin(content, speaker);
    }

    /// <summary>Completa a fala. Devolve true se ela ainda estava sendo escrita.</summary>
    public static bool Finish(TMP_Text target)
    {
        Typewriter w = target != null ? target.GetComponent<Typewriter>() : null;
        if (w == null || !w.typing) return false;
        w.Complete();
        return true;
    }

    private void Begin(string content, string speaker)
    {
        text.text = content;
        text.maxVisibleCharacters = 0;
        text.ForceMeshUpdate();
        total = text.textInfo.characterCount;
        shown = 0f;
        lastBlip = 0;
        // Cada pessoa tem um tom, sempre o mesmo
        int hash = 0;
        foreach (char c in speaker ?? "") hash = hash * 31 + c;
        pitch = 0.9f + Mathf.Abs(hash % 7) * 0.06f;
        typing = true;
        if (arrow != null) arrow.enabled = false;
        if (Instant || total == 0) Complete();
    }

    private void Complete()
    {
        typing = false;
        text.maxVisibleCharacters = 99999;
        if (arrow != null) arrow.enabled = true;
    }

    private void BuildArrow()
    {
        if (arrowSprite == null) arrowSprite = Resources.Load<Sprite>("Sprites/Hud/QuestIcon");
        if (arrowSprite == null || !(text is TextMeshProUGUI)) return;
        GameObject go = new GameObject("Continuar", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(text.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(34f, 34f);
        arrow = go.AddComponent<Image>();
        arrow.sprite = arrowSprite;
        arrow.preserveAspect = true;
        arrow.raycastTarget = false;
        arrow.enabled = false;
    }

    private void OnDisable()
    {
        if (typing) Complete();
        if (arrow != null) arrow.enabled = false;
    }

    private void Update()
    {
        if (arrow != null && arrow.enabled)
            arrow.rectTransform.anchoredPosition = new Vector2(-14f, 12f + Mathf.Sin(Time.unscaledTime * 5f) * 4f);
        if (!typing) return;

        shown += Time.unscaledDeltaTime * LettersPerSecond;
        int visible = Mathf.Min(total, Mathf.FloorToInt(shown));
        text.maxVisibleCharacters = visible;
        if (visible - lastBlip >= 3)
        {
            lastBlip = visible;
            GameAudio.Blip(pitch);
        }
        if (visible >= total) Complete();
    }
}
