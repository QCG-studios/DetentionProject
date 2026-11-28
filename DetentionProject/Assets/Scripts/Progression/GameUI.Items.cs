using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Partes da GameUI ligadas aos itens:
/// - aviso de item novo (moldura NewItem do HUD original, jogo pausa até confirmar);
/// - HUD da caneca de café (moldura HudItem + cargas);
/// - fade para preto (descanso na cafeteira);
/// - Carteira: inventário de itens-chave em posições fixas (TCC 3.4.19).
/// </summary>
public partial class GameUI
{
    // ---------- aviso de item novo ----------
    private class PendingItem { public Sprite icon; public string name; public string text; }
    private readonly Queue<PendingItem> itemQueue = new Queue<PendingItem>();
    private GameObject itemRoot;
    private RectTransform itemPanel;
    private Image itemIcon;
    private TextMeshProUGUI itemName;
    private TextMeshProUGUI itemText;
    private TextMeshProUGUI itemHint;
    private float itemOpenedAt;
    private float itemPrevTimeScale = 1f;
    private PlayerInputReader itemPlayerInput;

    // ---------- HUD do café ----------
    private GameObject coffeeRoot;
    private Image coffeeIcon;
    private TextMeshProUGUI coffeeText;
    private Image[] coffeePips;
    private float coffeePulse;

    // ---------- fade ----------
    private CanvasGroup fadeGroup;

    // ---------- carteira ----------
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

    private AudioSource uiAudio;

    public bool IsItemPopupOpen => itemRoot != null && itemRoot.activeSelf;
    public bool IsWalletOpen => walletRoot != null && walletRoot.activeSelf;
    /// <summary>Algo modal aberto (o menu de pausa não deve abrir por cima).</summary>
    public static bool IsAnyModalOpen => instance != null && (instance.IsItemPopupOpen || instance.IsWalletOpen || instance.IsDialogueOpen);

    private static Sprite LoadSprite(string path) => Resources.Load<Sprite>(path);

