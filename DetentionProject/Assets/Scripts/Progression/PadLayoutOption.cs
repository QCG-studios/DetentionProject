using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Botão "Controle" nas Configurações do menu principal: alterna os nomes dos botões entre Xbox e
/// PlayStation. (No menu de pausa a mesma opção é uma linha do VolumeOptions.)
/// </summary>
public class PadLayoutOption : MonoBehaviour
{
    private TextMeshProUGUI value;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != nameof(Loader.Scene.MainMenu)) return;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (RectTransform rt in root.GetComponentsInChildren<RectTransform>(true))
                if (rt.name == "SettingsPanel" && rt.GetComponentInChildren<PadLayoutOption>(true) == null) Build(rt);
    }

    /// <summary>Ocupa o espaço vazio ao lado da barra de Ambiente, com o mesmo rótulo das barras.</summary>
    private static void Build(RectTransform panel)
    {
        Transform ambiance = panel.Find("AmbianceSlider");
        if (ambiance == null) return;

        GameObject go = new GameObject("PadLayoutButton", typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(panel, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(350, -31);
        rt.sizeDelta = new Vector2(650, 80);
        Image frame = go.AddComponent<Image>();
        frame.color = Color.white;
        Button button = go.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = colors.selectedColor = new Color(1f, 0.85f, 0.35f);
        colors.pressedColor = new Color(0.85f, 0.7f, 0.25f);
        button.colors = colors;

        RectTransform inner = new GameObject("Fundo", typeof(RectTransform)).GetComponent<RectTransform>();
        inner.SetParent(rt, false);
        inner.anchorMin = Vector2.zero;
        inner.anchorMax = Vector2.one;
        inner.offsetMin = new Vector2(6, 6);
        inner.offsetMax = new Vector2(-6, -6);
        Image back = inner.gameObject.AddComponent<Image>();
        back.color = new Color(0.08f, 0.06f, 0.14f);
        back.raycastTarget = false;

        Transform label = ambiance.Find("AmbianceVolume");
        if (label != null)
        {
            TextMeshProUGUI copy = Instantiate(label.gameObject, rt, false).GetComponent<TextMeshProUGUI>();
            if (copy != null) copy.text = "Controller:";
        }

        PadLayoutOption option = go.AddComponent<PadLayoutOption>();
        option.value = new GameObject("Valor", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        option.value.transform.SetParent(inner, false);
        option.value.rectTransform.anchorMin = Vector2.zero;
        option.value.rectTransform.anchorMax = Vector2.one;
        option.value.rectTransform.offsetMin = option.value.rectTransform.offsetMax = Vector2.zero;
        option.value.font = GameFont.Asset;
        option.value.fontSize = 38;
        option.value.alignment = TextAlignmentOptions.Center;
        option.value.raycastTarget = false;
        button.onClick.AddListener(() =>
        {
            GamepadSupport.ToggleLayout();
            option.Refresh();
        });
        option.Refresh();
    }

    private void OnEnable() => Refresh();

    private void Refresh()
    {
        if (value != null) value.text = "<  " + GamepadSupport.LayoutName + "  >";
    }
}
