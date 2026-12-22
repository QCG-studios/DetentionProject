using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu principal no estilo novo, sobre o céu da cena: título dourado, botões de madeira com
/// moldura dourada (o escolhido em vermelho, com contorno branco e um losango de cada lado),
/// Configurações num painel com a mesma lista de opções do jogo, créditos no mesmo painel e a
/// confirmação de jogo novo numa janela própria. Nenhuma tecla aparece na tela.
/// </summary>
public class MainMenuSkin : MonoBehaviour
{
    private static MainMenuSkin current;

    private RectTransform canvas;
    private GameObject mainPanel, settingsPanel, creditsPanel;
    private Button settingsBack;
    private RectTransform settingsRoot;
    private OptionsView options;
    private RectTransform backRow;
    private int settingsRow;
    private float navCooldown;
    private Vector2 lastMouse;
    private readonly List<(CanvasGroup g, float alpha)> fading = new List<(CanvasGroup, float)>();

    /// <summary>CanvasGroup próprio do elemento (o Continuar já tem um, que deixa ele apagado sem jogo salvo).</summary>
    private static (CanvasGroup, float) Fader(GameObject go)
    {
        CanvasGroup g = go.GetComponent<CanvasGroup>();
        if (g == null) g = go.AddComponent<CanvasGroup>();
        return (g, g.alpha);
    }