    private void BuildExtras()
    {
        uiAudio = gameObject.AddComponent<AudioSource>();
        uiAudio.playOnAwake = false;
        uiAudio.ignoreListenerPause = true;

        Sprite newItemFrame = LoadSprite("Sprites/Hud/NewItem");
        Sprite hudItemFrame = LoadSprite("Sprites/Hud/HudItem");

        // HUD do café (canto inferior esquerdo)
        coffeeRoot = Panel("CoffeeHud", transform, Vector2.zero, Vector2.zero, new Vector2(30, 30), new Vector2(200, 120), Color.white);
        Image coffeeFrame = coffeeRoot.GetComponent<Image>();
        if (hudItemFrame != null) { coffeeFrame.sprite = hudItemFrame; coffeeFrame.type = Image.Type.Simple; }
        else coffeeFrame.color = new Color(0, 0, 0, 0.6f);
        coffeeIcon = new GameObject("Cup", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        coffeeIcon.transform.SetParent(coffeeRoot.transform, false);
        coffeeIcon.rectTransform.anchorMin = coffeeIcon.rectTransform.anchorMax = new Vector2(0, 0.5f);
        coffeeIcon.rectTransform.anchoredPosition = new Vector2(52, 6);
        coffeeIcon.rectTransform.sizeDelta = new Vector2(96, 96);
        coffeeIcon.preserveAspect = true;
        coffeeIcon.sprite = KeyItems.GetSprite(KeyItem.Coffee);
        coffeeIcon.raycastTarget = false;
        coffeeText = Label("Count", coffeeRoot.transform, "", 30, TextAlignmentOptions.Left);
        coffeeText.rectTransform.anchorMin = coffeeText.rectTransform.anchorMax = new Vector2(0, 0.5f);
        coffeeText.rectTransform.anchoredPosition = new Vector2(150, 18);
        coffeeText.rectTransform.sizeDelta = new Vector2(90, 40);
        coffeePips = new Image[4];
        for (int i = 0; i < coffeePips.Length; i++)
        {
            GameObject pip = Panel("Pip" + i, coffeeRoot.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(112 + i * 18, -22), new Vector2(12, 12), Color.white);
            coffeePips[i] = pip.GetComponent<Image>();
        }
        coffeeRoot.SetActive(false);

        // Aviso de item novo
        itemRoot = Panel("ItemGet", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.55f));
        RectTransform ir = itemRoot.GetComponent<RectTransform>();
        ir.offsetMin = ir.offsetMax = Vector2.zero;
        GameObject panel = Panel("Frame", itemRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 540), Color.white);
        itemPanel = panel.GetComponent<RectTransform>();
        Image frame = panel.GetComponent<Image>();
        if (newItemFrame != null) frame.sprite = newItemFrame; else frame.color = new Color(0.08f, 0.08f, 0.1f, 0.95f);
        TextMeshProUGUI header = Label("Header", panel.transform, "NOVO ITEM", 30, TextAlignmentOptions.Top);
        header.color = new Color(1f, 0.85f, 0.35f);
        Stretch(header.rectTransform, new Vector2(40, 40), new Vector2(-40, -160));
        itemIcon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        itemIcon.transform.SetParent(panel.transform, false);
        itemIcon.rectTransform.anchorMin = itemIcon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        itemIcon.rectTransform.anchoredPosition = new Vector2(-270, 0);
        itemIcon.rectTransform.sizeDelta = new Vector2(200, 200);
        itemIcon.preserveAspect = true;
        itemIcon.raycastTarget = false;
        itemName = Label("Name", panel.transform, "", 44, TextAlignmentOptions.TopLeft);
        itemName.rectTransform.anchorMin = itemName.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        itemName.rectTransform.anchoredPosition = new Vector2(110, 70);
        itemName.rectTransform.sizeDelta = new Vector2(520, 60);
        itemText = Label("Text", panel.transform, "", 26, TextAlignmentOptions.TopLeft);
        itemText.rectTransform.anchorMin = itemText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        itemText.rectTransform.anchoredPosition = new Vector2(110, -40);
        itemText.rectTransform.sizeDelta = new Vector2(520, 160);
        itemHint = Label("Hint", panel.transform, "", 22, TextAlignmentOptions.BottomRight);
        itemHint.color = new Color(1, 1, 1, 0.6f);
        Stretch(itemHint.rectTransform, new Vector2(40, 40), new Vector2(-50, -40));
        itemRoot.SetActive(false);

        // Carteira
        BuildWallet(hudItemFrame, newItemFrame);

