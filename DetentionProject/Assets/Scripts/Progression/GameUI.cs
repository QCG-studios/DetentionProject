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
///  - Quests/Text (TMP)           -> escondido (o painel de missões do GameUI fica no lugar)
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
    private RectTransform questPanel;
    private CanvasGroup questGroup;
    private RectTransform questIcon;
    private TextMeshProUGUI questMain, questSide;
    private string lastObjective;
    private float questPulse;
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
    private RectTransform toastBox;
    private Coroutine toastRoutine;
    private readonly List<(string text, float duration, string tag)> toastQueue = new List<(string, float, string)>();
    private string toastShown, toastTag;
    private float toastHold, toastElapsed;

    // chefe
    private GameObject bossRoot;
    private Image bossFill;
    private Image bossTrail;
    private float bossTarget = 1f, bossTrailHold;
    private bool bossFilling;
    private TextMeshProUGUI bossName;
    private CanvasGroup bannerGroup;
    private TextMeshProUGUI bannerTitle, bannerText;
    private Coroutine bannerRoutine;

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
    private TextMeshProUGUI walletPage, walletTitle, walletStats;
    private int walletTab;
    private static readonly string[] WalletTabs = { "Itens", "Missões", "Controles" };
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
    public static bool IsAnyModalOpen => instance != null && (instance.IsWalletOpen || instance.IsDialogueOpen || instance.IsTutorialOpen || ItemCutscene.IsPlaying || DirectorIntro.IsPlaying || NPCDialogue.AnyInConversation);
    /// <summary>Barras de cinema na tela.</summary>
    public static bool LetterboxOn => instance != null && instance.letterboxTarget > 0f;
    /// <summary>Alguma coisa está segurando os controles do player (conversa, cutscene, descanso, pausa, troca de cena).</summary>
    public static bool ControlsHeld => IsAnyModalOpen || LetterboxOn || Cafeteria.IsResting || Loader.IsLoading || Time.timeScale == 0f;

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
        if (ProgressionAssets.Instance != null) uiAudio.outputAudioMixerGroup = ProgressionAssets.Instance.sfxMixerGroup;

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
        RectTransform trailRt = Rect("Rastro", bossRoot.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bossTrail = AddImage(trailRt.gameObject, new Color(1f, 0.85f, 0.6f, 0.9f));
        bossTrail.sprite = Resources.Load<Sprite>("Sprites/Hud/BossLifeBar");
        bossTrail.type = Image.Type.Filled;
        bossTrail.fillMethod = Image.FillMethod.Horizontal;
        bossTrail.fillOrigin = 0;
        RectTransform fillRt = Rect("Life", bossRoot.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        bossFill = AddImage(fillRt.gameObject, Color.white);
        bossFill.sprite = Resources.Load<Sprite>("Sprites/Hud/BossLifeBar");
        bossFill.type = Image.Type.Filled;
        bossFill.fillMethod = Image.FillMethod.Horizontal;
        bossFill.fillOrigin = 0;
        bossName = Label("Name", bossRoot.transform, "", 34, TextAlignmentOptions.Bottom);
        Place(bossName.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(1100, 60)); // acima da barra (96..136)
        bossRoot.SetActive(false);

        BuildQuestPanel();
        BuildBanner();

        // Aviso rápido (moldura do toast_button), embaixo: não cobre o chefe nem o objetivo
        // (sobe quando a barra do chefe está na tela e espera as conversas acabarem)
        RectTransform toastRt = Rect("Toast", transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, ToastLow), new Vector2(1150, 150));
        toastBox = toastRt;
        AddImage(Rect("Fundo", toastRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24, -24)).gameObject, new Color(0.03f, 0.02f, 0.06f, 0.72f));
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
        const float slotW = 138f, slotH = 132f, gap = 16f;
        float width = WalletColumns * slotW + (WalletColumns - 1) * gap;
        for (int i = 0; i < KeyItems.Order.Length; i++)
        {
            int col = i % WalletColumns, row = i / WalletColumns;
            Vector2 pos = new Vector2(-width / 2f + slotW / 2f + col * (slotW + gap), cy + 118 - row * (slotH + gap));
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

        // Páginas: itens, missões e controles
        walletPage = Label("Pagina", panel, "", 30, TextAlignmentOptions.TopLeft);
        Place(walletPage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, cy - 10), new Vector2(980, 400));
        Fit(walletPage, 18, 30);
        walletTitle = title;
        walletStats = Label("Atributos", panel, "", 22, TextAlignmentOptions.Center);
        walletStats.color = new Color(0.78f, 0.84f, 0.95f);
        Place(walletStats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, cy + 204), new Vector2(1000, 30));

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

        DarkenDialogueBox();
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
        string objective = GameProgress.CurrentObjective();
        if (objective != lastObjective)
        {
            if (!string.IsNullOrEmpty(lastObjective)) { questPulse = 1f; GameAudio.Objective(); }
            lastObjective = objective;
        }
        LayoutQuestPanel(objective, GameProgress.SideInfo());
    }

    private void UpdateSceneHud()
    {
        if (!objectiveVisible) return;
        FindSceneElements();
        ProgressData d = GameProgress.Data;
        bool cutscene = letterTop.sizeDelta.y > 1f;

        if (sceneQuests != null && sceneQuests.activeSelf) sceneQuests.SetActive(false); // o painel do GameUI fica no lugar
        UpdateQuestPanel(cutscene);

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

    private string dialogueSpeaker = "";

    private void ShowLine(string speaker, string line)
    {
        if (speaker != null) dialogueSpeaker = speaker;
        if (sceneNpcContainer != null && sceneNpcText != null)
        {
            sceneNpcContainer.SetActive(true);
            LiftAboveLetterbox(sceneNpcContainer.transform as RectTransform);
            if (sceneNpcName != null && speaker != null) sceneNpcName.text = speaker;
            sceneNpcText.gameObject.SetActive(true);
            Typewriter.Play(sceneNpcText, line, speaker ?? dialogueSpeaker);
            fallbackDialogue.SetActive(false);
        }
        else
        {
            fallbackDialogue.SetActive(true);
            LiftAboveLetterbox(fallbackDialogue.transform as RectTransform);
            if (speaker != null) fallbackName.text = speaker;
            Typewriter.Play(fallbackText, line, speaker ?? dialogueSpeaker);
        }
    }

    private void UpdateDialogue()
    {
        if (!dialogueOpen || Time.frameCount == dialogueOpenedFrame) return;
        if (!AdvancePressed()) return;
        // Primeiro completa a fala que está sendo escrita; depois avança
        if (Typewriter.Finish(sceneNpcContainer != null && sceneNpcText != null ? sceneNpcText : fallbackText)) return;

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
        tutorialRoot.SetActive(true);
    }

    public void HideTutorial() => tutorialRoot.SetActive(false);

    public bool IsTutorialOpen => tutorialRoot != null && tutorialRoot.activeSelf;

    /// <summary>Confirmação (E / Espaço / Enter / clique / A / X) neste frame.</summary>
    public static bool ConfirmPressedThisFrame() => AdvancePressed();

    // =====================================================================
    // Aviso rápido
    // =====================================================================
    private const float ToastLow = 70f, ToastAboveBoss = 235f;

    /// <summary>
    /// Mostra um aviso. Avisos seguidos entram numa fila curta (um não apaga o outro); com a mesma
    /// etiqueta ("tag"), o novo troca o texto do anterior (contadores).
    /// </summary>
    public void ShowMessage(string message, float duration = 3.5f, string tag = null)
    {
        if (toastRoutine != null && (message == toastShown || (tag != null && tag == toastTag)))
        {
            toastShown = toastText.text = message;
            toastHold = toastElapsed + duration;
            return;
        }
        for (int i = 0; i < toastQueue.Count; i++)
            if (toastQueue[i].text == message || (tag != null && toastQueue[i].tag == tag))
            {
                toastQueue[i] = (message, duration, tag);
                return;
            }
        toastQueue.Add((message, duration, tag));
        if (toastRoutine == null) toastRoutine = StartCoroutine(ToastRoutine());
    }

    private bool ToastBlocked => dialogueOpen || IsTutorialOpen || IsWalletOpen || NPCDialogue.AnyInConversation;

    private IEnumerator ToastRoutine()
    {
        while (toastQueue.Count > 0)
        {
            while (ToastBlocked) yield return null; // a caixa de diálogo ocupa o mesmo lugar
            var (text, duration, tag) = toastQueue[0];
            toastQueue.RemoveAt(0);
            toastShown = toastText.text = text;
            toastTag = tag;
            toastHold = duration;
            toastElapsed = 0f;
            toastBox.anchoredPosition = new Vector2(0, bossRoot.activeSelf ? ToastAboveBoss : ToastLow);
            for (float t = 0; t < 0.2f; t += Time.unscaledDeltaTime)
            {
                toastGroup.alpha = t / 0.2f;
                toastBox.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, t / 0.2f);
                yield return null;
            }
            toastGroup.alpha = 1;
            toastBox.localScale = Vector3.one;
            while (toastElapsed < toastHold)
            {
                // Com outro aviso esperando, este fica só o bastante para ser lido
                if (toastQueue.Count > 0 && toastElapsed > Mathf.Min(toastHold, 1.6f)) break;
                if (ToastBlocked) break;
                toastElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                toastGroup.alpha = 1 - t / 0.3f;
                yield return null;
            }
            toastGroup.alpha = 0;
        }
        toastShown = toastTag = null;
        toastRoutine = null;
    }

    // =====================================================================
    // Chefe
    // =====================================================================
    public void ShowBossBar(string name)
    {
        bossName.text = name;
        bossTarget = 1f;
        bossFill.fillAmount = bossTrail.fillAmount = 0f; // a barra enche na entrada
        bossFilling = true;
        bossRoot.SetActive(true);
    }

    public void SetBossHealth(float normalized)
    {
        // O preenchimento da Image é relativo à parte opaca do sprite (Unity desconta as margens
        // transparentes), então a fração entra direta. Compensar a margem deixava a barra em ~81% cheia.
        bossFilling = false;
        bossTarget = Mathf.Clamp01(normalized);
        bossFill.fillAmount = bossTarget;
        bossTrailHold = 0.35f; // o rastro claro espera um instante e desce atrás
    }

    private void UpdateBossBar()
    {
        if (!bossRoot.activeSelf) return;
        float dt = Time.unscaledDeltaTime;
        if (bossFilling)
        {
            bossFill.fillAmount = bossTrail.fillAmount = Mathf.MoveTowards(bossFill.fillAmount, bossTarget, dt / 0.9f);
            if (bossFill.fillAmount >= bossTarget) bossFilling = false;
            return;
        }
        if (bossTrail.fillAmount < bossTarget) bossTrail.fillAmount = bossTarget;
        if (bossTrailHold > 0f) bossTrailHold -= dt;
        else bossTrail.fillAmount = Mathf.MoveTowards(bossTrail.fillAmount, bossTarget, dt * 0.45f);
    }

    /// <summary>Faixa larga na parte de baixo da tela, sem cobrir o chefe (chegada, fúria e queda de um chefe).</summary>
    public void ShowBanner(string title, string subtitle, float duration = 2f)
    {
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(BannerRoutine(title, subtitle, duration));
    }

    private IEnumerator BannerRoutine(string title, string subtitle, float duration)
    {
        bannerTitle.text = title;
        bannerText.text = subtitle;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            bannerGroup.alpha = Mathf.Clamp01(Mathf.Min(t / 0.25f, (duration - t) / 0.5f));
            bannerTitle.characterSpacing = Mathf.Lerp(-4f, 14f, 1f - Mathf.Pow(1f - t / duration, 3f));
            yield return null;
        }
        bannerGroup.alpha = 0f;
        bannerRoutine = null;
    }

    private void BuildBanner()
    {
        RectTransform r = Rect("Faixa", transform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -215), new Vector2(0, 190));
        AddImage(r.gameObject, new Color(0.02f, 0.01f, 0.04f, 0.62f));
        bannerGroup = r.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;
        bannerTitle = Label("Titulo", r, "", 76, TextAlignmentOptions.Center);
        bannerTitle.color = Highlight;
        bannerTitle.enableWordWrapping = false;
        Place(bannerTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(1700, 100));
        bannerText = Label("Texto", r, "", 32, TextAlignmentOptions.Center);
        Place(bannerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -52), new Vector2(1700, 50));
    }

    // =====================================================================
    // Painel de missões (canto superior direito)
    // =====================================================================
    private const float QuestWidth = 590f;

    private void BuildQuestPanel()
    {
        questPanel = Rect("Missoes", transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -28), new Vector2(QuestWidth, 90));
        AddImage(questPanel.gameObject, new Color(0.03f, 0.02f, 0.06f, 0.58f));
        questGroup = questPanel.gameObject.AddComponent<CanvasGroup>();
        questGroup.alpha = 0f;
        questGroup.blocksRaycasts = false;
        questIcon = Rect("Icone", questPanel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(42, -42), new Vector2(50, 50));
        Image icon = AddImage(questIcon.gameObject, Color.white);
        icon.sprite = Resources.Load<Sprite>("Sprites/Hud/QuestIcon");
        icon.preserveAspect = true;
        questMain = Label("Objetivo", questPanel, "", 27, TextAlignmentOptions.TopLeft);
        questSide = Label("Extras", questPanel, "", 21, TextAlignmentOptions.TopLeft);
        questSide.color = new Color(0.78f, 0.84f, 0.95f);
    }

    private void LayoutQuestPanel(string objective, string side)
    {
        const float left = 82f, pad = 18f, textWidth = QuestWidth - left - 22f;
        questMain.text = objective;
        questSide.text = side;
        bool hasSide = !string.IsNullOrEmpty(side);
        float main = string.IsNullOrEmpty(objective) ? 0f : questMain.GetPreferredValues(objective, textWidth, 0f).y;
        float extra = hasSide ? questSide.GetPreferredValues(side, textWidth, 0f).y : 0f;
        RectTransform m = questMain.rectTransform, s = questSide.rectTransform;
        m.anchorMin = m.anchorMax = m.pivot = s.anchorMin = s.anchorMax = s.pivot = new Vector2(0, 1);
        m.anchoredPosition = new Vector2(left, -pad);
        m.sizeDelta = new Vector2(textWidth, main);
        s.anchoredPosition = new Vector2(left, -pad - main - (main > 0f ? 10f : 0f));
        s.sizeDelta = new Vector2(textWidth, extra);
        questPanel.sizeDelta = new Vector2(QuestWidth, Mathf.Max(84f, pad * 2f + main + (hasSide ? extra + 10f : 0f)));
        questPanel.gameObject.SetActive(main + extra > 0f);
    }

    private void UpdateQuestPanel(bool hidden)
    {
        float dt = Time.unscaledDeltaTime;
        bool show = objectiveVisible && !hidden && !IsWalletOpen && Time.timeScale != 0f;
        questGroup.alpha = Mathf.MoveTowards(questGroup.alpha, show ? 1f : 0f, dt * 5f);
        questPulse = Mathf.Max(0f, questPulse - dt * 0.9f);
        // Objetivo novo: o painel dá um pulo e o texto brilha
        float pop = questPulse > 0f ? Mathf.Sin(questPulse * Mathf.PI) : 0f;
        questPanel.localScale = Vector3.one * (1f + pop * 0.06f);
        questIcon.localScale = Vector3.one * (1f + pop * 0.5f);
        questMain.color = Color.Lerp(Color.white, Highlight, questPulse);
    }

    /// <summary>Fundo mais escuro atrás do texto das conversas (a moldura da cena é quase transparente).</summary>
    private void DarkenDialogueBox()
    {
        if (sceneNpcContainer == null) return;
        Transform canvas = sceneNpcContainer.transform.parent;
        Transform playerBox = canvas != null ? canvas.Find("PlayerContainer") : null;
        foreach (Transform box in new[] { sceneNpcContainer.transform, playerBox })
        {
            if (box == null || box.Find("Escuro") != null) continue;
            // A caixa visível é só a parte opaca do sprite (o quadro dele tem muita margem transparente)
            Image frame = box.GetComponent<Image>();
            if (frame == null || frame.sprite == null) continue;
            Vector4 pad = UnityEngine.Sprites.DataUtility.GetPadding(frame.sprite);
            Vector2 size = frame.sprite.rect.size;
            const float border = 3f; // espessura da moldura, em pixels do sprite
            Vector2 min = new Vector2((pad.x + border) / size.x, (pad.y + border) / size.y);
            Vector2 max = new Vector2(1f - (pad.z + border) / size.x, 1f - (pad.w + border) / size.y);
            RectTransform back = Rect("Escuro", box, min, max, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddImage(back.gameObject, new Color(0.03f, 0.02f, 0.06f, 0.6f));
            back.SetAsFirstSibling();
        }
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
        toastQueue.Clear();
        toastShown = toastTag = null;
        toastGroup.alpha = 0;
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = null;
        bannerGroup.alpha = 0;
        questGroup.alpha = 0;
        lastObjective = null;
        endingGroup.alpha = 0;
        endingGroup.gameObject.SetActive(false);
        if (walletRoot != null) walletRoot.SetActive(false);
        if (tutorialRoot != null) tutorialRoot.SetActive(false);
        if (!Loader.IsLoading) fadeGroup.alpha = 0f; // a troca de cena clareia a tela sozinha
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

        int turn = PageInput();
        if (turn != 0)
        {
            walletTab = (walletTab + turn + WalletTabs.Length) % WalletTabs.Length;
            RefreshWallet();
            if (ProgressionAssets.Instance != null) PlayUiSound(ProgressionAssets.Instance.uiMoveSound, 0.4f);
        }

        Vector2 nav = walletTab == 0 ? NavInput() : Vector2.zero;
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
        if (dialogueOpen || IsTutorialOpen || ItemCutscene.IsPlaying || NPCDialogue.AnyInConversation || Loader.IsLoading) return false;
        if (Time.timeScale < 0.99f) return false;     // pausa, câmera lenta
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

    private static int PageInput()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.qKey.wasPressedThisFrame) return -1;
        if (k != null && k.eKey.wasPressedThisFrame) return 1;
        Gamepad g = Gamepad.current;
        if (g != null && g.leftShoulder.wasPressedThisFrame) return -1;
        if (g != null && g.rightShoulder.wasPressedThisFrame) return 1;
        return 0;
    }

    private void RefreshWalletTabs()
    {
        string tabs = "";
        for (int i = 0; i < WalletTabs.Length; i++)
            tabs += (i > 0 ? "     " : "") + (i == walletTab ? $"<color=#FFD95A>{WalletTabs[i]}</color>" : $"<color=#ffffff88>{WalletTabs[i]}</color>");
        walletTitle.text = tabs;
        bool items = walletTab == 0;
        foreach (Image s in walletSlots) s.gameObject.SetActive(items);
        walletName.gameObject.SetActive(items);
        walletText.gameObject.SetActive(items);
        walletStats.gameObject.SetActive(items);
        walletPage.gameObject.SetActive(!items);

        ProgressData d = GameProgress.Data;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        PlayerStamina stamina = player != null ? player.GetComponent<PlayerStamina>() : null;
        string stats = $"Dano da espada: {Sword.BaseDamage}";
        if (life != null) stats = $"Vida: {life.CurrentHealth}/{life.MaxHealth}     " + stats;
        if (stamina != null) stats += $"     Fôlego: {stamina.MaxStamina}";
        if (d.hasCoffee) stats += $"     Café: {d.coffeeCharges}/{GameProgress.CoffeeMaxCharges}";
        if (d.orbsOwned > 0) stats += $"     Orbes: {d.orbCharges}/{d.orbsOwned}";
        walletStats.text = stats;

        if (walletTab == 1)
        {
            string side = GameProgress.SideInfo();
            walletPage.text = "<color=#FFD95A>Objetivo</color>\n" + GameProgress.MainObjective() +
                              "\n\n<color=#FFD95A>Extras</color>\n" + (string.IsNullOrEmpty(side) ? "Nenhuma missão extra em andamento." : side);
        }
        else if (walletTab == 2)
        {
            walletPage.text = GamepadSupport.Prompt(
                "W A S D: andar     Shift: correr     Espaço: esquivar\nClique: atacar (três golpes seguidos: o último é mais forte)\nE: interagir e conversar     F: beber café\nX: bola de fogo     Q: orbe azul\nTab / I: carteira     Esc: pausa",
                $"Analógico esquerdo: andar     {GamepadSupport.South}: correr     {GamepadSupport.East}: esquivar\n{GamepadSupport.RightShoulder}: atacar (três golpes seguidos: o último é mais forte)\n{GamepadSupport.West}: interagir e conversar     {GamepadSupport.North}: beber café\n{GamepadSupport.RightTrigger}: bola de fogo     {GamepadSupport.LeftStick}: orbe azul\n{GamepadSupport.SelectButton}: carteira     {GamepadSupport.StartButton}: pausa");
        }
    }

    private void RefreshWallet()
    {
        RefreshWalletTabs();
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

        walletHint.text = walletTab != 0 ? GamepadSupport.Prompt("Q / E: página     Tab / Esc: fechar", $"{GamepadSupport.LeftShoulder} / {GamepadSupport.RightShoulder}: página     {GamepadSupport.East}: fechar")
            : GamepadSupport.UsingGamepad
            ? $"D-pad: navegar     {GamepadSupport.LeftShoulder} / {GamepadSupport.RightShoulder}: página     {GamepadSupport.East}: fechar"
            : "Setas / WASD: navegar     Q / E: página     Tab / Esc: fechar";
    }

    // =====================================================================
    // Loop e entrada
    // =====================================================================
    private void Update()
    {
        UpdateDialogue();
        UpdateWallet();
        UpdateSceneHud();
        UpdateBossBar();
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
