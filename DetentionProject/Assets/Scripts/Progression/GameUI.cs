using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD de progressão criado em tempo de execução (não precisa de prefab):
/// objetivo atual, mensagens rápidas, barra de vida do chefe e tela final.
/// </summary>
public class GameUI : MonoBehaviour
{
    private static GameUI instance;

    public static GameUI Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("[GameUI]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<GameUI>();
                instance.Build();
            }
            return instance;
        }
    }

    private TMP_FontAsset font;
    private GameObject objectiveRoot;
    private TextMeshProUGUI objectiveText;
    private CanvasGroup toastGroup;
    private TextMeshProUGUI toastText;
    private GameObject bossRoot;
    private TextMeshProUGUI bossName;
    private RectTransform bossFill;
    private CanvasGroup endingGroup;
    private TextMeshProUGUI endingText;
    private Coroutine toastRoutine;

    private void Build()
    {
        font = Resources.Load<TMP_FontAsset>("Menu/quadriana SDF 1");
        if (font == null) font = TMP_Settings.defaultFontAsset;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Objetivo (canto superior direito)
        objectiveRoot = Panel("Objective", transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -30), new Vector2(560, 110), new Color(0, 0, 0, 0.55f));
        TextMeshProUGUI title = Label("Title", objectiveRoot.transform, "OBJETIVO", 26, TextAlignmentOptions.TopLeft);
        Stretch(title.rectTransform, new Vector2(18, 10), new Vector2(-18, -8));
        title.color = new Color(1f, 0.85f, 0.35f);
        objectiveText = Label("Text", objectiveRoot.transform, "", 24, TextAlignmentOptions.TopLeft);
        Stretch(objectiveText.rectTransform, new Vector2(18, 10), new Vector2(-18, -42));

        // Mensagem rápida (centro inferior)
        GameObject toast = Panel("Toast", transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 220), new Vector2(1100, 110), new Color(0, 0, 0, 0.7f));
        toastGroup = toast.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0;
        toastText = Label("Text", toast.transform, "", 30, TextAlignmentOptions.Center);
        Stretch(toastText.rectTransform, new Vector2(20, 10), new Vector2(-20, -10));

        // Barra do chefe (centro superior)
        bossRoot = Panel("BossBar", transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(900, 70), new Color(0, 0, 0, 0));
        bossName = Label("Name", bossRoot.transform, "", 30, TextAlignmentOptions.Top);
        Stretch(bossName.rectTransform, Vector2.zero, Vector2.zero);
        GameObject back = Panel("Back", bossRoot.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 12), new Vector2(0, 22), new Color(0.1f, 0.05f, 0.05f, 0.85f));
        GameObject fill = Panel("Fill", back.transform, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Color(0.8f, 0.12f, 0.12f, 1f));
        bossFill = fill.GetComponent<RectTransform>();
        bossFill.pivot = new Vector2(0, 0.5f);
        bossFill.offsetMin = new Vector2(3, 3);
        bossFill.offsetMax = new Vector2(-3, -3);
        bossRoot.SetActive(false);

        // Tela final
        GameObject ending = Panel("Ending", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.black);
        RectTransform er = ending.GetComponent<RectTransform>();
        er.offsetMin = Vector2.zero;
        er.offsetMax = Vector2.zero;
        endingGroup = ending.AddComponent<CanvasGroup>();
        endingGroup.alpha = 0;
        endingGroup.blocksRaycasts = false;
        endingText = Label("Text", ending.transform, "", 40, TextAlignmentOptions.Center);
        Stretch(endingText.rectTransform, new Vector2(100, 100), new Vector2(-100, -100));
        ending.SetActive(false);

        objectiveRoot.SetActive(false);
    }

    #region helpers
    private GameObject Panel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    private TextMeshProUGUI Label(string name, Transform parent, string text, float size, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.enableWordWrapping = true;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }
    #endregion

    public void SetObjectiveVisible(bool visible)
    {
        objectiveRoot.SetActive(visible);
        if (visible) RefreshObjective();
    }

    public void RefreshObjective()
    {
        objectiveText.text = GameProgress.CurrentObjective();
    }

    public void ShowMessage(string message, float duration = 3.5f)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(message, duration));
    }

    private IEnumerator ToastRoutine(string message, float duration)
    {
        toastText.text = message;
        for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            toastGroup.alpha = t / 0.25f;
            yield return null;
        }
        toastGroup.alpha = 1;
        yield return new WaitForSecondsRealtime(duration);
        for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            toastGroup.alpha = 1 - t / 0.5f;
            yield return null;
        }
        toastGroup.alpha = 0;
        toastRoutine = null;
    }

    public void ShowBossBar(string name)
    {
        bossName.text = name;
        SetBossHealth(1f);
        bossRoot.SetActive(true);
    }

    public void SetBossHealth(float normalized)
    {
        normalized = Mathf.Clamp01(normalized);
        bossFill.anchorMax = new Vector2(normalized, 1);
    }

    public void HideBossBar()
    {
        bossRoot.SetActive(false);
    }

    public void HideAll()
    {
        HideBossBar();
        SetObjectiveVisible(false);
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = null;
        toastGroup.alpha = 0;
        endingGroup.alpha = 0;
        endingGroup.gameObject.SetActive(false);
    }

    /// <summary>Mostra a tela final com créditos e volta ao menu principal.</summary>
    public IEnumerator PlayEnding(float holdSeconds = 9f)
    {
        endingText.text =
            "<size=64>FIM</size>\n\n" +
            "O Diretor foi derrotado e o caos no campus acabou.\n\n" +
            "<color=#FFD95A>Detention</color>\n" +
            "Miguel dos Santos  •  Luan Seta  •  Isabela Mageste\n\n" +
            "<size=30>Obrigado por jogar!</size>";
        endingGroup.gameObject.SetActive(true);
        for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime)
        {
            endingGroup.alpha = t / 1.5f;
            yield return null;
        }
        endingGroup.alpha = 1;
        yield return new WaitForSecondsRealtime(holdSeconds);
        Loader.Load(Loader.Scene.MainMenu);
    }
}