        // Fade (acima de tudo)
        GameObject fade = Panel("Fade", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.black);
        RectTransform fr = fade.GetComponent<RectTransform>();
        fr.offsetMin = fr.offsetMax = Vector2.zero;
        fadeGroup = fade.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0;
        fadeGroup.blocksRaycasts = false;
    }

    private void BuildWallet(Sprite slotFrame, Sprite bigFrame)
    {
        walletRoot = Panel("Wallet", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.02f, 0.04f, 0.82f));
        RectTransform wr = walletRoot.GetComponent<RectTransform>();
        wr.offsetMin = wr.offsetMax = Vector2.zero;

        TextMeshProUGUI title = Label("Title", walletRoot.transform, "CARTEIRA", 56, TextAlignmentOptions.Top);
        title.color = new Color(1f, 0.85f, 0.35f);
        Stretch(title.rectTransform, new Vector2(0, 0), new Vector2(0, -70));

        const float slot = 150f, gap = 30f;
        float width = WalletColumns * slot + (WalletColumns - 1) * gap;
        for (int i = 0; i < KeyItems.Order.Length; i++)
        {
            int col = i % WalletColumns, row = i / WalletColumns;
            Vector2 pos = new Vector2(-width / 2f + slot / 2f + col * (slot + gap), 150 - row * (slot + gap));
            GameObject s = Panel("Slot" + i, walletRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(slot, slot), Color.white);
            Image img = s.GetComponent<Image>();
            if (slotFrame != null) img.sprite = slotFrame; else img.color = new Color(0.1f, 0.1f, 0.12f, 1f);
            walletSlots.Add(img);

            Image icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(s.transform, false);
            icon.rectTransform.anchorMin = Vector2.zero;
            icon.rectTransform.anchorMax = Vector2.one;
            icon.rectTransform.offsetMin = new Vector2(18, 18);
            icon.rectTransform.offsetMax = new Vector2(-18, -18);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            walletIcons.Add(icon);
        }

        GameObject info = Panel("Info", walletRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -250), new Vector2(width + 120, 230), Color.white);
        Image infoImg = info.GetComponent<Image>();
        if (bigFrame != null) infoImg.sprite = bigFrame; else infoImg.color = new Color(0.08f, 0.08f, 0.1f, 0.95f);
        walletName = Label("Name", info.transform, "", 36, TextAlignmentOptions.TopLeft);
        walletName.color = new Color(1f, 0.85f, 0.35f);
        Stretch(walletName.rectTransform, new Vector2(40, 30), new Vector2(-40, -30));
        walletText = Label("Text", info.transform, "", 25, TextAlignmentOptions.TopLeft);
        Stretch(walletText.rectTransform, new Vector2(40, 30), new Vector2(-40, -80));

        walletHint = Label("Hint", walletRoot.transform, "", 22, TextAlignmentOptions.Bottom);
        walletHint.color = new Color(1, 1, 1, 0.6f);
        Stretch(walletHint.rectTransform, new Vector2(0, 30), new Vector2(0, 0));
        walletRoot.SetActive(false);
    }

    private void PlayUiSound(AudioClip clip, float volume = 0.8f)
    {
        if (clip != null && uiAudio != null) uiAudio.PlayOneShot(clip, volume);
    }

    // =================== Aviso de item novo ===================
    public void ShowItemGet(Sprite icon, string name, string text)
    {
        itemQueue.Enqueue(new PendingItem { icon = icon, name = name, text = text });
    }

    private void OpenNextItem()
    {
        PendingItem item = itemQueue.Dequeue();
        itemIcon.sprite = item.icon;
        itemIcon.enabled = item.icon != null;
        itemName.text = item.name;
        itemText.text = item.text;
        itemHint.text = $"[{GamepadSupport.ContinueKey}]  ok";
        itemRoot.SetActive(true);
        itemOpenedAt = Time.unscaledTime;
        itemPanel.localScale = Vector3.one * 0.6f;

        itemPrevTimeScale = Time.timeScale == 0f ? 1f : Time.timeScale;
        Time.timeScale = 0f;
        itemPlayerInput = FindPlayerInput();
        if (itemPlayerInput != null) itemPlayerInput.DisablePlayerAction();

        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets != null) PlayUiSound(assets.itemGetSound);
    }

    private void CloseItem()
    {
        itemRoot.SetActive(false);
        if (itemQueue.Count > 0) return; // o próximo abre no próximo frame
        Time.timeScale = itemPrevTimeScale;
        if (itemPlayerInput != null && !IsDialogueOpen) itemPlayerInput.EnablePlayerAction();
        itemPlayerInput = null;
        RefreshObjective();
    }

    private void UpdateItemPopup()
    {
        if (!IsItemPopupOpen)
        {
            // Espera diálogos e a Carteira fecharem para mostrar
            if (itemQueue.Count > 0 && !IsDialogueOpen && !IsWalletOpen && Time.timeScale > 0f) OpenNextItem();
            else if (itemQueue.Count > 0 && Time.timeScale == 0f && !IsWalletOpen && !IsDialogueOpen && itemPlayerInput != null) OpenNextItem();
            return;
        }

        float t = Time.unscaledTime - itemOpenedAt;
        float s = t < 0.25f ? Mathf.Lerp(0.6f, 1.08f, t / 0.25f) : Mathf.Lerp(1.08f, 1f, Mathf.Clamp01((t - 0.25f) / 0.12f));
        itemPanel.localScale = Vector3.one * s;
        itemIcon.rectTransform.anchoredPosition = new Vector2(-270, Mathf.Sin(Time.unscaledTime * 3f) * 8f);

        if (t > 0.5f && ConfirmPressed()) CloseItem();
    }

    // =================== HUD do café ===================
    private void UpdateCoffeeHud()
    {
        ProgressData d = GameProgress.Data;
        bool show = objectiveVisible && d.hasCoffee && !IsWalletOpen && letterTop.sizeDelta.y < 1f;
        if (coffeeRoot.activeSelf != show) coffeeRoot.SetActive(show);
        if (!show) return;

        int max = GameProgress.CoffeeMaxCharges;
        coffeeText.text = $"x{d.coffeeCharges}";
        for (int i = 0; i < coffeePips.Length; i++)
        {
            coffeePips[i].gameObject.SetActive(i < max);
            coffeePips[i].color = i < d.coffeeCharges ? new Color(0.85f, 0.6f, 0.35f) : new Color(0.25f, 0.22f, 0.2f);
        }
        coffeeIcon.color = d.coffeeCharges > 0 ? Color.white : new Color(0.45f, 0.45f, 0.45f);

        coffeePulse = Mathf.Max(0, coffeePulse - Time.unscaledDeltaTime * 3f);
        coffeeIcon.rectTransform.localScale = Vector3.one * (1f + coffeePulse * 0.25f);
    }

    /// <summary>Faz o ícone do café pulsar (ao beber / ao recarregar).</summary>
    public void PulseCoffee() => coffeePulse = 1f;

    // =================== Fade ===================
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

    // =================== Carteira ===================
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

        // selecionado pulsa
        for (int i = 0; i < walletSlots.Count; i++)
        {
            float k = i == walletIndex ? 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.04f + 0.08f : 1f;
            walletSlots[i].rectTransform.localScale = Vector3.one * k;
        }
    }

    private bool CanOpenWallet()
    {
        if (!objectiveVisible) return false;                 // menus / loading
        if (IsDialogueOpen || IsItemPopupOpen) return false;
        if (Time.timeScale == 0f) return false;              // pausa
        if (letterTop.sizeDelta.y > 1f) return false;        // cutscene
        return true;
    }

    private void OpenWallet()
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

    private void CloseWallet()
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
            walletIcons[i].color = has ? Color.white : delivered ? new Color(1, 1, 1, 0.35f) : new Color(0, 0, 0, 0.75f);
            walletSlots[i].color = i == walletIndex ? new Color(1f, 0.85f, 0.35f) : Color.white;
        }

        KeyItem sel = KeyItems.Order[walletIndex];
        KeyItems.Info info = KeyItems.Get(sel);
        if (KeyItems.Has(sel))
        {
            walletName.text = info.name;
            string extra = sel == KeyItem.Coffee ? $"\nCargas: {GameProgress.Data.coffeeCharges}/{GameProgress.CoffeeMaxCharges}" : "";
            walletText.text = info.description + "\n<color=#9fe39f>" + info.effect + "</color>" + extra;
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
            ? "[D-pad] navegar    [B / Select] fechar"
            : "[Setas / WASD] navegar    [Tab / I / Esc] fechar";
    }

    /// <summary>Volta ao menu: fecha tudo e descarta avisos pendentes.</summary>
    private void ResetExtras()
    {
        itemQueue.Clear();
        if (itemRoot != null) itemRoot.SetActive(false);
        if (walletRoot != null) walletRoot.SetActive(false);
        if (coffeeRoot != null) coffeeRoot.SetActive(false);
        if (fadeGroup != null) fadeGroup.alpha = 0f;
        itemPlayerInput = null;
        walletPlayerInput = null;
        Time.timeScale = 1f;
    }

    // =================== entrada ===================
    private void UpdateExtras()
    {
        UpdateItemPopup();
        UpdateWallet();
        UpdateCoffeeHud();
    }

    private static PlayerInputReader FindPlayerInput()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        return life != null ? life.input : null;
    }

    private static bool ConfirmPressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)) return true;
        Mouse m = Mouse.current;
        if (m != null && m.leftButton.wasPressedThisFrame) return true;
        Gamepad g = Gamepad.current;
        return g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame);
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
