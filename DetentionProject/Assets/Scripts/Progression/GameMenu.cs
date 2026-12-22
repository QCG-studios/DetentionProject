using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Menu do jogo (substitui a pausa e a Carteira): faixa de abas em madeira e dourado no topo —
/// Itens, Missões, Opções e Sistema — e o conteúdo de cada aba em painéis de pergaminho e madeira.
/// Nenhuma tecla aparece na tela. Abre com Esc / Tab / I (Start / Select no controle).
/// </summary>
public class GameMenu : MonoBehaviour
{
    public const int TabItems = 0, TabQuests = 1, TabOptions = 2, TabSystem = 3;
    private static readonly string[] TabNames = { "Itens", "Missões", "Opções", "Sistema" };

    private static GameMenu instance;
    public static bool IsOpen => instance != null && instance.root != null && instance.root.gameObject.activeSelf;
    public static int CurrentTab => instance != null ? instance.tab : 0;

    private RectTransform root;
    private readonly RectTransform[] tabButtons = new RectTransform[4];
    private readonly Image[] tabBacks = new Image[4];
    private readonly GameObject[] tabFrames = new GameObject[4];
    private readonly GameObject[] tabOutlines = new GameObject[4];
    /// <summary>As setas estão nas abas (esquerda/direita troca de aba; baixo entra no conteúdo).</summary>
    private bool onTabs = true;
    private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[4];
    private readonly RectTransform[] pages = new RectTransform[4];
    private Image headerPortrait;
    private TextMeshProUGUI headerLife, headerCoffee;
    private Image headerCoffeeIcon;

    private int tab;
    private int openedFrame;
    private float prevTimeScale = 1f;
    private PlayerInputReader playerInput;
    private float navCooldown;
    private Vector2 lastMouse;

    // Itens
    private readonly List<RectTransform> slots = new List<RectTransform>();
    private readonly List<Image> slotFrames = new List<Image>();
    private readonly List<Image> slotIcons = new List<Image>();
    private readonly List<GameObject> slotOutlines = new List<GameObject>();
    private int item;
    private Image bigIcon;
    private TextMeshProUGUI itemName, itemText, itemEffect, stats;
    private RectTransform itemNameRoot;

    // Missões
    private class Quest
    {
        public string title, giver, text;
        public int state; // 1 andamento, 2 pronta para entregar, 3 concluída
        public List<(string step, bool done)> steps = new List<(string, bool)>();
    }
    private readonly List<Quest> quests = new List<Quest>();
    private readonly List<RectTransform> questRows = new List<RectTransform>();
    private RectTransform questList, questDetail;
    private int quest;

    // Opções
    private OptionsView options;
    private TextMeshProUGUI optionsHelp;

    // Sistema
    private readonly List<RectTransform> systemButtons = new List<RectTransform>();
    private int systemIndex;

    // ------------------------------------------------------------------ abrir e fechar

    private static GameMenu Get()
    {
        if (instance == null)
        {
            GameUI ui = GameUI.Instance;
            instance = ui.gameObject.AddComponent<GameMenu>();
            instance.Build(ui.transform);
        }
        return instance;
    }

    public static void Open(int tab)
    {
        GameMenu m = Get();
        if (IsOpen) return;
        m.openedFrame = Time.frameCount;
        m.prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = p != null ? p.GetComponent<PlayerLife>() : null;
        m.playerInput = life != null ? life.input : null;
        if (m.playerInput != null) m.playerInput.DisablePlayerAction();
        m.root.gameObject.SetActive(true);
        m.root.SetAsLastSibling();
        m.onTabs = true; // abre com as setas nas abas
        m.SetTab(tab, false);
        ProgressionAssets a = ProgressionAssets.Instance;
        if (a != null) GameSfx.Play(a.walletOpenSound, 0.6f, 1f, 1f);
    }

    public static void Close()
    {
        if (!IsOpen) return;
        GameMenu m = instance;
        m.root.gameObject.SetActive(false);
        Time.timeScale = m.prevTimeScale == 0f ? 1f : m.prevTimeScale;
        if (m.playerInput != null) m.playerInput.EnablePlayerAction();
        m.playerInput = null;
        ProgressionAssets a = ProgressionAssets.Instance;
        if (a != null) GameSfx.Play(a.walletCloseSound, 0.6f, 1f, 1f);
    }

