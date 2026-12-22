using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Peças da interface nova (madeira, pergaminho e dourado), feitas só com os sprites que já
/// existem: a moldura dupla do toast_button pintada de dourado, o losango das missões (QuestIcon),
/// o quadro do HudItem e o círculo do hud_background com a paleta trocada. O resto é cor lisa.
/// </summary>
public static class UiKit
{
    public static readonly Color Wood = Rgb(34, 21, 14);
    public static readonly Color Wood2 = Rgb(58, 36, 24);
    public static readonly Color Red = Rgb(112, 44, 30);
    public static readonly Color Gold = Rgb(232, 184, 90);
    public static readonly Color Gold2 = Rgb(255, 219, 140);
    public static readonly Color Cream = Rgb(246, 234, 210);
    public static readonly Color Muted = Rgb(200, 178, 140);
    public static readonly Color Faded = Rgb(150, 130, 105);
    public static readonly Color Parchment = Rgb(233, 211, 163);
    public static readonly Color Ink = Rgb(58, 36, 20);
    public static readonly Color Orange = Rgb(240, 138, 28);
    public static readonly Color Green = Rgb(160, 228, 150);

    /// <summary>1 pixel dos sprites das molduras = 4 unidades do Canvas (1920x1080).</summary>
    public const float Px = 4f;

    private static Sprite frame, slot, diamond, circle, white;

    public static Color Rgb(int r, int g, int b, int a = 255) => new Color(r / 255f, g / 255f, b / 255f, a / 255f);
    public static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    // ------------------------------------------------------------------ sprites

    /// <summary>Moldura dupla do toast_button (9-slice).</summary>
    public static Sprite FrameSprite => frame != null ? frame : (frame = Crop("Sprites/Hud/toast_button", new Rect(45, 11, 150, 52), 4));
    /// <summary>Quadro arredondado do HudItem (9-slice).</summary>
    public static Sprite SlotSprite => slot != null ? slot : (slot = Crop("Sprites/Hud/HudItem", new Rect(3, 3, 25, 24), 4));
    /// <summary>O losango das missões.</summary>
    public static Sprite DiamondSprite => diamond != null ? diamond : (diamond = Resources.Load<Sprite>("Sprites/Hud/QuestIcon"));

