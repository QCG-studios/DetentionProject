using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Partes da GameUI ligadas aos itens:
/// - HUD da caneca de café (ícone + cargas);
/// - fade para preto (descanso na cafeteira);
/// - Carteira: inventário de itens-chave em posições fixas (TCC 3.4.19).
/// </summary>
public partial class GameUI
{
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

    public bool IsWalletOpen => walletRoot != null && walletRoot.activeSelf;
    /// <summary>Algo modal aberto (o menu de pausa não deve abrir por cima).</summary>
    public static bool IsAnyModalOpen => instance != null && (instance.IsWalletOpen || instance.IsDialogueOpen);

    private static Sprite LoadSprite(string path) => Resources.Load<Sprite>(path);

    private void BuildExtras()
    {
        uiAudio = gameObject.AddComponent<AudioSource>();
        uiAudio.playOnAwake = false;
        uiAudio.ignoreListenerPause = true;

        // HUD do café (canto inferior esquerdo)
        coffeeRoot = Frame("CoffeeHud", transform, Vector2.zero, Vector2.zero, new Vector2(30, 30), new Vector2(230, 100));
        RectTransform cr = coffeeRoot.GetComponent<RectTransform>();
        cr.pivot = Vector2.zero;
        cr.anchoredPosition = new Vector2(30, 30);
        coffeeIcon = new GameObject("Cup", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        coffeeIcon.transform.SetParent(coffeeRoot.transform, false);
        coffeeIcon.rectTransform.anchorMin = coffeeIcon.rectTransform.anchorMax = new Vector2(0, 0.5f);
        coffeeIcon.rectTransform.anchoredPosition = new Vector2(55, 0);
        coffeeIcon.rectTransform.sizeDelta = new Vector2(68, 68);
        coffeeIcon.preserveAspect = true;
        coffeeIcon.sprite = KeyItems.GetSprite(KeyItem.Coffee);
        coffeeIcon.raycastTarget = false;
        coffeeText = Label("Count", coffeeRoot.transform, "", 30, TextAlignmentOptions.Left);
        coffeeText.rectTransform.anchorMin = coffeeText.rectTransform.anchorMax = new Vector2(0, 0.5f);
        coffeeText.rectTransform.pivot = new Vector2(0, 0.5f);
        coffeeText.rectTransform.anchoredPosition = new Vector2(100, 14);
        coffeeText.rectTransform.sizeDelta = new Vector2(110, 36);
        coffeePips = new Image[4];
        for (int i = 0; i < coffeePips.Length; i++)
        {
            GameObject pip = Panel("Pip" + i, coffeeRoot.transform, new Vector2(0, 0.5f), new Vector2(0, 0.5f),
                new Vector2(108 + i * 26, -20), new Vector2(16, 16), Color.white);
            coffeePips[i] = pip.GetComponent<Image>();
        }
        coffeeRoot.SetActive(false);

        BuildWallet();

        // Fade (acima de tudo)
        GameObject fade = Panel("Fade", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.black);
        RectTransform fr = fade.GetComponent<RectTransform>();
        fr.offsetMin = fr.offsetMax = Vector2.zero;
        fadeGroup = fade.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0;
        fadeGroup.blocksRaycasts = false;
    }

    /// <summary>
    /// Carteira: tudo fica dentro de uma moldura de 1040x760 (no Canvas de referência 1920x1080):
    /// título, grade 4x2 de itens, quadro de descrição e dica de botões.
    /// </summary>
    private void BuildWallet()
    {
        walletRoot = Panel("Wallet", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.02f, 0.04f, 0.75f));
        RectTransform wr = walletRoot.GetComponent<RectTransform>();
        wr.offsetMin = wr.offsetMax = Vector2.zero;

        GameObject panel = Frame("Panel", walletRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1040, 760));

        TextMeshProUGUI title = Label("Title", panel.transform, "CARTEIRA", 52, TextAlignmentOptions.Center);
        title.color = FrameSelected;
        Place(title.rectTransform, new Vector2(0, 330), new Vector2(900, 70));

        const float slot = 140f, gap = 24f;
        float width = WalletColumns * slot + (WalletColumns - 1) * gap;
        for (int i = 0; i < KeyItems.Order.Length; i++)
        {
            int col = i % WalletColumns, row = i / WalletColumns;
            Vector2 pos = new Vector2(-width / 2f + slot / 2f + col * (slot + gap), 150 - row * (slot + gap));
            GameObject s = Frame("Slot" + i, panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(slot, slot));
            walletSlots.Add(s.GetComponent<Image>());

            Image icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(s.transform, false);
            icon.rectTransform.anchorMin = Vector2.zero;
            icon.rectTransform.anchorMax = Vector2.one;
            icon.rectTransform.offsetMin = new Vector2(26, 26);
            icon.rectTransform.offsetMax = new Vector2(-26, -26);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            walletIcons.Add(icon);
        }

        GameObject info = Frame("Info", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -228), new Vector2(940, 190));
        walletName = Label("Name", info.transform, "", 34, TextAlignmentOptions.TopLeft);
        walletName.color = FrameSelected;
        Stretch(walletName.rectTransform, new Vector2(30, 130), new Vector2(-30, -20));
        FitText(walletName, 22, 34);
        walletText = Label("Text", info.transform, "", 24, TextAlignmentOptions.TopLeft);
        Stretch(walletText.rectTransform, new Vector2(30, 18), new Vector2(-30, -66));
        FitText(walletText, 16, 24);

        walletHint = Label("Hint", panel.transform, "", 20, TextAlignmentOptions.Center);
        walletHint.color = new Color(1, 1, 1, 0.6f);
        Place(walletHint.rectTransform, new Vector2(0, -347), new Vector2(940, 30));
        walletRoot.SetActive(false);
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private void PlayUiSound(AudioClip clip, float volume = 0.8f)
    {
        if (clip != null && uiAudio != null) uiAudio.PlayOneShot(clip, volume);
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

        // selecionado pisca de leve na borda (sem mudar de tamanho, para não sair da moldura)
        float glow = 0.75f + Mathf.Sin(Time.unscaledTime * 6f) * 0.25f;
        walletSlots[walletIndex].color = Color.Lerp(FrameLight, FrameSelected, glow);
    }

    private bool CanOpenWallet()
    {
        if (!objectiveVisible) return false;                 // menus / loading
        if (IsDialogueOpen) return false;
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
            walletSlots[i].color = i == walletIndex ? FrameSelected : FrameLight;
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
        if (walletRoot != null) walletRoot.SetActive(false);
        if (coffeeRoot != null) coffeeRoot.SetActive(false);
        if (fadeGroup != null) fadeGroup.alpha = 0f;
        walletPlayerInput = null;
        Time.timeScale = 1f;
    }

    // =================== entrada ===================
    private void UpdateExtras()
    {
        UpdateWallet();
        UpdateCoffeeHud();
    }

    private static PlayerInputReader FindPlayerInput()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        return life != null ? life.input : null;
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