    /// <summary>Some sem som nem mexer no tempo (volta ao menu principal, troca de cena).</summary>
    public static void Hide()
    {
        if (instance != null && instance.root != null) instance.root.gameObject.SetActive(false);
        if (instance != null) instance.playerInput = null;
    }

    // ------------------------------------------------------------------ construção

    private void Build(Transform canvas)
    {
        root = UiKit.Stretch(UiKit.Rect("Menu", canvas));
        UiKit.Fill(root, new Color(0.03f, 0.02f, 0.02f, 0.72f));
        root.GetComponent<Image>().raycastTarget = true;

        // Faixa de cima (abas, retrato, café) presa no topo da tela e faixa de baixo presa embaixo,
        // em qualquer proporção de tela
        RectTransform top = UiKit.Rect("Topo", root);
        top.anchorMin = new Vector2(0, 1); top.anchorMax = new Vector2(1, 1); top.pivot = new Vector2(0.5f, 1f);
        top.anchoredPosition = Vector2.zero; top.sizeDelta = new Vector2(0, 120);
        UiKit.Fill(top, UiKit.Alpha(UiKit.Wood, 0.95f));
        RectTransform topLine = UiKit.Rect("Linha", top);
        topLine.anchorMin = new Vector2(0, 0); topLine.anchorMax = new Vector2(1, 0); topLine.pivot = new Vector2(0.5f, 0.5f);
        topLine.anchoredPosition = Vector2.zero; topLine.sizeDelta = new Vector2(0, 4);
        UiKit.Fill(topLine, UiKit.Gold);
        RectTransform dots = UiKit.Rect("Losangos", top);
        dots.anchorMin = dots.anchorMax = new Vector2(0.5f, 0f); dots.sizeDelta = Vector2.zero; dots.anchoredPosition = Vector2.zero;
        for (float x = -2000; x <= 2000; x += 80) UiKit.Diamond(dots, new Vector2(x, 0), 22);

        RectTransform bottom = UiKit.Rect("Base", root);
        bottom.anchorMin = new Vector2(0, 0); bottom.anchorMax = new Vector2(1, 0); bottom.pivot = new Vector2(0.5f, 0f);
        bottom.anchoredPosition = Vector2.zero; bottom.sizeDelta = new Vector2(0, 80);
        UiKit.Fill(bottom, UiKit.Alpha(UiKit.Wood, 0.95f));
        RectTransform bottomLine = UiKit.Rect("Linha", bottom);
        bottomLine.anchorMin = new Vector2(0, 1); bottomLine.anchorMax = new Vector2(1, 1); bottomLine.pivot = new Vector2(0.5f, 0.5f);
        bottomLine.anchoredPosition = Vector2.zero; bottomLine.sizeDelta = new Vector2(0, 4);
        UiKit.Fill(bottomLine, UiKit.Gold);

        // Abas no meio da faixa
        float total = 0f;
        float[] widths = new float[TabNames.Length];
        for (int i = 0; i < TabNames.Length; i++)
        {
            TextMeshProUGUI probe = UiKit.Text(root, TabNames[i], 40, UiKit.Cream);
            widths[i] = probe.GetPreferredValues(TabNames[i]).x + 70;
            Destroy(probe.gameObject);
            total += widths[i] + (i > 0 ? 26 : 0);
        }
        float x0 = -total / 2f;
        for (int i = 0; i < TabNames.Length; i++)
        {
            RectTransform t = UiKit.Place(UiKit.Rect("Aba " + TabNames[i], top), new Vector2(x0 + widths[i] / 2f, 2), new Vector2(widths[i], 86));
            tabBacks[i] = UiKit.Background(t, UiKit.Red);
            tabFrames[i] = UiKit.Frame(t, UiKit.Gold).gameObject;
            RectTransform outline = UiKit.Stretch(UiKit.Rect("Foco", t));
            UiKit.Outline(outline, Color.white);
            tabOutlines[i] = outline.gameObject;
            tabLabels[i] = UiKit.Text(t, TabNames[i], 40, UiKit.Muted);
            UiKit.Stretch(tabLabels[i].rectTransform);
            tabButtons[i] = t;
            x0 += widths[i] + 26;
        }

        // Retrato com a vida (canto esquerdo da faixa) e a caneca com as cargas (canto direito)
        headerPortrait = UiKit.Circle(top, Vector2.zero, 84, null, 0);
        UiKit.Place(headerPortrait.rectTransform, new Vector2(70, 0), new Vector2(84, 84), new Vector2(0, 0.5f));
        RectTransform portraitIcon = UiKit.Place(UiKit.Rect("Retrato", headerPortrait.transform), Vector2.zero, new Vector2(64, 64));
        Image face = portraitIcon.gameObject.AddComponent<Image>();
        face.sprite = PortraitSprite();
        face.preserveAspect = true;
        face.raycastTarget = false;
        headerLife = UiKit.Text(top, "", 34, UiKit.Cream, TextAlignmentOptions.Left);
        UiKit.Place(headerLife.rectTransform, new Vector2(128 + 120, 0), new Vector2(240, 60), new Vector2(0, 0.5f));
        RectTransform coffee = UiKit.Place(UiKit.Rect("Cafe", top), new Vector2(-210, 0), new Vector2(48, 52), new Vector2(1, 0.5f));
        headerCoffeeIcon = coffee.gameObject.AddComponent<Image>();
        headerCoffeeIcon.sprite = KeyItems.GetSprite(KeyItem.Coffee);
        headerCoffeeIcon.preserveAspect = true;
        headerCoffeeIcon.raycastTarget = false;
        headerCoffee = UiKit.Text(top, "", 34, UiKit.Cream, TextAlignmentOptions.Left);
        UiKit.Place(headerCoffee.rectTransform, new Vector2(-100, 0), new Vector2(140, 60), new Vector2(1, 0.5f));

        for (int i = 0; i < pages.Length; i++) pages[i] = UiKit.Stretch(UiKit.Rect("Pagina " + TabNames[i], root));
        BuildItems(pages[TabItems]);
        BuildQuests(pages[TabQuests]);
        BuildOptions(pages[TabOptions]);
        BuildSystem(pages[TabSystem]);

        root.gameObject.SetActive(false);
    }

