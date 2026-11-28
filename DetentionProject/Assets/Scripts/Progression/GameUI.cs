using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// HUD de progressão criado em tempo de execução (não precisa de prefab):
/// objetivo atual, mensagens rápidas, barra de vida do chefe e tela final.
/// </summary>
public partial class GameUI : MonoBehaviour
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
    private TextMeshProUGUI sideText;
    private TextMeshProUGUI objectiveTitle;
    private TMP_Text sceneQuestText;      // texto do card "Quests" do #Canvas (card original de missões)
    private bool objectiveVisible;
    private RectTransform letterTop;
    private RectTransform letterBottom;
    private Coroutine letterboxRoutine;
    private GameObject dialogueRoot;
    private TextMeshProUGUI dialogueName;
    private TextMeshProUGUI dialogueText;
    private TextMeshProUGUI dialogueHint;
    private List<string> dialogueLines;
    private int dialogueIndex;
    private int dialogueOpenedFrame;
    private System.Action dialogueFinished;
    private PlayerInputReader dialoguePlayerInput;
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
        font = GameFont.Asset;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        // Mesmas proporções do Canvas do jogo (#Canvas: 1920x1080, casando pela largura)
        scaler.matchWidthOrHeight = 0f;

        // Objetivo (canto superior direito)
        objectiveRoot = Frame("Objective", transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -30), new Vector2(600, 190));
        TextMeshProUGUI title = Label("Title", objectiveRoot.transform, "OBJETIVO", 26, TextAlignmentOptions.TopLeft);
        objectiveTitle = title;
        Stretch(title.rectTransform, new Vector2(18, 10), new Vector2(-18, -8));
        title.color = new Color(1f, 0.85f, 0.35f);
        objectiveText = Label("Text", objectiveRoot.transform, "", 24, TextAlignmentOptions.TopLeft);
        Stretch(objectiveText.rectTransform, new Vector2(22, 60), new Vector2(-22, -46));
        FitText(objectiveText, 16, 24);
        sideText = Label("Side", objectiveRoot.transform, "", 21, TextAlignmentOptions.BottomLeft);
        sideText.color = new Color(0.75f, 0.9f, 1f);
        Stretch(sideText.rectTransform, new Vector2(18, 10), new Vector2(-18, -130));

        // Caixa de diálogo das quests (parte de baixo da tela)
        dialogueRoot = Frame("Dialogue", transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(1400, 230));
        dialogueName = Label("Name", dialogueRoot.transform, "", 32, TextAlignmentOptions.TopLeft);
        dialogueName.color = new Color(1f, 0.85f, 0.35f);
        Stretch(dialogueName.rectTransform, new Vector2(34, 20), new Vector2(-34, -22));
        dialogueText = Label("Text", dialogueRoot.transform, "", 30, TextAlignmentOptions.TopLeft);
        Stretch(dialogueText.rectTransform, new Vector2(34, 44), new Vector2(-34, -68));
        FitText(dialogueText, 20, 30);
        dialogueHint = Label("Hint", dialogueRoot.transform, "", 20, TextAlignmentOptions.BottomRight);
        dialogueHint.color = new Color(1, 1, 1, 0.6f);
        Stretch(dialogueHint.rectTransform, new Vector2(34, 16), new Vector2(-34, -16));
        GamepadSupport.OnDeviceChanged += RefreshPrompts;
        dialogueRoot.SetActive(false);

        // Mensagem rápida (centro inferior)
        GameObject toast = Frame("Toast", transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 220), new Vector2(1100, 120));
        toastGroup = toast.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0;
        toastText = Label("Text", toast.transform, "", 30, TextAlignmentOptions.Center);
        Stretch(toastText.rectTransform, new Vector2(30, 16), new Vector2(-30, -16));
        FitText(toastText, 18, 30);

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

        // Barras de cinema (cutscenes)
        letterTop = Panel("LetterboxTop", transform, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, new Vector2(0, 0), Color.black).GetComponent<RectTransform>();
        letterBottom = Panel("LetterboxBottom", transform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 0), Color.black).GetComponent<RectTransform>();
        letterTop.SetSiblingIndex(0);
        letterBottom.SetSiblingIndex(0);

        BuildExtras(); // GameUI.Items.cs: aviso de item novo, HUD do café, fade e Carteira
    }

    #region helpers
    private static readonly Color FrameLight = new Color(0.95f, 0.93f, 0.88f, 1f);
    private static readonly Color FrameDark = new Color(0.07f, 0.06f, 0.09f, 0.96f);
    private static readonly Color FrameSelected = new Color(1f, 0.82f, 0.3f, 1f);

    /// <summary>
    /// Moldura no estilo do HUD do jogo (borda clara, faixa escura, filete claro e fundo escuro),
    /// feita com Images esticadas: não distorce como os sprites de moldura esticados.
    /// O Image da raiz é a borda externa (trocar a cor dele destaca a moldura).
    /// </summary>
    private GameObject Frame(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
    {
        GameObject root = Panel(name, parent, anchorMin, anchorMax, pos, size, FrameLight);
        Layer("Gap", root.transform, 4, FrameDark);
        Layer("Line", root.transform, 7, new Color(FrameLight.r, FrameLight.g, FrameLight.b, 0.55f));
        Layer("Fill", root.transform, 9, FrameDark);
        return root;
    }

    private static void Layer(string name, Transform parent, float inset, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    /// <summary>Texto reduz a fonte em vez de vazar da caixa.</summary>
    private static void FitText(TextMeshProUGUI t, float min, float max)
    {
        t.enableAutoSizing = true;
        t.fontSizeMin = min;
        t.fontSizeMax = max;
        t.overflowMode = TextOverflowModes.Ellipsis;
    }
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
        objectiveVisible = visible;
        if (visible) sceneQuestText = null; // nova cena: procura o card de novo
        RefreshObjective();
    }

    /// <summary>
    /// O objetivo principal vai no card original de missões do HUD (#Canvas > Quests).
    /// O painel próprio só aparece pequeno, abaixo dele, para quest extra e café.
    /// Se a cena não tiver o card, o painel próprio mostra tudo.
    /// </summary>
    public void RefreshObjective()
    {
        if (!objectiveVisible)
        {
            objectiveRoot.SetActive(false);
            return;
        }

        if (sceneQuestText == null) sceneQuestText = FindSceneQuestText();

        string objective = GameProgress.CurrentObjective();
        string side = GameProgress.SideInfo();
        RectTransform rt = objectiveRoot.GetComponent<RectTransform>();

        if (sceneQuestText != null)
        {
            sceneQuestText.text = objective;
            objectiveTitle.gameObject.SetActive(false);
            objectiveText.gameObject.SetActive(false);
            sideText.text = side;
            Stretch(sideText.rectTransform, new Vector2(22, 12), new Vector2(-22, -12));
            sideText.alignment = TextAlignmentOptions.Right;
            rt.anchoredPosition = new Vector2(-30, -120);
            rt.sizeDelta = new Vector2(560, string.IsNullOrEmpty(side) ? 0 : 44 + 26 * side.Split('\n').Length);
            objectiveRoot.SetActive(!string.IsNullOrEmpty(side));
        }
        else
        {
            objectiveTitle.gameObject.SetActive(true);
            objectiveText.gameObject.SetActive(true);
            objectiveText.text = objective;
            sideText.text = side;
            Stretch(sideText.rectTransform, new Vector2(18, 10), new Vector2(-18, -130));
            sideText.alignment = TextAlignmentOptions.BottomLeft;
            rt.anchoredPosition = new Vector2(-30, -30);
            rt.sizeDelta = new Vector2(600, 190);
            objectiveRoot.SetActive(true);
        }
    }

    private TMP_Text FindSceneQuestText()
    {
        foreach (TMP_Text t in FindObjectsOfType<TMP_Text>(true))
        {
            if (t.transform.IsChildOf(transform)) continue;
            if (t.transform.parent != null && t.transform.parent.name == "Quests")
            {
                // Os objetivos são mais longos que o texto original: reduz a fonte se precisar.
                if (!t.enableAutoSizing)
                {
                    t.fontSizeMax = t.fontSize;
                    t.fontSizeMin = Mathf.Min(18f, t.fontSize);
                    t.enableAutoSizing = true;
                }
                return t;
            }
        }
        return null;
    }

    /// <summary>Barras pretas em cima e embaixo (cutscene).</summary>
    public void SetLetterbox(bool on)
    {
        if (letterboxRoutine != null) StopCoroutine(letterboxRoutine);
        letterboxRoutine = StartCoroutine(LetterboxRoutine(on ? 130f : 0f));
        if (sceneQuestText != null) sceneQuestText.transform.parent.gameObject.SetActive(!on);
        if (on) objectiveRoot.SetActive(false); else RefreshObjective();
    }

    private IEnumerator LetterboxRoutine(float target)
    {
        float start = letterTop.sizeDelta.y;
        for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            float h = Mathf.Lerp(start, target, t / 0.5f);
            letterTop.sizeDelta = new Vector2(0, h);
            letterBottom.sizeDelta = new Vector2(0, h);
            yield return null;
        }
        letterTop.sizeDelta = new Vector2(0, target);
        letterBottom.sizeDelta = new Vector2(0, target);
        letterboxRoutine = null;
    }

    #region dialogue
    public bool IsDialogueOpen => dialogueRoot != null && dialogueRoot.activeSelf;

    /// <summary>Mostra falas em sequência; o player fica parado até o fim.</summary>
    public void ShowDialogue(string speaker, List<string> lines, System.Action onFinished = null)
    {
        if (lines == null || lines.Count == 0) { onFinished?.Invoke(); return; }

        dialogueLines = lines;
        dialogueIndex = 0;
        dialogueFinished = onFinished;
        dialogueOpenedFrame = Time.frameCount;
        dialogueName.text = speaker;
        dialogueText.text = lines[0];
        RefreshPrompts();
        dialogueRoot.SetActive(true);

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        dialoguePlayerInput = life != null ? life.input : null;
        if (dialoguePlayerInput != null) dialoguePlayerInput.DisablePlayerAction();
    }

    private void Update()
    {
        UpdateExtras();
        if (!IsDialogueOpen || Time.frameCount == dialogueOpenedFrame) return;
        if (!AdvancePressed()) return;

        dialogueIndex++;
        if (dialogueIndex < dialogueLines.Count)
        {
            dialogueText.text = dialogueLines[dialogueIndex];
            return;
        }

        CloseDialogue();
        System.Action done = dialogueFinished;
        dialogueFinished = null;
        done?.Invoke();
    }

    /// <summary>Atualiza as dicas de botão quando o jogador troca entre controle e teclado.</summary>
    private void RefreshPrompts()
    {
        if (dialogueHint != null) dialogueHint.text = $"[{GamepadSupport.ContinueKey}]  continuar";
        if (objectiveRoot != null && objectiveVisible) RefreshObjective();
    }

    public void CancelDialogue()
    {
        if (IsDialogueOpen) CloseDialogue();
        dialogueFinished = null;
    }

    private void CloseDialogue()
    {
        dialogueRoot.SetActive(false);
        if (dialoguePlayerInput != null) dialoguePlayerInput.EnablePlayerAction();
        dialoguePlayerInput = null;
    }

    private static bool AdvancePressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame))
            return true;
        Mouse m = Mouse.current;
        if (m != null && m.leftButton.wasPressedThisFrame) return true;
        Gamepad g = Gamepad.current;
        return g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame);
    }
    #endregion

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
        if (IsDialogueOpen) CloseDialogue();
        dialogueFinished = null;
        HideBossBar();
        SetObjectiveVisible(false);
        SetLetterbox(false);
        ResetExtras();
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
