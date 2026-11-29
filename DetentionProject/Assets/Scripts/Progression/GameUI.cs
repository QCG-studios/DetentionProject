using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// UI da progressão.
///
/// Usa os elementos que já existem no #Canvas de cada cena, para não duplicar nada:
///  - Quests/Text (TMP)           -> objetivo atual
///  - NpcContainer (Name/NpcText) -> falas das quests (mesma caixa dos diálogos do DialogueGraph)
///  - HudItems (Item1/Ammount)    -> caneca de café e cargas
///  - MainHud/ultimate_slot       -> aparece quando o player tem o Amuleto (bola de fogo)
///
/// O que não existia é criado com os sprites originais do HUD (Resources/Sprites/Hud),
/// na mesma escala de pixel do Canvas (1920x1080, 6,25 unidades por pixel de sprite):
///  - aviso rápido (moldura do toast_button), barra do chefe (BossBarBackground/BossLifeBar),
///  - Carteira (fundo PauseMenu_Opened, como o painel de opções, e slots HudItem),
///  - tela final, fade e barras de cinema.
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

    private const float PixelScale = 6.25f;                 // 1 pixel dos sprites do HUD = 6,25 unidades no Canvas
    private static readonly Color Highlight = new Color(1f, 0.85f, 0.35f);

    private TMP_FontAsset font;
    private AudioSource uiAudio;

    // objetivo / elementos da cena
    private bool objectiveVisible;
    private TMP_Text sceneQuestText;
    private GameObject sceneQuests;
    private GameObject sceneHudItems;
    // Esferas azuis do HUD (//spheres_grid: sphere, sphere (1)..(4)) = orbes azuis
    private readonly Image[] sceneOrbs = new Image[5];
    private Sprite orbSprite;

    /// <summary>Desenho da esfera azul do HUD (usado na cutscene dos orbes).</summary>
    public Sprite OrbSprite
    {
        get { FindSceneElements(); return orbSprite; }
    }
    private Image sceneCoffeeIcon;
    private TMP_Text sceneCoffeeAmount;
    private GameObject sceneUltimateSlot;
    private Image sceneUltimateIcon;
    private Image sceneUltimateCooldown;
    private static Sprite fireIcon;
    private GameObject sceneNpcContainer;
    private TMP_Text sceneNpcName;
    private TMP_Text sceneNpcText;
    private Scene cachedScene;
    private float coffeePulse;

    // diálogo
    private List<string> dialogueLines;
    private int dialogueIndex;
    private int dialogueOpenedFrame;
    private System.Action dialogueFinished;
    private PlayerInputReader dialoguePlayerInput;
    private bool dialogueOpen;
    private GameObject fallbackDialogue;
    private TextMeshProUGUI fallbackName;
    private TextMeshProUGUI fallbackText;

    // aviso rápido
    private CanvasGroup toastGroup;
    private TextMeshProUGUI toastText;
    private Coroutine toastRoutine;

    // chefe
    private GameObject bossRoot;
    private Image bossFill;
    private TextMeshProUGUI bossName;

    // final, fade, cinema
    private CanvasGroup endingGroup;
    private TextMeshProUGUI endingText;
    private CanvasGroup fadeGroup;
    private RectTransform letterTop;
    private RectTransform letterBottom;
    private Coroutine letterboxRoutine;
    private float letterboxTarget;
    private RectTransform liftedBox;
    private Vector2 liftedFrom;

    // tutorial de mecânica
    private GameObject tutorialRoot;
    private Image tutorialKey;
    private TextMeshProUGUI tutorialKeyLabel;
    private TextMeshProUGUI tutorialTitle;
    private TextMeshProUGUI tutorialText;
    private TextMeshProUGUI tutorialHint;

    // carteira
    private GameObject walletRoot;
    private readonly List<Image> walletSlots = new List<Image>();
    private readonly List<Image> walletIcons = new List<Image>();
    private TextMeshProUGUI walletName;
    private TextMeshProUGUI walletText;
    private TextMeshProUGUI walletHint;
    private int walletIndex;
    private float walletPrevTimeScale = 1f;
    private PlayerInputReader walletPlayerInput;
    private float navCooldown;
    private const int WalletColumns = 4;

    public bool IsDialogueOpen => dialogueOpen;
    public bool IsWalletOpen => walletRoot != null && walletRoot.activeSelf;
    /// <summary>Algo modal aberto (o menu de pausa não deve abrir por cima).</summary>
    /// <summary>Conversa, tutorial ou cutscene de item (sem contar a Carteira).</summary>
    public static bool IsTalkingOrCutscene => (instance != null && (instance.IsDialogueOpen || instance.IsTutorialOpen)) || ItemCutscene.IsPlaying || DirectorIntro.IsPlaying;
    public static bool IsAnyModalOpen => instance != null && (instance.IsWalletOpen || instance.IsDialogueOpen || instance.IsTutorialOpen || ItemCutscene.IsPlaying || DirectorIntro.IsPlaying);

    // =====================================================================
    // Construção
    // =====================================================================
    private void Build()
    {
        font = GameFont.Asset;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        // Mesmas configurações do #Canvas do jogo
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0f;
        scaler.referencePixelsPerUnit = 100;

        uiAudio = gameObject.AddComponent<AudioSource>();
        uiAudio.playOnAwake = false;
        uiAudio.ignoreListenerPause = true;

        Sprite toastFrame = CropSprite("Sprites/Hud/toast_button", new Rect(45, 11, 150, 52), 5);

        // Barras de cinema (atrás de tudo)
        letterTop = Rect("LetterboxTop", transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
        AddImage(letterTop.gameObject, Color.black);
        letterBottom = Rect("LetterboxBottom", transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, Vector2.zero);
        AddImage(letterBottom.gameObject, Color.black);

        // Barra do chefe: sprites de tela cheia (240x135) esticados no Canvas, como foram desenhados
        bossRoot = Rect("BossBar", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject;
        Image bossBack = AddImage(bossRoot, Color.white);
        bossBack.sprite = Resources.Load<Sprite>("Sprites/Hud/BossBarBackground");
        RectTransform fillRt = Rect("Life", bossRoot.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bossFill = AddImage(fillRt.gameObject, Color.white);
        bossFill.sprite = Resources.Load<Sprite>("Sprites/Hud/BossLifeBar");
        bossFill.type = Image.Type.Filled;
        bossFill.fillMethod = Image.FillMethod.Horizontal;
        bossFill.fillOrigin = 0;
        bossName = Label("Name", bossRoot.transform, "", 34, TextAlignmentOptions.Bottom);
        Place(bossName.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(1100, 60)); // acima da barra (96..136)
        bossRoot.SetActive(false);

        // Aviso rápido (moldura do toast_button), centro-alto: não briga com a caixa de diálogo nem com a barra do chefe
        RectTransform toastRt = Rect("Toast", transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(1150, 150));
        Image toastImg = AddImage(toastRt.gameObject, Color.white);
        SetPixelSprite(toastImg, toastFrame);
        toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0;
        toastText = Label("Text", toastRt, "", 30, TextAlignmentOptions.Center);
        Stretch(toastText.rectTransform, new Vector2(45, 24), new Vector2(-45, -24));
        Fit(toastText, 18, 30);

        // Caixa de diálogo reserva (só se a cena não tiver o NpcContainer do #Canvas)
        RectTransform fd = Rect("DialogueFallback", transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(1500, 300));
        SetPixelSprite(AddImage(fd.gameObject, Color.white), toastFrame);
        fallbackName = Label("Name", fd, "", 36, TextAlignmentOptions.TopLeft);
        Stretch(fallbackName.rectTransform, new Vector2(50, 220), new Vector2(-50, -30));
        fallbackText = Label("Text", fd, "", 32, TextAlignmentOptions.TopLeft);
        Stretch(fallbackText.rectTransform, new Vector2(50, 40), new Vector2(-50, -90));
        Fit(fallbackText, 20, 32);
        fallbackDialogue = fd.gameObject;
        fallbackDialogue.SetActive(false);

        BuildWallet();

        // Tutorial de mecânica (moldura do toast_button), logo acima da barra de cinema de baixo:
        // o personagem fica visível no meio da tela fazendo a demonstração
        RectTransform tr = Rect("Tutorial", transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 145), new Vector2(1150, 300));
        SetPixelSprite(AddImage(tr.gameObject, Color.white), toastFrame);
        RectTransform keyRt = Rect("Key", tr, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(150, 10), new Vector2(150, 150));
        tutorialKey = AddImage(keyRt.gameObject, Color.white);
        tutorialKey.preserveAspect = true;
        tutorialKeyLabel = Label("KeyLabel", keyRt, "", 54, TextAlignmentOptions.Center);
        Stretch(tutorialKeyLabel.rectTransform, Vector2.zero, Vector2.zero);
        Fit(tutorialKeyLabel, 20, tutorialKeyLabel.fontSize); // nomes compridos (Triângulo, Quadrado) encolhem em vez de quebrar
        tutorialKeyLabel.enableWordWrapping = false;
        tutorialKeyLabel.color = Highlight;
        tutorialTitle = Label("Title", tr, "", 40, TextAlignmentOptions.TopLeft);
        tutorialTitle.color = Highlight;
        Stretch(tutorialTitle.rectTransform, new Vector2(270, 200), new Vector2(-50, -36));
        tutorialText = Label("Text", tr, "", 28, TextAlignmentOptions.TopLeft);
        Stretch(tutorialText.rectTransform, new Vector2(270, 50), new Vector2(-50, -100));
        Fit(tutorialText, 18, 28);
        tutorialHint = Label("Hint", tr, "", 20, TextAlignmentOptions.BottomRight);
        tutorialHint.color = new Color(1, 1, 1, 0.6f);
        Stretch(tutorialHint.rectTransform, new Vector2(50, 26), new Vector2(-46, -26));
        tutorialRoot = tr.gameObject;
        tutorialRoot.SetActive(false);

        // Tela final
        RectTransform er = Rect("Ending", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        AddImage(er.gameObject, Color.black);
        endingGroup = er.gameObject.AddComponent<CanvasGroup>();
        endingGroup.alpha = 0;
        endingGroup.blocksRaycasts = false;
        endingText = Label("Text", er, "", 40, TextAlignmentOptions.Center);
        Stretch(endingText.rectTransform, new Vector2(100, 100), new Vector2(-100, -100));
        er.gameObject.SetActive(false);

        // Fade (acima de tudo)
        RectTransform fr = Rect("Fade", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        AddImage(fr.gameObject, Color.black);
        fadeGroup = fr.gameObject.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0;
        fadeGroup.blocksRaycasts = false;

        GamepadSupport.OnDeviceChanged += () => { if (IsWalletOpen) RefreshWallet(); };
    }

    /// <summary>Carteira no mesmo estilo do painel de Opções da pausa.</summary>
    private void BuildWallet()
    {
        RectTransform root = Rect("Wallet", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        AddImage(root.gameObject, new Color(0, 0, 0, 0.55f));
        walletRoot = root.gameObject;

        // Mesmo sprite e tamanho do painel "Options" do #Canvas (1500 x 843,75)
        RectTransform panel = Rect("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 843.75f));
        Image panelImg = AddImage(panel.gameObject, Color.white);
        panelImg.sprite = Resources.Load<Sprite>("Sprites/Hud/PauseMenu_Opened");

        // A moldura do sprite ocupa 178x96 px centrada 3,5 px acima do meio -> área útil 1112 x 600
        const float cy = 22f;
        TextMeshProUGUI title = Label("Title", panel, "Carteira", 52, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, cy + 250), new Vector2(1000, 64));

        Sprite slotFrame = CropSprite("Sprites/Hud/HudItem", new Rect(3, 3, 25, 24), 4);
        const float slotW = 150f, slotH = 144f, gap = 22f;
        float width = WalletColumns * slotW + (WalletColumns - 1) * gap;
        for (int i = 0; i < KeyItems.Order.Length; i++)
        {
            int col = i % WalletColumns, row = i / WalletColumns;
            Vector2 pos = new Vector2(-width / 2f + slotW / 2f + col * (slotW + gap), cy + 135 - row * (slotH + gap));
            RectTransform s = Rect("Slot" + i, panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(slotW, slotH));
            Image frame = AddImage(s.gameObject, Color.white);
            SetPixelSprite(frame, slotFrame, 6f);
            walletSlots.Add(frame);

            RectTransform iconRt = Rect("Icon", s, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            iconRt.offsetMin = new Vector2(30, 30);
            iconRt.offsetMax = new Vector2(-30, -30);
            Image icon = AddImage(iconRt.gameObject, Color.white);
            icon.preserveAspect = true;
            walletIcons.Add(icon);
        }

        walletName = Label("Name", panel, "", 36, TextAlignmentOptions.Center);
        walletName.color = Highlight;
        Place(walletName.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, cy - 134), new Vector2(1000, 44));
        Fit(walletName, 24, 36);
        walletText = Label("Text", panel, "", 26, TextAlignmentOptions.Top);
        Place(walletText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, cy - 192), new Vector2(1000, 62));
        Fit(walletText, 16, 26);
        walletHint = Label("Hint", panel, "", 20, TextAlignmentOptions.Center);
        walletHint.color = new Color(1, 1, 1, 0.6f);
        Place(walletHint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, cy - 246), new Vector2(1000, 24));

        walletRoot.SetActive(false);
    }

    // =====================================================================
    // Helpers
    // =====================================================================
    private static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private static Image AddImage(GameObject go, Color color)
    {
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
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

    private static void Fit(TextMeshProUGUI t, float min, float max)
    {
        t.enableAutoSizing = true;
        t.fontSizeMin = min;
        t.fontSizeMax = max;
        t.overflowMode = TextOverflowModes.Ellipsis;
    }

    /// <summary>Recorta a moldura de um sprite do HUD com 9-slice (as bordas não esticam).</summary>
    private static Sprite CropSprite(string path, Rect rect, float border)
    {
        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex == null) return null;
        return Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(border, border, border, border));
    }

    /// <summary>Usa o sprite em 9-slice com o mesmo tamanho de pixel do Canvas original.</summary>
    private static void SetPixelSprite(Image img, Sprite sprite, float scale = PixelScale)
    {
        if (sprite == null) { img.color = new Color(0, 0, 0, 0.6f); return; }
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f / scale;
    }

    private void PlayUiSound(AudioClip clip, float volume = 0.8f)
    {
        if (clip != null && uiAudio != null) uiAudio.PlayOneShot(clip, volume);
    }

    // =====================================================================
    // Elementos do #Canvas da cena
    // =====================================================================
    private void FindSceneElements()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene == cachedScene && (sceneQuests != null || sceneNpcContainer != null)) return;
        cachedScene = scene;
        sceneQuests = sceneHudItems = sceneUltimateSlot = sceneNpcContainer = null;
        sceneUltimateIcon = sceneUltimateCooldown = null;
        sceneQuestText = sceneCoffeeAmount = sceneNpcName = sceneNpcText = null;
        sceneCoffeeIcon = null;
        for (int i = 0; i < sceneOrbs.Length; i++) sceneOrbs[i] = null;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Quests":
                        sceneQuests = t.gameObject;
                        sceneQuestText = t.GetComponentInChildren<TMP_Text>(true);
                        break;
                    case "HudItems":
                        sceneHudItems = t.gameObject;
                        sceneCoffeeAmount = t.GetComponentInChildren<TMP_Text>(true);
                        Transform icon = t.Find("Item1/Image");
                        if (icon != null) sceneCoffeeIcon = icon.GetComponent<Image>();
                        break;
                    case "ultimate_slot":
                        sceneUltimateSlot = t.gameObject;
                        SetupUltimateSlot(t);
                        break;
                    case "sphere":
                    case "sphere (1)":
                    case "sphere (2)":
                    case "sphere (3)":
                    case "sphere (4)":
                        int index = t.name == "sphere" ? 0 : t.name[8] - '0';
                        sceneOrbs[index] = t.GetComponent<Image>();
                        if (sceneOrbs[index] != null && orbSprite == null) orbSprite = sceneOrbs[index].sprite;
                        break;
                    case "NpcContainer":
                        sceneNpcContainer = t.gameObject;
                        Transform n = t.Find("Name");
                        Transform x = t.Find("NpcText");
                        if (n != null) sceneNpcName = n.GetComponent<TMP_Text>();
                        if (x != null) sceneNpcText = x.GetComponent<TMP_Text>();
                        break;
                }
            }
        }

        if (sceneQuestText != null && !sceneQuestText.enableAutoSizing)
        {
            // Objetivos são mais longos que o texto original: reduz a fonte se precisar
            sceneQuestText.fontSizeMax = sceneQuestText.fontSize;
            sceneQuestText.fontSizeMin = Mathf.Min(18f, sceneQuestText.fontSize);
            sceneQuestText.enableAutoSizing = true;
        }
    }

    /// <summary>
    /// O slot vinha com o ícone da onda (ultimates_0), de um poder que ainda não existe.
    /// A bola de fogo usa o foguinho (ultimates_1) e ganha um preenchimento de cooldown.
    /// </summary>
    private void SetupUltimateSlot(Transform slot)
    {
        sceneUltimateIcon = slot.GetComponent<Image>();
        if (fireIcon == null)
            foreach (Sprite sp in Resources.LoadAll<Sprite>("Sprites/Hud/hud_ultimates"))
                if (sp.name == "ultimates_1") fireIcon = sp;
        if (sceneUltimateIcon != null && fireIcon != null) sceneUltimateIcon.sprite = fireIcon;

        Transform existing = slot.Find("Cooldown");
        if (existing != null) { sceneUltimateCooldown = existing.GetComponent<Image>(); return; }
        RectTransform cd = Rect("Cooldown", slot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        sceneUltimateCooldown = AddImage(cd.gameObject, new Color(0f, 0f, 0f, 0.65f));
        sceneUltimateCooldown.sprite = fireIcon;      // escurece só o desenho do ícone
        sceneUltimateCooldown.preserveAspect = sceneUltimateIcon != null && sceneUltimateIcon.preserveAspect;
        sceneUltimateCooldown.type = Image.Type.Filled;
        sceneUltimateCooldown.fillMethod = Image.FillMethod.Radial360;
        sceneUltimateCooldown.fillOrigin = (int)Image.Origin360.Top;
        sceneUltimateCooldown.fillClockwise = false;
        sceneUltimateCooldown.fillAmount = 0f;
    }

    // =====================================================================
    // Objetivo, café, bola de fogo
    // =====================================================================
    public void SetObjectiveVisible(bool visible)
    {
        objectiveVisible = visible;
        cachedScene = default;
        RefreshObjective();
    }

    public void RefreshObjective()
    {
        if (!objectiveVisible) return;
        FindSceneElements();
        if (sceneQuestText != null) sceneQuestText.text = GameProgress.CurrentObjective();
    }

    private void UpdateSceneHud()
    {
        if (!objectiveVisible) return;
        FindSceneElements();
        ProgressData d = GameProgress.Data;
        bool cutscene = letterTop.sizeDelta.y > 1f;

        if (sceneQuests != null && sceneQuests.activeSelf == cutscene) sceneQuests.SetActive(!cutscene);

        if (sceneHudItems != null)
        {
            // O slot do item fica sempre no HUD; o café (ícone e cargas) só aparece depois de ganho
            bool show = !cutscene;
            if (sceneHudItems.activeSelf != show) sceneHudItems.SetActive(show);
            if (sceneCoffeeIcon != null && sceneCoffeeIcon.enabled != d.hasCoffee) sceneCoffeeIcon.enabled = d.hasCoffee;
            if (sceneCoffeeAmount != null && sceneCoffeeAmount.enabled != d.hasCoffee) sceneCoffeeAmount.enabled = d.hasCoffee;
            if (show && d.hasCoffee)
            {
                if (sceneCoffeeAmount != null) sceneCoffeeAmount.text = d.coffeeCharges.ToString();
                if (sceneCoffeeIcon != null)
                {
                    sceneCoffeeIcon.color = d.coffeeCharges > 0 ? Color.white : new Color(0.4f, 0.4f, 0.4f);
                    coffeePulse = Mathf.Max(0, coffeePulse - Time.unscaledDeltaTime * 3f);
                    sceneCoffeeIcon.transform.localScale = Vector3.one * 1.3f * (1f + coffeePulse * 0.2f);
                }
            }
        }

        // Orbes azuis: só aparecem os que o player tem (até 3); os gastos ficam apagados
        for (int i = 0; i < sceneOrbs.Length; i++)
        {
            Image orb = sceneOrbs[i];
            if (orb == null) continue;
            bool show = i < d.orbsOwned && !cutscene;
            if (orb.gameObject.activeSelf != show) orb.gameObject.SetActive(show);
            if (show) orb.color = i < d.orbCharges ? Color.white : new Color(0.25f, 0.25f, 0.35f, 0.85f);
        }

        if (sceneUltimateSlot != null)
        {
            bool show = d.hasAmulet && !cutscene;
            if (sceneUltimateSlot.activeSelf != show) sceneUltimateSlot.SetActive(show);
            if (show && sceneUltimateCooldown != null)
            {
                float remaining = PlayerUltimate.CooldownRemaining;
                sceneUltimateCooldown.fillAmount = remaining / PlayerUltimate.CooldownDuration;
                if (sceneUltimateIcon != null)
                    sceneUltimateIcon.color = remaining > 0f ? new Color(0.55f, 0.55f, 0.55f) : Color.white;
            }
        }
    }

    /// <summary>Faz o ícone do café pulsar (ao beber / ao recarregar).</summary>
    public void PulseCoffee() => coffeePulse = 1f;

    // =====================================================================
    // Diálogo das quests (na caixa NpcContainer da cena)
    // =====================================================================
    /// <summary>Mostra falas em sequência; o player fica parado até o fim.</summary>
    public void ShowDialogue(string speaker, List<string> lines, System.Action onFinished = null)
    {
        if (lines == null || lines.Count == 0) { onFinished?.Invoke(); return; }

        dialogueLines = lines;
        dialogueIndex = 0;
        dialogueFinished = onFinished;
        dialogueOpenedFrame = Time.frameCount;
        dialogueOpen = true;

        FindSceneElements();
        ShowLine(speaker, lines[0]);

        dialoguePlayerInput = FindPlayerInput();
        if (dialoguePlayerInput != null) dialoguePlayerInput.DisablePlayerAction();
    }

    /// <summary>Com as barras de cinema, a caixa de diálogo sobe para não ficar cortada.</summary>
    private void LiftAboveLetterbox(RectTransform box)
    {
        if (box == null || letterboxTarget <= 0f || liftedBox == box) return;
        RestoreLift();
        liftedBox = box;
        liftedFrom = box.anchoredPosition;
        box.anchoredPosition = liftedFrom + new Vector2(0, letterboxTarget * 0.7f); // o suficiente para sair de cima da barra
    }

    private void RestoreLift()
    {
        if (liftedBox != null) liftedBox.anchoredPosition = liftedFrom;
        liftedBox = null;
    }

    private void ShowLine(string speaker, string line)
    {
        if (sceneNpcContainer != null && sceneNpcText != null)
        {
            sceneNpcContainer.SetActive(true);
            LiftAboveLetterbox(sceneNpcContainer.transform as RectTransform);
            if (sceneNpcName != null && speaker != null) sceneNpcName.text = speaker;
            sceneNpcText.gameObject.SetActive(true);
            sceneNpcText.text = line;
            fallbackDialogue.SetActive(false);
        }
        else
        {
            fallbackDialogue.SetActive(true);
            LiftAboveLetterbox(fallbackDialogue.transform as RectTransform);
            if (speaker != null) fallbackName.text = speaker;
            fallbackText.text = line;
        }
    }

    private void UpdateDialogue()
    {
        if (!dialogueOpen || Time.frameCount == dialogueOpenedFrame) return;
        if (!AdvancePressed()) return;

        dialogueIndex++;
        if (dialogueIndex < dialogueLines.Count)
        {
            ShowLine(null, dialogueLines[dialogueIndex]);
            return;
        }

        CloseDialogue();
        System.Action done = dialogueFinished;
        dialogueFinished = null;
        done?.Invoke();
    }

    public void CancelDialogue()
    {
        if (dialogueOpen) CloseDialogue();
        dialogueFinished = null;
    }

    private void CloseDialogue()
    {
        dialogueOpen = false;
        RestoreLift();
        if (sceneNpcText != null) sceneNpcText.gameObject.SetActive(false);
        if (sceneNpcContainer != null) sceneNpcContainer.SetActive(false);
        fallbackDialogue.SetActive(false);
        if (dialoguePlayerInput != null) dialoguePlayerInput.EnablePlayerAction();
        dialoguePlayerInput = null;
    }

    // =====================================================================
    // Tutorial de mecânica
    // =====================================================================
    public void ShowTutorial(Sprite keyIcon, string keyLabel, string title, string text)
    {
        tutorialKey.sprite = keyIcon;
        tutorialKey.enabled = keyIcon != null;
        tutorialKeyLabel.text = keyIcon == null ? keyLabel : "";
        tutorialTitle.text = title;
        tutorialText.text = text;
        tutorialHint.text = $"[{GamepadSupport.ContinueKey}]  continuar";
        toastGroup.alpha = 0;
        tutorialRoot.SetActive(true);
    }

    public void HideTutorial() => tutorialRoot.SetActive(false);

    public bool IsTutorialOpen => tutorialRoot != null && tutorialRoot.activeSelf;

    /// <summary>Confirmação (E / Espaço / Enter / clique / A / X) neste frame.</summary>
    public static bool ConfirmPressedThisFrame() => AdvancePressed();

    // =====================================================================
    // Aviso rápido
    // =====================================================================
    public void ShowMessage(string message, float duration = 3.5f)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(message, duration));
    }

    private IEnumerator ToastRoutine(string message, float duration)
    {
        toastText.text = message;
        for (float t = 0; t < 0.2f; t += Time.unscaledDeltaTime)
        {
            toastGroup.alpha = t / 0.2f;
            yield return null;
        }
        toastGroup.alpha = 1;
        yield return new WaitForSecondsRealtime(duration);
        for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            toastGroup.alpha = 1 - t / 0.4f;
            yield return null;
        }
        toastGroup.alpha = 0;
        toastRoutine = null;
    }

    // =====================================================================
    // Chefe
    // =====================================================================
    public void ShowBossBar(string name)
    {
        bossName.text = name;
        SetBossHealth(1f);
        bossRoot.SetActive(true);
    }

    public void SetBossHealth(float normalized)
    {
        // O preenchimento da Image é relativo à parte opaca do sprite (Unity desconta as margens
        // transparentes), então a fração entra direta. Compensar a margem deixava a barra em ~81% cheia.
        bossFill.fillAmount = Mathf.Clamp01(normalized);
    }

    public void HideBossBar() => bossRoot.SetActive(false);

    // =====================================================================
    // Fade / cinema / final
    // =====================================================================
    public IEnumerator FadeTo(float target, float duration)
    {
        float start = fadeGroup.alpha;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            fadeGroup.alpha = Mathf.Lerp(start, target, t / duration);
            yield return null;
        }
        fadeGroup.alpha = target;
    }

    /// <summary>Barras pretas em cima e embaixo (cutscene).</summary>
    public void SetLetterbox(bool on)
    {
        if (letterboxRoutine != null) StopCoroutine(letterboxRoutine);
        letterboxTarget = on ? 160f : 0f;
        letterboxRoutine = StartCoroutine(LetterboxRoutine(letterboxTarget));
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

    /// <summary>Volta ao menu: fecha tudo.</summary>
    public void HideAll()
    {
        CancelDialogue();
        HideBossBar();
        SetObjectiveVisible(false);
        SetLetterbox(false);
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = null;
        toastGroup.alpha = 0;
        endingGroup.alpha = 0;
        endingGroup.gameObject.SetActive(false);
        if (walletRoot != null) walletRoot.SetActive(false);
        if (tutorialRoot != null) tutorialRoot.SetActive(false);
        fadeGroup.alpha = 0f;
        walletPlayerInput = null;
        Time.timeScale = 1f;
    }

    // =====================================================================
    // Carteira
    // =====================================================================
    private void UpdateWallet()
    {
        if (!IsWalletOpen)
        {
            if (WalletTogglePressed() && CanOpenWallet()) OpenWallet();
            return;
        }

        if (WalletTogglePressed() || CancelPressed()) { CloseWallet(); return; }

        Vector2 nav = NavInput();
        navCooldown -= Time.unscaledDeltaTime;
        if (nav != Vector2.zero && navCooldown <= 0f)
        {
            int col = walletIndex % WalletColumns, row = walletIndex / WalletColumns;
            int rows = Mathf.CeilToInt(KeyItems.Order.Length / (float)WalletColumns);
            if (nav.x > 0) col = (col + 1) % WalletColumns;
            if (nav.x < 0) col = (col - 1 + WalletColumns) % WalletColumns;
            if (nav.y > 0) row = (row - 1 + rows) % rows;
            if (nav.y < 0) row = (row + 1) % rows;
            walletIndex = Mathf.Clamp(row * WalletColumns + col, 0, KeyItems.Order.Length - 1);
            navCooldown = 0.18f;
            RefreshWallet();
            ProgressionAssets assets = ProgressionAssets.Instance;
            if (assets != null) PlayUiSound(assets.uiMoveSound, 0.4f);
        }
        else if (nav == Vector2.zero) navCooldown = 0f;
    }

    private bool CanOpenWallet()
    {
        if (!objectiveVisible) return false;          // menus / loading
        if (dialogueOpen || IsTutorialOpen || ItemCutscene.IsPlaying) return false;
        if (Time.timeScale == 0f) return false;       // pausa
        if (letterTop.sizeDelta.y > 1f) return false; // cutscene
        return true;
    }

    /// <summary>Abre a Carteira (também usado pelo teste automatizado).</summary>
    public void OpenWallet()
    {
        walletPrevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        walletPlayerInput = FindPlayerInput();
        if (walletPlayerInput != null) walletPlayerInput.DisablePlayerAction();
        walletRoot.SetActive(true);
        toastGroup.alpha = 0; // o aviso aparecia através do painel
        RefreshWallet();
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets != null) PlayUiSound(assets.walletOpenSound, 0.6f);
    }

    public void CloseWallet()
    {
        walletRoot.SetActive(false);
        Time.timeScale = walletPrevTimeScale == 0f ? 1f : walletPrevTimeScale;
        if (walletPlayerInput != null) walletPlayerInput.EnablePlayerAction();
        walletPlayerInput = null;
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets != null) PlayUiSound(assets.walletCloseSound, 0.6f);
    }

    private void RefreshWallet()
    {
        for (int i = 0; i < KeyItems.Order.Length; i++)
        {
            KeyItem item = KeyItems.Order[i];
            bool has = KeyItems.Has(item);
            bool delivered = KeyItems.WasDelivered(item);
            walletIcons[i].sprite = KeyItems.GetSprite(item);
            walletIcons[i].enabled = walletIcons[i].sprite != null;
            // Ainda não obtido: silhueta escura (posição fixa, como no inventário do TCC)
            walletIcons[i].color = has ? Color.white : delivered ? new Color(1, 1, 1, 0.35f) : new Color(0, 0, 0, 0.8f);
            walletSlots[i].color = i == walletIndex ? Highlight : Color.white;
        }

        KeyItem sel = KeyItems.Order[walletIndex];
        KeyItems.Info info = KeyItems.Get(sel);
        if (KeyItems.Has(sel))
        {
            walletName.text = info.name;
            string extra = sel == KeyItem.Coffee ? $"  (cargas: {GameProgress.Data.coffeeCharges}/{GameProgress.CoffeeMaxCharges})" : "";
            walletText.text = info.description + "\n<color=#9fe39f>" + info.effect + extra + "</color>";
        }
        else if (KeyItems.WasDelivered(sel))
        {
            walletName.text = info.name;
            walletText.text = "Entregue para a Laura.";
        }
        else
        {
            walletName.text = "???";
            walletText.text = "<color=#aaaaaa>" + info.whereHint + "</color>";
        }

        walletHint.text = GamepadSupport.UsingGamepad
            ? $"D-pad: navegar     {GamepadSupport.East} / {GamepadSupport.SelectButton}: fechar"
            : "Setas / WASD: navegar     Tab / I / Esc: fechar";
    }

    // =====================================================================
    // Loop e entrada
    // =====================================================================
    private void Update()
    {
        UpdateDialogue();
        UpdateWallet();
        UpdateSceneHud();
    }

    private static PlayerInputReader FindPlayerInput()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        return life != null ? life.input : null;
    }

    private static bool AdvancePressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame))
            return true;
        Mouse m = Mouse.current;
        if (m != null && m.leftButton.wasPressedThisFrame) return true;
        Gamepad g = Gamepad.current;
        return g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame);
    }

    private static bool CancelPressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame) return true;
        Gamepad g = Gamepad.current;
        return g != null && g.buttonEast.wasPressedThisFrame;
    }

    private static bool WalletTogglePressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && (k.tabKey.wasPressedThisFrame || k.iKey.wasPressedThisFrame)) return true;
        Gamepad g = Gamepad.current;
        return g != null && g.selectButton.wasPressedThisFrame;
    }

    private static Vector2 NavInput()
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
        return new Vector2(Mathf.Clamp(v.x, -1, 1), Mathf.Clamp(v.y, -1, 1));
    }
}