    private static Sprite PortraitSprite()
    {
        PlayerData p = SaveManager.LoadPlayerData();
        bool sofia = p != null && p.playerName == "Sofia";
        Texture2D tex = Resources.Load<Texture2D>("Sprites/Hud/hud_chracters");
        if (tex == null) return null;
        // Retratos de 16x16 lado a lado: André no primeiro, Sofia no segundo
        return Sprite.Create(tex, new Rect(sofia ? 16 : 0, tex.height - 16, 16, 16), new Vector2(0.5f, 0.5f), 16f);
    }

    // --- Itens
    private void BuildItems(RectTransform page)
    {
        RectTransform left = UiKit.Panel("Itens", page, new Vector2(-370, -20), new Vector2(820, 740), UiKit.Parchment);
        UiKit.OrnamentTitle(left, "Itens", new Vector2(0, 310), 44, UiKit.Ink, 150);
        const float sw = 160, sh = 150, gap = 24;
        for (int i = 0; i < KeyItems.Order.Length; i++)
        {
            int col = i % 4, row = i / 4;
            Vector2 pos = new Vector2(-(4 * sw + 3 * gap) / 2f + sw / 2f + col * (sw + gap), 175 - row * (sh + gap));
            RectTransform s = UiKit.Place(UiKit.Rect("Espaco" + i, left), pos, new Vector2(sw, sh));
            Image frame = UiKit.Frame(s, UiKit.Rgb(150, 104, 60), 5f, UiKit.SlotSprite);
            frame.fillCenter = true;
            RectTransform ic = UiKit.Place(UiKit.Rect("Icone", s), Vector2.zero, new Vector2(100, 100));
            Image icon = ic.gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            RectTransform sel = UiKit.Stretch(UiKit.Rect("Selecao", s));
            UiKit.Outline(sel, Color.white);
            slots.Add(s);
            slotFrames.Add(frame);
            slotIcons.Add(icon);
            slotOutlines.Add(sel.gameObject);
        }
        stats = UiKit.Text(left, "", 28, UiKit.Ink);
        UiKit.Place(stats.rectTransform, new Vector2(0, -310), new Vector2(760, 50));

        RectTransform right = UiKit.Panel("Descricao", page, new Vector2(440, -20), new Vector2(680, 740), UiKit.Wood);
        RectTransform glowRt = UiKit.Place(UiKit.Rect("Brilho", right), new Vector2(0, 160), new Vector2(320, 320));
        Image glow = glowRt.gameObject.AddComponent<Image>();
        glow.sprite = BossFx.SoftDisc;
        glow.color = new Color(1f, 0.75f, 0.35f, 0.35f);
        glow.raycastTarget = false;
        RectTransform big = UiKit.Place(UiKit.Rect("Item", right), new Vector2(0, 160), new Vector2(170, 170));
        bigIcon = big.gameObject.AddComponent<Image>();
        bigIcon.preserveAspect = true;
        bigIcon.raycastTarget = false;
        itemNameRoot = UiKit.Place(UiKit.Rect("Nome", right), new Vector2(0, -40), new Vector2(640, 70));
        itemText = UiKit.Text(right, "", 30, UiKit.Cream, TextAlignmentOptions.TopLeft);
        UiKit.Place(itemText.rectTransform, new Vector2(0, -150), new Vector2(590, 120));
        itemEffect = UiKit.Text(right, "", 30, UiKit.Green, TextAlignmentOptions.TopLeft);
        UiKit.Place(itemEffect.rectTransform, new Vector2(0, -275), new Vector2(590, 120));
    }