    public static Sprite White
    {
        get
        {
            if (white != null) return white;
            Texture2D t = new Texture2D(2, 2) { filterMode = FilterMode.Point };
            t.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            t.Apply();
            return white = Sprite.Create(t, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>
    /// Círculo do hud_background (o do retrato) com contorno dourado e miolo de madeira. No sprite
    /// a barra encosta no lado direito dele, então o lado esquerdo é espelhado para fechar o círculo.
    /// </summary>
    public static Sprite CircleSprite
    {
        get
        {
            if (circle != null) return circle;
            Texture2D src = Resources.Load<Texture2D>("Sprites/Hud/hud_background");
            if (src == null) return White;
            Color[] px = ReadPixels(src);
            const int x0 = 5, top = 5, size = 17, center = 8; // círculo de 17x17 a partir de (5,5), de cima
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int sx = x0 + (x <= center ? x : 2 * center - x);
                    int sy = src.height - 1 - (top + y); // de cima para baixo -> coordenada da textura
                    Color c = px[sy * src.width + sx];
                    Color o = c.a < 0.1f ? Color.clear : (c.r + c.g + c.b) < 0.25f ? Gold : Wood2;
                    tex.SetPixel(x, size - 1 - y, o);
                }
            tex.Apply();
            return circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>Lê os pixels de uma textura mesmo sem "Read/Write" ligado na importação.</summary>
    public static Color[] ReadPixels(Texture2D src)
    {
        RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(src, rt);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
        copy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        Color[] px = copy.GetPixels();
        Object.Destroy(copy);
        return px;
    }

    public static Sprite Crop(string path, Rect rect, float border)
    {
        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex == null) return null;
        return Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    // ------------------------------------------------------------------ construção

    public static RectTransform Rect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    /// <summary>Retângulo no ponto dado (âncora e pivô no centro do pai, salvo indicação).</summary>
    public static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size, Vector2? anchor = null, Vector2? pivot = null)
    {
        rt.anchorMin = rt.anchorMax = anchor ?? new Vector2(0.5f, 0.5f);
        rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    public static Image Fill(RectTransform rt, Color color)
    {
        Image img = rt.gameObject.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        img.sprite = White;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Moldura dourada dupla (só a borda) cobrindo o retângulo todo.</summary>
    public static Image Frame(RectTransform parent, Color color, float scale = Px, Sprite sprite = null)
    {
        RectTransform rt = Stretch(Rect("Moldura", parent));
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite != null ? sprite : FrameSprite;
        img.type = Image.Type.Sliced;
        img.fillCenter = false;
        img.pixelsPerUnitMultiplier = 1f / scale;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Painel: fundo de cor (um pouco para dentro) e a moldura dourada por cima.</summary>
    public static RectTransform Panel(string name, Transform parent, Vector2 pos, Vector2 size, Color fill, Vector2? anchor = null, Vector2? pivot = null)
    {
        RectTransform rt = Place(Rect(name, parent), pos, size, anchor, pivot);
        Background(rt, fill);
        Frame(rt, Gold);
        return rt;
    }

    /// <summary>Fundo de cor de um painel (fica atrás de tudo dele).</summary>
    public static Image Background(RectTransform panel, Color fill)
    {
        RectTransform bg = Stretch(Rect("Fundo", panel), 2 * Px);
        bg.SetAsFirstSibling();
        return Fill(bg, fill);
    }

    public static TextMeshProUGUI Text(Transform parent, string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        RectTransform rt = Rect("Texto", parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = GameFont.Asset;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.enableWordWrapping = true;
        t.raycastTarget = false;
        return t;
    }

    public static Image Diamond(Transform parent, Vector2 pos, float size = 40f)
    {
        RectTransform rt = Place(Rect("Losango", parent), pos, new Vector2(size, size));
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = DiamondSprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    public static Image Line(Transform parent, Vector2 pos, float width, Color color, float thickness = 3f)
    {
        RectTransform rt = Place(Rect("Linha", parent), pos, new Vector2(width, thickness));
        return Fill(rt, color);
    }

    /// <summary>Título com um losango de cada lado e linhas douradas saindo dele.</summary>
    public static TextMeshProUGUI OrnamentTitle(Transform parent, string title, Vector2 pos, float size, Color color, float line)
    {
        RectTransform root = Place(Rect("Titulo", parent), pos, new Vector2(10, size * 1.4f));
        TextMeshProUGUI t = Text(root, title, size, color);
        t.enableWordWrapping = false;
        float d = size * 0.9f;   // o losango ocupa só o meio do sprite (16 px com 3 de margem)
        OrnamentLayout layout = root.gameObject.AddComponent<OrnamentLayout>();
        layout.text = t;
        layout.size = size;
        layout.line = line;
        layout.leftDiamond = Diamond(root, Vector2.zero, d).rectTransform;
        layout.rightDiamond = Diamond(root, Vector2.zero, d).rectTransform;
        if (line > 0f)
        {
            layout.leftLine = Line(root, Vector2.zero, line, Gold).rectTransform;
            layout.rightLine = Line(root, Vector2.zero, line, Gold).rectTransform;
        }
        layout.Apply();
        return t;
    }

    /// <summary>Círculo de madeira com contorno dourado e um ícone dentro.</summary>
    public static Image Circle(Transform parent, Vector2 pos, float diameter, Sprite icon, float iconSize)
    {
        RectTransform rt = Place(Rect("Circulo", parent), pos, new Vector2(diameter, diameter));
        Image back = rt.gameObject.AddComponent<Image>();
        back.sprite = CircleSprite;
        back.raycastTarget = false;
        if (icon == null) return back;
        RectTransform ir = Place(Rect("Icone", rt), Vector2.zero, new Vector2(iconSize, iconSize));
        Image img = ir.gameObject.AddComponent<Image>();
        img.sprite = icon;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Retângulo de seleção (contorno branco) em volta de um item escolhido.</summary>
    public static Image Outline(RectTransform target, Color color, float thickness = 3f, float grow = 5f)
    {
        RectTransform rt = Rect("Selecao", target);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-grow, -grow);
        rt.offsetMax = new Vector2(grow, grow);
        Outline4(rt, color, thickness);
        return rt.GetComponent<Image>();
    }

    private static void Outline4(RectTransform rt, Color color, float t)
    {
        foreach (var (min, max, offMin, offMax) in new[]
        {
            (new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -t), Vector2.zero),
            (new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, t)),
            (new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(t, 0)),
            (new Vector2(1, 0), new Vector2(1, 1), new Vector2(-t, 0), Vector2.zero),
        })
        {
            RectTransform side = Rect("Borda", rt);
            side.anchorMin = min;
            side.anchorMax = max;
            side.offsetMin = offMin;
            side.offsetMax = offMax;
            Fill(side, color);
        }
    }

    /// <summary>Barra horizontal (trilho escuro com borda dourada e preenchimento laranja).</summary>
    public static Image Bar(Transform parent, Vector2 pos, Vector2 size, out RectTransform fill)
    {
        RectTransform rt = Place(Rect("Barra", parent), pos, size);
        Image border = Fill(rt, Gold);
        RectTransform track = Stretch(Rect("Trilho", rt), 2f);
        Fill(track, Wood);
        fill = Rect("Valor", track);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(1f, 1f);
        fill.offsetMin = new Vector2(2, 2);
        fill.offsetMax = new Vector2(-2, -2);
        Fill(fill, Orange);
        return border;
    }

    public static void SetBar(RectTransform fill, float value)
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
    }
}

/// <summary>Mantém os losangos e as linhas encostados no texto do título, pela largura real dele.</summary>
public class OrnamentLayout : MonoBehaviour
{
    public TMP_Text text;
    public float size, line;
    public RectTransform leftDiamond, rightDiamond, leftLine, rightLine;
    private float width = -1f;

    public void Apply()
    {
        if (text == null) return;
        text.ForceMeshUpdate();
        float w = text.textBounds.size.x;
        if (w <= 0f) w = text.GetPreferredValues(text.text).x;
        if (Mathf.Abs(w - width) < 0.5f) return;
        width = w;
        text.rectTransform.sizeDelta = new Vector2(w + 10, size * 1.4f);
        float d = leftDiamond.sizeDelta.x, gap = d + 6f;
        leftDiamond.anchoredPosition = new Vector2(-w / 2 - gap / 2, 0);
        rightDiamond.anchoredPosition = new Vector2(w / 2 + gap / 2, 0);
        if (leftLine != null)
        {
            leftLine.anchoredPosition = new Vector2(-w / 2 - gap - line / 2, 0);
            rightLine.anchoredPosition = new Vector2(w / 2 + gap + line / 2, 0);
        }
    }

    private void LateUpdate() => Apply();
}
