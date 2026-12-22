using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Seleção de personagem (TCC 3.2.1: André à esquerda, Sofia à direita).
/// Monta a tela em tempo de execução sobre o fundo da cena: título, os dois personagens
/// lado a lado em cartões de madeira com o nome numa placa; o escolhido fica em vermelho, com
/// contorno branco, um losango em cima e a animação de idle de lado. Nenhuma tecla aparece na tela.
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
        public Image back;
        public GameObject outline;
        public Sprite[] idle;
    }

    private Card andre, sofia;
    private RectTransform arrow;
    private int selected = -1;        // -1 = André, 1 = Sofia
    private bool choosing;
    private float chooseTime;
    private Vector2 lastMouse;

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
        MainMenuSkin.FitCanvas(canvas);

        // Os painéis antigos (brilho roxo deslizando) dão lugar aos cartões
        foreach (CanvasGroup g in new[] { rightImageCanvasGroup, leftImageCanvasGroup })
            if (g != null) g.alpha = 1f;
        foreach (RectTransform panel in new[] { imageRight, imageLeft })
        {
            if (panel == null) continue;
            Image glow = panel.GetComponent<Image>();
            if (glow != null) glow.enabled = false;
        }

        andre = BuildCard(canvasRt, andreSprite, "André", "Andre", -300f);
        sofia = BuildCard(canvasRt, sofiaSprite, "Sofia", "Sofia", 300f);

        UiKit.OrnamentTitle(canvasRt, "Escolha seu personagem", new Vector2(0, 390), 56, UiKit.Gold2, 200);

        // Losango em cima do cartão escolhido
        arrow = UiKit.Diamond(canvasRt, Vector2.zero, 56).rectTransform;

        TextMeshProUGUI version = UiKit.Text(canvasRt, "versão " + Application.version, 24, UiKit.Muted, TextAlignmentOptions.BottomRight);
        UiKit.Place(version.rectTransform, new Vector2(-40, 30), new Vector2(400, 40), new Vector2(1, 0), new Vector2(1, 0));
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
        Place(c.root, new Vector2(x, -20), new Vector2(460, 600));
        c.back = UiKit.Background(c.root, UiKit.Wood);
        UiKit.Frame(c.root, UiKit.Gold);
        RectTransform sel = UiKit.Stretch(UiKit.Rect("Selecao", c.root));
        UiKit.Outline(sel, Color.white);
        c.outline = sel.gameObject;
        c.idle = IdleFrames(id);

        if (sprite != null)
        {
            // Reaproveita o desenho da cena, centralizado no cartão e sem distorcer o pixel art
            c.image = sprite;
            c.sprite = sprite.rectTransform;
            c.sprite.SetParent(c.root, false);
            c.sprite.anchorMin = c.sprite.anchorMax = c.sprite.pivot = new Vector2(0.5f, 0.5f);
            c.sprite.anchoredPosition = new Vector2(0, -2);
            c.sprite.sizeDelta = new Vector2(620, 620);
            sprite.preserveAspect = true;
            // Os dois olham para o meio da tela (o desenho de lado olha para a direita)
            c.sprite.localScale = new Vector3(x > 0 ? -1f : 1f, 1f, 1f);
            if (c.idle.Length > 0) sprite.sprite = c.idle[0];
        }

        RectTransform plate = UiKit.Panel("Placa", c.root, new Vector2(0, -222), new Vector2(300, 84), UiKit.Wood2);
        c.label = Text(plate, displayName, 44, UiKit.Cream);
        UiKit.Stretch(c.label.rectTransform);
        return c;
    }

    /// <summary>Quadros da animação de idle de lado (a linha de 48x48 em y = 384 da folha do personagem).</summary>
    private static Sprite[] IdleFrames(string id)
    {
        var list = new System.Collections.Generic.List<Sprite>();
        foreach (Sprite s in Resources.LoadAll<Sprite>("Sprites/Players/" + id))
            if (Mathf.Approximately(s.rect.y, 384f) && Mathf.Approximately(s.rect.height, 48f)) list.Add(s);
        list.Sort((a, b) => a.rect.x.CompareTo(b.rect.x));
        return list.ToArray();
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

        Animate(andre, selected < 0);
        Animate(sofia, selected > 0);

        Card current = selected < 0 ? andre : sofia;
        arrow.anchoredPosition = current.root.anchoredPosition + new Vector2(0, 300f * current.scale);

        if (ConfirmPressed(mouseOverSelected))
        {
            choosing = true;
            chooseTime = Time.unscaledTime;
            current.label.text = current.label.text.ToUpper();
        }
    }

    private void Animate(Card c, bool on)
    {
        float target = on ? 1f : 0.96f;
        c.scale = Mathf.Lerp(c.scale, target, Time.unscaledDeltaTime * 10f);
        c.root.localScale = Vector3.one * c.scale;
        c.back.color = on ? UiKit.Red : UiKit.Alpha(UiKit.Wood, 0.8f);
        if (c.outline.activeSelf != on) c.outline.SetActive(on);
        float tint = on ? 1f : 0.55f;
        if (c.image != null)
        {
            c.image.color = new Color(tint, tint, tint, 1f);
            // Só o escolhido anima (idle de lado, 12 quadros por segundo, como no jogo)
            if (c.idle.Length > 0) c.image.sprite = c.idle[on ? (int)(Time.unscaledTime * 12f) % c.idle.Length : 0];
        }
        c.label.color = on ? UiKit.Gold2 : UiKit.Muted;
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


    private void Load(string playerName)
    {
        SaveManager.SavePlayerData(new PlayerData(playerName, false));
        // Jogo novo: zera chefes derrotados / itens e o estado de spawn.
        GameProgress.ResetProgress();
        ProgressionManager.ResetSession();
        Loader.Load(Loader.Scene.FirstFloor);
    }
}