    private void RefreshItems()
    {
        for (int i = 0; i < KeyItems.Order.Length; i++)
        {
            KeyItem k = KeyItems.Order[i];
            bool has = KeyItems.Has(k), delivered = KeyItems.WasDelivered(k);
            slotIcons[i].sprite = KeyItems.GetSprite(k);
            slotIcons[i].enabled = slotIcons[i].sprite != null;
            slotIcons[i].color = has ? Color.white : delivered ? new Color(1, 1, 1, 0.35f) : new Color(0, 0, 0, 0.75f);
            bool sel = i == item;
            slotFrames[i].color = sel ? UiKit.Orange : UiKit.Rgb(150, 104, 60);
            slotOutlines[i].SetActive(sel && !onTabs);
        }
        KeyItem s = KeyItems.Order[item];
        KeyItems.Info info = KeyItems.Get(s);
        bool known = KeyItems.Has(s) || KeyItems.WasDelivered(s);
        bigIcon.sprite = KeyItems.GetSprite(s);
        bigIcon.color = KeyItems.Has(s) ? Color.white : known ? new Color(1, 1, 1, 0.35f) : new Color(0, 0, 0, 0.75f);
        foreach (Transform c in itemNameRoot) Destroy(c.gameObject);
        UiKit.OrnamentTitle(itemNameRoot, known ? info.name : "???", Vector2.zero, 44, UiKit.Gold2, 70);
        if (KeyItems.Has(s))
        {
            itemText.text = info.description;
            string extra = s == KeyItem.Coffee ? $"\nCargas: {GameProgress.Data.coffeeCharges}/{GameProgress.CoffeeMaxCharges}" : "";
            itemEffect.text = info.effect + extra;
        }
        else if (KeyItems.WasDelivered(s)) { itemText.text = info.description; itemEffect.text = "Entregue para a Laura."; }
        else { itemText.text = info.whereHint; itemEffect.text = ""; }

        ProgressData d = GameProgress.Data;
        string line = $"Dano da espada {Sword.BaseDamage}";
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        PlayerStamina st = p != null ? p.GetComponent<PlayerStamina>() : null;
        if (st != null) line += $"     Fôlego {st.MaxStamina}";
        if (d.orbsOwned > 0) line += $"     Orbes {d.orbCharges} / {d.orbsOwned}";
        stats.text = line;
    }

    // --- Missões
    private void BuildQuests(RectTransform page)
    {
        questList = UiKit.Panel("Lista", page, new Vector2(-470, -20), new Vector2(620, 740), UiKit.Wood);
        UiKit.OrnamentTitle(questList, "Missões", new Vector2(0, 310), 44, UiKit.Gold2, 110);
        questDetail = UiKit.Panel("Detalhe", page, new Vector2(340, -20), new Vector2(880, 740), UiKit.Parchment);
    }

