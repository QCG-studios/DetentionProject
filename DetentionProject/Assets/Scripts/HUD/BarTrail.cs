using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rastro claro atrás de uma barra do HUD (Slider): quando ela desce, o rastro espera um instante e
/// desce atrás, mostrando quanto foi perdido. Usa o próprio desenho do preenchimento da barra.
/// </summary>
public class BarTrail : MonoBehaviour
{
    private Slider slider;
    private RectTransform trail;
    private float shown = 1f;
    private float hold;
    private float lastValue;

    public static void Attach(Slider slider, Color color)
    {
        if (slider == null || slider.fillRect == null || slider.GetComponent<BarTrail>() != null) return;
        Image fill = slider.fillRect.GetComponent<Image>();
        if (fill == null) return;
        BarTrail t = slider.gameObject.AddComponent<BarTrail>();
        t.slider = slider;
        GameObject go = new GameObject("Rastro", typeof(RectTransform));
        t.trail = go.GetComponent<RectTransform>();
        t.trail.SetParent(slider.fillRect.parent, false);
        t.trail.SetSiblingIndex(slider.fillRect.GetSiblingIndex());
        t.trail.pivot = slider.fillRect.pivot;
        t.trail.sizeDelta = slider.fillRect.sizeDelta;
        t.trail.anchoredPosition = slider.fillRect.anchoredPosition;
        Image img = go.AddComponent<Image>();
        img.sprite = fill.sprite;
        img.type = fill.type;
        img.color = color;
        img.raycastTarget = false;
        t.shown = t.lastValue = slider.normalizedValue;
        t.Apply();
    }

    private void Update()
    {
        float value = slider.normalizedValue;
        if (value < lastValue - 0.0001f) hold = 0.3f;
        lastValue = value;
        if (shown < value) shown = value;
        else if (hold > 0f) hold -= Time.unscaledDeltaTime;
        else shown = Mathf.MoveTowards(shown, value, Time.unscaledDeltaTime * 0.7f);
        Apply();
    }

    private void Apply()
    {
        trail.anchorMin = new Vector2(0f, 0f);
        trail.anchorMax = new Vector2(shown, 1f);
    }
}