    // confirmação de jogo novo
    private RectTransform confirmRoot;
    private RectTransform[] confirmButtons;
    private int confirmIndex;
    private System.Action confirmYes;
    private int confirmFrame;
    private readonly List<Selectable> disabled = new List<Selectable>();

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
            if (root.name == "Canvas" && root.GetComponent<MainMenuSkin>() == null)
                root.AddComponent<MainMenuSkin>();
    }

    private void Start()
    {
        current = this;
        canvas = transform as RectTransform;
        FitCanvas(GetComponent<Canvas>());
        mainPanel = Find("MainPanel");
        settingsPanel = Find("SettingsPanel");
        creditsPanel = Find("CreditsPanel");
        if (mainPanel == null) { enabled = false; return; }

        // Título dourado no meio (o céu estrelado é o Image do painel e fica como está)
        Transform title = mainPanel.transform.Find("title");
        if (title != null)
        {
            fading.Add(Fader(title.gameObject));
            TMP_Text t = title.GetComponent<TMP_Text>();
            if (t != null)
            {
                t.color = UiKit.Gold2;
                t.alignment = TextAlignmentOptions.Center;
                t.margin = Vector4.zero; // a cena tinha margens tortas (bem mais à direita que à esquerda)
                t.enableWordWrapping = false;
                t.fontSize = 150;
            }
            RectTransform tr = title as RectTransform;
            tr.sizeDelta = new Vector2(1400, 200);
            PlaceAt(tr, new Vector2(0, 330));
        }

        // Botões em coluna no centro
        string[] order = { "ContinueButton", "NewGameButton", "SettingsButton", "CreditsButton", "ExitButton " };
        for (int i = 0; i < order.Length; i++)
        {
            Transform b = mainPanel.transform.Find(order[i]);
            if (b == null) continue;
            RectTransform br = b as RectTransform;
            br.sizeDelta = new Vector2(520, 84);
            PlaceAt(br, new Vector2(0, 540 - 462 - i * 104));
            MenuButtonSkin.Attach(b.GetComponent<Button>());
            fading.Add(Fader(b.gameObject));
        }

        TextMeshProUGUI version = UiKit.Text(canvas, "versão " + Application.version, 24, UiKit.Muted, TextAlignmentOptions.BottomRight);
        UiKit.Place(version.rectTransform, new Vector2(-40, 30), new Vector2(400, 40), new Vector2(1, 0), new Vector2(1, 0));

        if (settingsPanel != null) BuildSettings();
        if (creditsPanel != null) SkinCredits();
    }

    private GameObject Find(string name)
    {
        Transform t = transform.Find(name);
        return t != null ? t.gameObject : null;
    }

    /// <summary>
    /// Coloca um elemento num ponto a partir do centro da tela. Os pais (MainPanel, SettingsPanel,
    /// CreditsPanel) cobrem a tela toda, então o centro deles é o centro da tela.
    /// </summary>
    private static void PlaceAt(RectTransform rt, Vector2 canvasPoint)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = canvasPoint;
    }

    /// <summary>
    /// O Canvas escalava pela largura: em telas mais estreitas ou mais largas que 16:9 o menu saía
    /// do lugar. Com "Expand" a área de 1920x1080 sempre cabe inteira na tela.
    /// </summary>
    public static void FitCanvas(Canvas c)
    {
        CanvasScaler scaler = c != null ? c.GetComponent<CanvasScaler>() : null;
        if (scaler == null) return;
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    // ------------------------------------------------------------------ configurações

    private void BuildSettings()
    {
        Transform back = settingsPanel.transform.Find("SettingsBackButton");
        settingsBack = back != null ? back.GetComponent<Button>() : null;
        DarkenOverlay(settingsPanel);
        settingsRoot = UiKit.Panel("Configuracoes", settingsPanel.transform, Vector2.zero, new Vector2(1040, 860), UiKit.Alpha(UiKit.Wood, 0.95f));
        PlaceAt(settingsRoot, new Vector2(0, -10));
        UiKit.OrnamentTitle(settingsRoot, "Configurações", new Vector2(0, 350), 50, UiKit.Gold2, 170);
        options = new OptionsView();
        options.Build(settingsRoot, 250, 920, 76, 20);
        backRow = UiKit.Place(UiKit.Rect("Voltar", settingsRoot), new Vector2(0, -350), new Vector2(360, 76));
        RefreshSettings();
    }

    private void HideOldSettings()
    {
        foreach (Transform c in settingsPanel.transform)
            if (c != settingsRoot && c.gameObject.activeSelf) c.gameObject.SetActive(false);
        if (settingsBack != null) settingsBack.interactable = false; // o Voltar daqui é o de baixo da lista
    }

    private void RefreshSettings()
    {
        options.Select(Mathf.Min(settingsRow, options.Count - 1));
        if (settingsRow == options.Count) options.Select(-1);
        foreach (Transform c in backRow) Destroy(c.gameObject);
        MenuButton.Draw(backRow, "Voltar", settingsRow == options.Count, false, 36);
    }

    private void UpdateSettings()
    {
        HideOldSettings();
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null) EventSystem.current.SetSelectedGameObject(null);
        Vector2 nav = Nav(out bool step);
        bool confirm = ConfirmPressed();
        int rows = options.Count + 1;
        if (step && nav.y != 0) { settingsRow = Mathf.Clamp(settingsRow - (int)nav.y, 0, rows - 1); RefreshSettings(); }
        else if (step && nav.x != 0 && settingsRow < options.Count) options.Change((int)nav.x);
        if (confirm)
        {
            if (settingsRow == options.Count) { CloseSettings(); return; }
            options.Confirm();
        }
        if (CancelPressed()) { CloseSettings(); return; }

        Mouse m = Mouse.current;
        if (m == null) return;
        Vector2 pos = m.position.ReadValue();
        bool moved = (pos - lastMouse).sqrMagnitude > 4f, click = m.leftButton.wasPressedThisFrame;
        lastMouse = pos;
        if (!moved && !click) return;
        if (options.HandleMouse(pos, click, moved)) { settingsRow = options.Selected; RefreshSettings(); }
        else if (RectTransformUtility.RectangleContainsScreenPoint(backRow, pos, null))
        {
            if (settingsRow != options.Count) { settingsRow = options.Count; RefreshSettings(); }
            if (click) CloseSettings();
        }
    }

    private void CloseSettings()
    {
        settingsRow = 0;
        RefreshSettings();
        if (settingsBack != null) settingsBack.onClick.Invoke(); // fecha o painel e toca o som, como antes
    }

    /// <summary>O painel antigo cobre a tela com um cinza claro: vira uma sombra escura sobre o céu.</summary>
    private static void DarkenOverlay(GameObject panel)
    {
        Image img = panel.GetComponent<Image>();
        if (img != null) img.color = new Color(0f, 0f, 0f, 0.45f);
    }

    // ------------------------------------------------------------------ créditos

    private void SkinCredits()
    {
        Transform img = creditsPanel.transform.Find("Image");
        RectTransform area = img as RectTransform;
        if (img != null && img.GetComponent<Image>() != null) img.GetComponent<Image>().enabled = false;
        RectTransform panel = UiKit.Rect("Painel", creditsPanel.transform);
        panel.sizeDelta = new Vector2(1740, 900);
        DarkenOverlay(creditsPanel);
        PlaceAt(panel, new Vector2(0, -10));
        panel.SetSiblingIndex(area != null ? area.GetSiblingIndex() + 1 : 0);
        UiKit.Background(panel, UiKit.Alpha(UiKit.Wood, 0.95f));
        UiKit.Frame(panel, UiKit.Gold);
        foreach (TMP_Text t in creditsPanel.GetComponentsInChildren<TMP_Text>(true))
            if (t.GetComponentInParent<Button>() == null) t.color = t.color.grayscale > 0.9f ? UiKit.Cream : UiKit.Gold2;
        Transform back = creditsPanel.transform.Find("CreditsBackButton");
        if (back != null) MenuButtonSkin.Attach(back.GetComponent<Button>());
    }

    // ------------------------------------------------------------------ confirmação de jogo novo

    /// <summary>Janela "Apagar o jogo salvo?" com Cancelar já escolhido.</summary>
    public static bool Confirm(System.Action onYes)
    {
        if (current == null || !current.isActiveAndEnabled) return false;
        current.OpenConfirm(onYes);
        return true;
    }

    private void OpenConfirm(System.Action onYes)
    {
        confirmYes = onYes;
        confirmFrame = Time.frameCount;
        disabled.Clear();
        foreach (Button b in mainPanel.GetComponentsInChildren<Button>())
            if (b.interactable) { b.interactable = false; disabled.Add(b); }
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        confirmRoot = UiKit.Stretch(UiKit.Rect("Confirmar", canvas));
        UiKit.Fill(confirmRoot, new Color(0, 0, 0, 0.6f)).raycastTarget = true;
        RectTransform box = UiKit.Panel("Janela", confirmRoot, new Vector2(0, -10), new Vector2(900, 380), UiKit.Alpha(UiKit.Wood, 0.97f));
        UiKit.OrnamentTitle(box, "Novo jogo", new Vector2(0, 120), 46, UiKit.Gold2, 150);
        TextMeshProUGUI msg = UiKit.Text(box, "Isso apaga o jogo salvo.\nQuer mesmo começar de novo?", 36, UiKit.Cream);
        UiKit.Place(msg.rectTransform, new Vector2(0, 20), new Vector2(800, 110));
        confirmButtons = new[]
        {
            UiKit.Place(UiKit.Rect("Cancelar", box), new Vector2(-175, -110), new Vector2(260, 76)),
            UiKit.Place(UiKit.Rect("Apagar", box), new Vector2(175, -110), new Vector2(260, 76)),
        };
        confirmIndex = 0;
        RefreshConfirm();
        GameAudio.Denied();
    }

    private void RefreshConfirm()
    {
        string[] labels = { "Cancelar", "Apagar" };
        for (int i = 0; i < confirmButtons.Length; i++)
        {
            foreach (Transform c in confirmButtons[i]) Destroy(c.gameObject);
            MenuButton.Draw(confirmButtons[i], labels[i], i == confirmIndex, false, 36);
        }
    }

    private void UpdateConfirm()
    {
        if (Time.frameCount == confirmFrame) return;
        Vector2 nav = Nav(out bool step);
        if (step && nav.x != 0) { confirmIndex = nav.x < 0 ? 0 : 1; RefreshConfirm(); }
        bool confirm = ConfirmPressed();
        Mouse m = Mouse.current;
        if (m != null)
        {
            Vector2 pos = m.position.ReadValue();
            bool moved = (pos - lastMouse).sqrMagnitude > 4f, click = m.leftButton.wasPressedThisFrame;
            lastMouse = pos;
            for (int i = 0; i < confirmButtons.Length; i++)
                if ((moved || click) && RectTransformUtility.RectangleContainsScreenPoint(confirmButtons[i], pos, null))
                {
                    if (i != confirmIndex) { confirmIndex = i; RefreshConfirm(); }
                    if (click) confirm = true;
                }
        }
        if (CancelPressed()) { CloseConfirm(false); return; }
        if (confirm) CloseConfirm(confirmIndex == 1);
    }

    private void CloseConfirm(bool yes)
    {
        Destroy(confirmRoot.gameObject);
        confirmRoot = null;
        foreach (Selectable s in disabled) if (s != null) s.interactable = true;
        disabled.Clear();
        System.Action act = confirmYes;
        confirmYes = null;
        if (yes) act?.Invoke();
    }

    // ------------------------------------------------------------------ loop

    private void Update()
    {
        if (confirmRoot != null) { UpdateConfirm(); FadeMain(true); return; }
        bool sub = confirmRoot != null || (settingsPanel != null && settingsPanel.activeSelf) || (creditsPanel != null && creditsPanel.activeSelf);
        FadeMain(sub);
        if (settingsPanel != null && settingsPanel.activeSelf && options != null) UpdateSettings();
        else if (settingsBack != null && !settingsBack.interactable) settingsBack.interactable = true;
    }

    private void FadeMain(bool hidden)
    {
        foreach (var (g, alpha) in fading)
            if (g != null) { g.alpha = Mathf.MoveTowards(g.alpha, hidden ? 0f : alpha, Time.unscaledDeltaTime * 8f); g.blocksRaycasts = !hidden && g.interactable; }
    }

    private Vector2 Nav(out bool step)
    {
        Vector2 v = Vector2.zero;
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.leftArrowKey.isPressed || k.aKey.isPressed) v.x -= 1;
            if (k.rightArrowKey.isPressed || k.dKey.isPressed) v.x += 1;
            if (k.upArrowKey.isPressed || k.wKey.isPressed) v.y += 1;
            if (k.downArrowKey.isPressed || k.sKey.isPressed) v.y -= 1;
        }
        Gamepad g = Gamepad.current;
        if (g != null)
        {
            Vector2 s = g.leftStick.ReadValue() + g.dpad.ReadValue();
            if (Mathf.Abs(s.x) > 0.5f) v.x += Mathf.Sign(s.x);
            if (Mathf.Abs(s.y) > 0.5f) v.y += Mathf.Sign(s.y);
        }
        v = new Vector2(Mathf.Clamp(v.x, -1, 1), Mathf.Clamp(v.y, -1, 1));
        if (v.x != 0 && v.y != 0) v.x = 0;
        navCooldown -= Time.unscaledDeltaTime;
        step = v != Vector2.zero && navCooldown <= 0f;
        if (v == Vector2.zero) navCooldown = 0f;
        else if (step) navCooldown = 0.18f;
        return v;
    }

    private static bool ConfirmPressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame)) return true;
        Gamepad g = Gamepad.current;
        return g != null && g.buttonSouth.wasPressedThisFrame;
    }

    private static bool CancelPressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame) return true;
        Gamepad g = Gamepad.current;
        return g != null && g.buttonEast.wasPressedThisFrame;
    }
}