    private void CollectQuests()
    {
        quests.Clear();
        ProgressData d = GameProgress.Data;
        Quest main = new Quest { title = "Missão principal", giver = "História", text = GameProgress.MainObjective(), state = d.directorDefeated ? 3 : 1 };
        var steps = new List<(string, bool)>
        {
            ("Fale com a Alice", d.aliceStep == AliceStep.Done),
            ("Busque o pão de queijo da Laura", d.lauraQuest == QuestState.Done),
            ("Derrote o Golem Guardião", d.golemDefeated),
            ("Derrote a Abelha Rainha", d.queenBeeDefeated),
            ("Enfrente o Diretor", d.directorDefeated),
        };
        foreach (var s in steps)
        {
            main.steps.Add(s);
            if (!s.Item2) break; // só até a etapa atual
        }
        quests.Add(main);

        if (d.ronaldaQuest != QuestState.NotStarted)
            quests.Add(new Quest
            {
                title = "Pedaços de gárgula", giver = "Ronalda", state = d.ronaldaQuest,
                text = d.ronaldaQuest == QuestState.Active ? $"Derrote as gárgulas do campus ({d.ronaldaGargoyleKills}/{GameProgress.RonaldaGargoylesNeeded})."
                     : d.ronaldaQuest == QuestState.ReadyToTurnIn ? "Leve os pedaços de gárgula para a Ronalda, no Campus Leste." : "A Ronalda recebeu os pedaços de gárgula.",
            });
        if (d.ottonQuest != QuestState.NotStarted)
            quests.Add(new Quest
            {
                title = "Desafio dos slimes", giver = "Otton", state = d.ottonQuest,
                text = d.ottonQuest == QuestState.Active ? $"Derrote slimes ({d.ottonSlimeKills}/{GameProgress.OttonSlimes})."
                     : d.ottonQuest == QuestState.ReadyToTurnIn ? "Volte para o Otton, na Caverna." : "O Otton deu a esfera azul do desafio.",
            });
        if (d.gabrielaStep != GabrielaStep.NotStarted)
            quests.Add(new Quest
            {
                title = "O irmão da Gabriela", giver = "Gabriela",
                state = d.gabrielaStep == GabrielaStep.Done ? 3 : d.gabrielaStep == GabrielaStep.Report ? 2 : 1,
                text = d.gabrielaStep == GabrielaStep.FindMarcelo
                    ? (d.marceloSlimeKills >= GameProgress.MarceloSlimes ? "Fale com o Marcelo, no Campus Leste." : $"Ajude o Marcelo no Campus Leste ({d.marceloSlimeKills}/{GameProgress.MarceloSlimes} slimes).")
                    : d.gabrielaStep == GabrielaStep.Report ? "Conte para a Gabriela que o Marcelo está bem." : "O Marcelo voltou para a escola.",
            });
        // Em andamento primeiro, concluídas no fim
        quests.Sort((a, b) => (a.state == 3).CompareTo(b.state == 3));
        quest = Mathf.Clamp(quest, 0, quests.Count - 1);

        foreach (RectTransform r in questRows) Destroy(r.gameObject);
        questRows.Clear();
        for (int i = 0; i < quests.Count && i < 5; i++)
        {
            RectTransform row = UiKit.Place(UiKit.Rect("Missao" + i, questList), new Vector2(0, 205 - i * 118), new Vector2(540, 104));
            questRows.Add(row);
        }
    }

