using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Seleção de personagem (TCC 3.2.1: André à esquerda, Sofia à direita).
/// Monta a tela em tempo de execução sobre o fundo da cena: título, os dois personagens
/// lado a lado com o nome, seta e destaque no escolhido e as teclas na parte de baixo.
/// Teclado (A/D, setas), controle (analógico/D-pad) e mouse (passar por cima e clicar).
/// </summary>
public class SelectionsManager : MonoBehaviour
{
    // Referências da cena (painéis antigos com o brilho roxo): o desenho de cada personagem está neles
    public RectTransform imageRight;
    public RectTransform imageLeft;
    public CanvasGroup rightImageCanvasGroup;
    public CanvasGroup leftImageCanvasGroup;
    public float moveDistance = 200f;
    public float transitionSpeed = 5f;
    public float fadeSpeed = 2f;

    private static readonly Color Highlight = new Color(1f, 0.85f, 0.35f);
    private static readonly Color Dim = new Color(0.55f, 0.55f, 0.7f);

    private class Card
    {
        public string id;          // nome salvo no PlayerData
        public RectTransform root; // agrupa desenho + nome
        public RectTransform sprite;
        public Image image;
        public TextMeshProUGUI label;
        public float scale = 1f;
    }

    private Card andre, sofia;
    private RectTransform arrow;
    private TextMeshProUGUI hint;
    private int selected = -1;        // -1 = André, 1 = Sofia
    private bool choosing;
    private float chooseTime;
    private Vector2 lastMouse;
    private bool lastGamepad;

    private void Start()
    {
        // Canvas desta cena (o dos desenhos dos personagens). Não pode ser "qualquer Canvas":
        // o do HUD (GameUI) sobrevive à troca de cena, e tudo criado nele aparecia no menu ao voltar.
        Image andreSprite = FindSprite("Andr"), sofiaSprite = FindSprite("Sofia");
        Canvas canvas = andreSprite != null ? andreSprite.canvas.rootCanvas : null;
        if (canvas == null)
            foreach (Canvas c in FindObjectsOfType<Canvas>())
                if (c.gameObject.scene == gameObject.scene && c.isRootCanvas) { canvas = c; break; }
        if (canvas == null) { enabled = false; return; }
        RectTransform canvasRt = canvas.transform as RectTransform;

        // Os painéis antigos (brilho roxo deslizando) dão lugar aos cartões
        foreach (CanvasGroup g in new[] { rightImageCanvasGroup, leftImageCanvasGroup })
            if (g != null) g.alpha = 1f;
        foreach (RectTransform panel in new[] { imageRight, imageLeft })
        {
            if (panel == null) continue;
            Image glow = panel.GetComponent<Image>();
            if (glow != null) glow.enabled = false;
        }

        andre = BuildCard(canvasRt, andreSprite, "André", "Andre", -380f);
        sofia = BuildCard(canvasRt, sofiaSprite, "Sofia", "Sofia", 380f);

        TextMeshProUGUI title = Text(canvasRt, "Escolha seu personagem", 64, Highlight);
        Place(title.rectTransform, new Vector2(0, 360), new Vector2(1400, 100));

        // Seta apontando para o escolhido (triângulo em pixel art; a fonte não tem o caractere)
        GameObject arrowGo = new GameObject("Seta", typeof(RectTransform));
        arrow = arrowGo.GetComponent<RectTransform>();
        arrow.SetParent(canvasRt, false);
        Place(arrow, Vector2.zero, new Vector2(56, 40));
        Image arrowImg = arrowGo.AddComponent<Image>();
        arrowImg.sprite = ArrowSprite();
        arrowImg.color = Highlight;
        arrowImg.raycastTarget = false;

        hint = Text(canvasRt, "", 30, new Color(1f, 1f, 1f, 0.8f));
        Place(hint.rectTransform, new Vector2(0, -420), new Vector2(1700, 60));
        UpdateHint();
    }