/// <summary>
/// Visual novo para um Button que já existe na cena: madeira com moldura dourada; escolhido (pelo
/// teclado/controle ou com o mouse por cima) fica vermelho, com contorno branco e losangos.
/// </summary>
public class MenuButtonSkin : MonoBehaviour, IPointerEnterHandler
{
    private Button button;
    private Image back;
    private GameObject selection;
    private TMP_Text label;
    private CanvasGroup group;

    public static void Attach(Button b)
    {
        if (b == null || b.GetComponent<MenuButtonSkin>() != null) return;
        b.gameObject.AddComponent<MenuButtonSkin>().button = b;
    }

    private void Start()
    {
        if (button == null) button = GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        Image old = GetComponent<Image>();
        if (old != null) old.color = new Color(1, 1, 1, 0); // continua recebendo o clique, mas não aparece
        RectTransform rt = transform as RectTransform;
        back = UiKit.Background(rt, UiKit.Wood);
        UiKit.Frame(rt, UiKit.Gold).transform.SetSiblingIndex(1);
        RectTransform sel = UiKit.Stretch(UiKit.Rect("Selecao", rt));
        sel.SetSiblingIndex(2);
        UiKit.Outline(sel, Color.white);
        float w = rt.rect.width > 1 ? rt.rect.width : rt.sizeDelta.x;
        UiKit.Diamond(sel, new Vector2(-w / 2 - 40, 0), 48);
        UiKit.Diamond(sel, new Vector2(w / 2 + 40, 0), 48);
        selection = sel.gameObject;
        label = GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.transform.SetAsLastSibling();
        group = GetComponentInParent<CanvasGroup>();
        Refresh();
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (button != null && button.interactable && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
    }

    private void Update() => Refresh();

    private void Refresh()
    {
        if (back == null) return;
        bool usable = button.interactable && (group == null || group.interactable);
        bool on = usable && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        back.color = on ? UiKit.Red : UiKit.Alpha(UiKit.Wood, 0.9f);
        if (selection.activeSelf != on) selection.SetActive(on);
        if (label != null)
        {
            label.color = on ? UiKit.Gold2 : usable ? UiKit.Cream : UiKit.Rgb(120, 104, 86);
            label.fontSize = on ? 42 : 40;
        }
    }
}