    private void RefreshQuests()
    {
        for (int i = 0; i < questRows.Count; i++)
        {
            RectTransform row = questRows[i];
            foreach (Transform c in row) Destroy(c.gameObject);
            Quest q = quests[i];
            bool sel = i == quest, done = q.state == 3;
            if (sel) { UiKit.Background(row, UiKit.Red); UiKit.Frame(row, UiKit.Gold); }
            UiKit.Diamond(row, new Vector2(-230, 0), sel ? 34 : 26).color = done ? new Color(1, 1, 1, 0.5f) : Color.white;
            TextMeshProUGUI t = UiKit.Text(row, q.title, 34, sel ? UiKit.Gold2 : done ? UiKit.Faded : UiKit.Cream, TextAlignmentOptions.Left);
            UiKit.Place(t.rectTransform, new Vector2(30, 14), new Vector2(440, 44));
            string sub = (done ? "Concluída  ·  " : q.state == 2 ? "Pronta para entregar  ·  " : "") + q.giver;
            TextMeshProUGUI s = UiKit.Text(row, sub, 22, UiKit.Muted, TextAlignmentOptions.Left);
            UiKit.Place(s.rectTransform, new Vector2(30, -24), new Vector2(440, 30));
        }

        foreach (Transform c in questDetail)
            if (c.name != "Fundo" && c.name != "Moldura") Destroy(c.gameObject);
        if (quests.Count == 0) return;
        Quest cur = quests[quest];
        UiKit.OrnamentTitle(questDetail, cur.title, new Vector2(0, 310), 44, UiKit.Ink, 120);
        TextMeshProUGUI body = UiKit.Text(questDetail, cur.text, 32, UiKit.Ink, TextAlignmentOptions.TopLeft);
        UiKit.Place(body.rectTransform, new Vector2(0, 170), new Vector2(760, 120));
        if (cur.steps.Count == 0) return;
        UiKit.Line(questDetail, new Vector2(0, 80), 760, UiKit.Rgb(160, 120, 70), 2f);
        for (int i = 0; i < cur.steps.Count; i++)
        {
            var (step, done) = cur.steps[i];
            float y = 20 - i * 70;
            UiKit.Diamond(questDetail, new Vector2(-364, y), 30);
            TextMeshProUGUI t = UiKit.Text(questDetail, done ? $"<s>{step}</s>" : step, 32, done ? UiKit.Rgb(120, 100, 80) : UiKit.Ink, TextAlignmentOptions.Left);
            UiKit.Place(t.rectTransform, new Vector2(30, y), new Vector2(720, 50));
        }
    }

    // --- Opções
    private void BuildOptions(RectTransform page)
    {
        RectTransform panel = UiKit.Panel("Opcoes", page, new Vector2(-280, -20), new Vector2(1000, 740), UiKit.Wood);
        UiKit.OrnamentTitle(panel, "Opções", new Vector2(0, 310), 44, UiKit.Gold2, 160);
        options = new OptionsView();
        options.Build(panel, 202, 900, 76, 20);
        RectTransform help = UiKit.Panel("Ajuda", page, new Vector2(530, -120), new Vector2(500, 200), UiKit.Wood2);
        optionsHelp = UiKit.Text(help, "", 30, UiKit.Cream, TextAlignmentOptions.TopLeft);
        UiKit.Stretch(optionsHelp.rectTransform, 34);
    }

    // --- Sistema
    private void BuildSystem(RectTransform page)
    {
        RectTransform panel = UiKit.Panel("Sistema", page, new Vector2(0, -20), new Vector2(720, 460), UiKit.Wood);
        UiKit.OrnamentTitle(panel, "Sistema", new Vector2(0, 150), 44, UiKit.Gold2, 120);
        foreach (string label in new[] { "Continuar jogo", "Menu principal" })
        {
            RectTransform b = UiKit.Place(UiKit.Rect(label, panel), new Vector2(0, 30 - systemButtons.Count * 110), new Vector2(460, 84));
            systemButtons.Add(b);
        }
    }

    private void RefreshSystem()
    {
        string[] labels = { "Continuar jogo", "Menu principal" };
        for (int i = 0; i < systemButtons.Count; i++)
        {
            RectTransform b = systemButtons[i];
            foreach (Transform c in b) Destroy(c.gameObject);
            MenuButton.Draw(b, labels[i], i == systemIndex && !onTabs);
        }
    }

    // ------------------------------------------------------------------ abas