    private static Sprite ArrowSprite()
    {
        const int w = 14, h = 10;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // ponta para baixo: a linha y=0 é a de baixo
                float half = (y + 1) * (w / 2f) / h;
                bool on = Mathf.Abs(x + 0.5f - w / 2f) <= half;
                tex.SetPixel(x, y, on ? Color.white : Color.clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
    }

    private Image FindSprite(string nameStart)
    {
        foreach (Image img in FindObjectsOfType<Image>(true))
            if (img.gameObject.scene == gameObject.scene && img.name.StartsWith(nameStart) && img.name.EndsWith("_spr")) return img;
        return null;
    }

    private Card BuildCard(RectTransform canvas, Image sprite, string displayName, string id, float x)
    {
        Card c = new Card { id = id };
        GameObject root = new GameObject(displayName + " (cartão)", typeof(RectTransform));
        c.root = root.GetComponent<RectTransform>();
        c.root.SetParent(canvas, false);
        Place(c.root, new Vector2(x, 20), new Vector2(420, 520));

        if (sprite != null)
        {
            // Reaproveita o desenho da cena, centralizado no cartão e sem distorcer o pixel art
            c.image = sprite;
            c.sprite = sprite.rectTransform;
            c.sprite.SetParent(c.root, false);
            c.sprite.anchorMin = c.sprite.anchorMax = c.sprite.pivot = new Vector2(0.5f, 0.5f);
            c.sprite.anchoredPosition = new Vector2(0, 40);
            c.sprite.sizeDelta = new Vector2(360, 360);
            sprite.preserveAspect = true;
        }

        c.label = Text(c.root, displayName, 52, Color.white);
        Place(c.label.rectTransform, new Vector2(0, -150), new Vector2(420, 80));
        return c;
    }

    private TextMeshProUGUI Text(RectTransform parent, string text, float size, Color color)
    {
        GameObject go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.font = GameFont.Asset;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    private static void Place(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private void Update()
    {
        if (andre == null || sofia == null) return;

        if (choosing)
        {
            // Pequeno "pop" no escolhido antes de carregar
            Card chosen = selected < 0 ? andre : sofia;
            float k = (Time.unscaledTime - chooseTime) / 0.35f;
            chosen.root.localScale = Vector3.one * (1.15f + Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * 0.15f);
            if (k >= 1f) { enabled = false; Load(chosen.id); }
            return;
        }

        if (BackPressed())
        {
            enabled = false;
            Loader.Load(Loader.Scene.MainMenu);
            return;
        }

        ReadSelection(out bool mouseOverSelected);
        if (lastGamepad != GamepadSupport.UsingGamepad) UpdateHint();

        Animate(andre, selected < 0);
        Animate(sofia, selected > 0);

        Card current = selected < 0 ? andre : sofia;
        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 8f;
        arrow.anchoredPosition = current.root.anchoredPosition + new Vector2(0, 270 + bob);

        if (ConfirmPressed(mouseOverSelected))
        {
            choosing = true;
            chooseTime = Time.unscaledTime;
            current.label.text = current.label.text.ToUpper();
        }
    }

    private void Animate(Card c, bool on)
    {
        float target = on ? 1.15f : 0.9f;
        c.scale = Mathf.Lerp(c.scale, target, Time.unscaledDeltaTime * 10f);
        c.root.localScale = Vector3.one * c.scale;
        Color tint = on ? Color.white : Dim;
        if (c.image != null) c.image.color = Color.Lerp(c.image.color, new Color(tint.r, tint.g, tint.b, on ? 1f : 0.55f), Time.unscaledDeltaTime * 10f);
        c.label.color = Color.Lerp(c.label.color, on ? Highlight : new Color(Dim.r, Dim.g, Dim.b, 0.8f), Time.unscaledDeltaTime * 10f);
        if (c.sprite != null)
        {
            // O escolhido "respira" (sobe e desce de leve)
            float y = on ? 40 + Mathf.Sin(Time.unscaledTime * 3f) * 6f : 40;
            c.sprite.anchoredPosition = new Vector2(0, Mathf.Lerp(c.sprite.anchoredPosition.y, y, Time.unscaledDeltaTime * 12f));
        }
    }

    /// <summary>Teclado/controle trocam com esquerda/direita; o mouse escolhe o cartão em que está por cima.</summary>
    private void ReadSelection(out bool mouseOverSelected)
    {
        mouseOverSelected = false;
        Gamepad g = Gamepad.current;
        Keyboard k = Keyboard.current;
        Mouse m = Mouse.current;

        if (k != null)
        {
            if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) selected = -1;
            if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame) selected = 1;
        }
        if (g != null)
        {
            float x = g.leftStick.ReadValue().x + g.dpad.ReadValue().x;
            if (x < -0.5f) selected = -1;
            if (x > 0.5f) selected = 1;
        }
        if (m != null)
        {
            Vector2 pos = m.position.ReadValue();
            bool moved = (pos - lastMouse).sqrMagnitude > 4f;
            lastMouse = pos;
            int over = Over(andre, pos) ? -1 : Over(sofia, pos) ? 1 : 0;
            if (over != 0 && moved) selected = over;
            mouseOverSelected = over != 0 && over == selected;
        }
    }

    private static bool Over(Card c, Vector2 screen) =>
        RectTransformUtility.RectangleContainsScreenPoint(c.root, screen, null);

    private bool ConfirmPressed(bool mouseOverSelected)
    {
        Mouse m = Mouse.current;
        if (m != null && m.leftButton.wasPressedThisFrame && mouseOverSelected) return true;
        Keyboard k = Keyboard.current;
        if (k != null && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame)) return true;
        Gamepad g = Gamepad.current;
        return g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame);
    }

    private static bool BackPressed()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame) return true;
        Gamepad g = Gamepad.current;
        return g != null && g.buttonEast.wasPressedThisFrame;
    }

    private void UpdateHint()
    {
        lastGamepad = GamepadSupport.UsingGamepad;
        hint.text = GamepadSupport.Prompt(
            "A / D ou setas: escolher     Enter ou clique: confirmar     Esc: voltar",
            $"Analógico: escolher     {GamepadSupport.South}: confirmar     {GamepadSupport.East}: voltar");
    }

    private void Load(string playerName)
    {
        SaveManager.SavePlayerData(new PlayerData(playerName, false));
        // Jogo novo: zera chefes derrotados / itens e o estado de spawn.
        GameProgress.ResetProgress();
        ProgressionManager.ResetSession();
        Loader.Load(Loader.Scene.FirstFloor);
    }
}