    private void SetTab(int t, bool sound = true)
    {
        tab = (t + TabNames.Length) % TabNames.Length;
        for (int i = 0; i < TabNames.Length; i++)
        {
            bool on = i == tab;
            tabBacks[i].gameObject.SetActive(on);
            tabFrames[i].SetActive(on);
            tabOutlines[i].SetActive(on && onTabs);
            tabLabels[i].color = on ? UiKit.Gold2 : UiKit.Muted;
            pages[i].gameObject.SetActive(on);
        }
        if (tab == TabQuests) CollectQuests();
        if (onTabs) options.Select(-1);
        RefreshHeader();
        RefreshTab();
        ProgressionAssets a = ProgressionAssets.Instance;
        if (sound && a != null) GameSfx.Play(a.uiMoveSound, 0.4f, 1f, 1f);
    }

    private void RefreshTab()
    {
        switch (tab)
        {
            case TabItems: RefreshItems(); break;
            case TabQuests: RefreshQuests(); break;
            case TabOptions: options.Refresh(); optionsHelp.text = options.Help; break;
            case TabSystem: RefreshSystem(); break;
        }
    }

    private void RefreshHeader()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = p != null ? p.GetComponent<PlayerLife>() : null;
        headerLife.text = life != null ? $"{life.CurrentHealth} / {life.MaxHealth}" : "";
        ProgressData d = GameProgress.Data;
        headerCoffeeIcon.enabled = headerCoffee.enabled = d.hasCoffee;
        headerCoffee.text = $"{d.coffeeCharges} / {GameProgress.CoffeeMaxCharges}";
        Sprite face = PortraitSprite();
        Image img = headerPortrait.transform.Find("Retrato").GetComponent<Image>();
        if (face != null) img.sprite = face;
    }

    // ------------------------------------------------------------------ entrada

    private void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame) return;

        if (ClosePressed()) { Close(); return; }
        int turn = PagePressed();
        if (turn != 0) { SetTab(tab + turn); return; }

        Vector2 nav = Nav();
        navCooldown -= Time.unscaledDeltaTime;
        bool step = nav != Vector2.zero && navCooldown <= 0f;
        if (nav == Vector2.zero) navCooldown = 0f;
        else if (step) navCooldown = 0.18f;
        bool confirm = ConfirmPressed();

        Mouse m = Mouse.current;
        Vector2 mouse = m != null ? m.position.ReadValue() : Vector2.zero;
        bool moved = m != null && (mouse - lastMouse).sqrMagnitude > 4f;
        bool click = m != null && m.leftButton.wasPressedThisFrame;
        lastMouse = mouse;
        if (m != null && (moved || click))
            for (int i = 0; i < tabButtons.Length; i++)
                if (click && RectTransformUtility.RectangleContainsScreenPoint(tabButtons[i], mouse, null) && i != tab) { SetTab(i); return; }
        if (click && onTabs) FocusTabs(false); // clicou no conteúdo

        // Setas nas abas: esquerda/direita troca; baixo (ou Confirmar) entra no conteúdo
        if (onTabs)
        {
            if (step && nav.x != 0) SetTab(tab + (int)nav.x);
            else if ((step && nav.y < 0) || confirm) { FocusTabs(false); Beep(); }
            return;
        }
        // No conteúdo, subir da primeira linha volta para as abas
        if (step && nav.y > 0 && AtTop()) { FocusTabs(true); Beep(); return; }

        switch (tab)
        {
            case TabItems:
                if (step)
                {
                    int col = item % 4, row = item / 4;
                    if (nav.x != 0) col = (col + (int)nav.x + 4) % 4;
                    if (nav.y != 0) row = Mathf.Clamp(row - (int)nav.y, 0, 1);
                    SelectItem(row * 4 + col);
                }
                if (moved || click)
                    for (int i = 0; i < slots.Count; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(slots[i], mouse, null) && i != item) SelectItem(i);
                break;

            case TabQuests:
                if (step && nav.y != 0 && quests.Count > 0)
                {
                    quest = Mathf.Clamp(quest - (int)nav.y, 0, questRows.Count - 1);
                    RefreshQuests();
                    Beep();
                }
                if (moved || click)
                    for (int i = 0; i < questRows.Count; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(questRows[i], mouse, null) && i != quest) { quest = i; RefreshQuests(); Beep(); }
                break;

            case TabOptions:
                if (step && nav.y != 0) { options.Move(-(int)nav.y); Beep(); }
                else if (step && nav.x != 0) options.Change((int)nav.x);
                if (confirm) options.Confirm();
                if (m != null && (moved || click)) options.HandleMouse(mouse, click, moved);
                optionsHelp.text = options.Help;
                break;

            case TabSystem:
                if (step && nav.y != 0) { systemIndex = Mathf.Clamp(systemIndex - (int)nav.y, 0, systemButtons.Count - 1); RefreshSystem(); Beep(); }
                for (int i = 0; i < systemButtons.Count; i++)
                    if ((moved || click) && RectTransformUtility.RectangleContainsScreenPoint(systemButtons[i], mouse, null))
                    {
                        if (i != systemIndex) { systemIndex = i; RefreshSystem(); }
                        if (click) confirm = true;
                    }
                if (confirm) RunSystem();
                break;
        }
    }

    private void FocusTabs(bool on)
    {
        onTabs = on;
        for (int i = 0; i < tabOutlines.Length; i++) tabOutlines[i].SetActive(on && i == tab);
        // Com as setas nas abas, nada fica selecionado dentro da aba
        if (on) { optionsRow = Mathf.Max(0, options.Selected); options.Select(-1); }
        else if (tab == TabOptions) options.Select(optionsRow);
        RefreshTab();
    }

    private int optionsRow;

    /// <summary>A seleção está na primeira linha do conteúdo da aba?</summary>
    private bool AtTop()
    {
        switch (tab)
        {
            case TabItems: return item < 4;
            case TabQuests: return quest == 0;
            case TabOptions: return options.Selected <= 0;
            case TabSystem: return systemIndex == 0;
        }
        return true;
    }

    private void SelectItem(int i)
    {
        if (i == item) return;
        item = Mathf.Clamp(i, 0, KeyItems.Order.Length - 1);
        RefreshItems();
        Beep();
    }

    private void RunSystem()
    {
        if (systemIndex == 0) { Close(); return; }
        Close();
        Time.timeScale = 1f;
        Loader.Load(Loader.Scene.MainMenu);
    }

    private static void Beep()
    {
        ProgressionAssets a = ProgressionAssets.Instance;
        if (a != null) GameSfx.Play(a.uiMoveSound, 0.35f, 1f, 1f);
    }

    private static bool ClosePressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && (k.escapeKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame || k.iKey.wasPressedThisFrame)) return true;
        Gamepad g = Gamepad.current;
        return g != null && (g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame || g.selectButton.wasPressedThisFrame);
    }

    private static int PagePressed()
    {
        Gamepad g = Gamepad.current;
        if (g != null && g.leftShoulder.wasPressedThisFrame) return -1;
        if (g != null && g.rightShoulder.wasPressedThisFrame) return 1;
        return 0;
    }

    private static bool ConfirmPressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) return true;
        Gamepad g = Gamepad.current;
        return g != null && g.buttonSouth.wasPressedThisFrame;
    }

    private static Vector2 Nav()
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
        if (v.x != 0 && v.y != 0) v.x = 0; // uma direção por vez
        return v;
    }
}

/// <summary>Botão no estilo novo (madeira; escolhido: vermelho, contorno branco e um losango de cada lado).</summary>
public static class MenuButton
{
    public static void Draw(RectTransform b, string label, bool selected, bool disabled = false, float fontSize = 40f)
    {
        UiKit.Background(b, selected ? UiKit.Red : UiKit.Alpha(UiKit.Wood, 0.9f));
        UiKit.Frame(b, UiKit.Gold);
        if (selected)
        {
            UiKit.Outline(UiKit.Stretch(UiKit.Rect("Selecao", b)), Color.white);
            float w = b.rect.width > 1 ? b.rect.width : b.sizeDelta.x;
            UiKit.Diamond(b, new Vector2(-w / 2 - 40, 0), 48);
            UiKit.Diamond(b, new Vector2(w / 2 + 40, 0), 48);
        }
        TextMeshProUGUI t = UiKit.Text(b, label, selected ? fontSize + 2 : fontSize, selected ? UiKit.Gold2 : disabled ? UiKit.Rgb(120, 104, 86) : UiKit.Cream);
        UiKit.Stretch(t.rectTransform);
    }
}
