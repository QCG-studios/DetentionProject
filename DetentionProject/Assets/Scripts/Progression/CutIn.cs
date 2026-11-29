using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cut-in: uma folha de caderno se rasga na tela e mostra o rosto do outro personagem em close
/// (o próprio retrato do HUD, ampliado). Toca quando ele vem ajudar na luta contra o Diretor.
/// A faixa é pixel art (480x150): 1 pixel dela = 4 unidades do Canvas.
/// </summary>
public class CutIn : MonoBehaviour
{
    private const float Pixel = 4f;
    private const float Width = 480f * Pixel, Height = 150f * Pixel;
    private const float PortraitPixel = 13f * Pixel; // cada pixel do retrato (14x14)
    private const float OpenTime = 0.14f, HoldTime = 0.95f, CloseTime = 0.12f;

    private static CutIn instance;
    public static bool IsPlaying => instance != null && instance.root != null && instance.root.gameObject.activeSelf;

    private RectTransform root, portrait;
    private readonly RectTransform[] lines = new RectTransform[2];
    private readonly Image[] lineImages = new Image[2];
    private Image portraitImage;

    /// <param name="character">"Andre" ou "Sofia".</param>
    public static IEnumerator Play(string character)
    {
        if (instance == null)
        {
            GameObject go = new GameObject("[CutIn]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CutIn>();
            instance.Build();
        }
        return instance.Run(character);
    }

    public static void Hide()
    {
        if (instance != null && instance.root != null) instance.root.gameObject.SetActive(false);
    }

    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 490; // abaixo do fade e dos menus do GameUI
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0f;

        root = Child("Faixa", transform, new Vector2(Width, Height));
        RectTransform window = Child("Janela", root, new Vector2(Width, Height));
        Image mask = AddImage(window, Resources.Load<Sprite>("Sprites/Hud/CutIn/cutin_mask"));
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        for (int i = 0; i < 2; i++)
        {
            lines[i] = Child("Riscos", window, new Vector2(Width, Height));
            lineImages[i] = AddImage(lines[i], null);
        }
        portrait = Child("Rosto", window, Vector2.one * (14f * PortraitPixel));
        portraitImage = AddImage(portrait, null);

        AddImage(Child("Papel", root, new Vector2(Width, Height)), Resources.Load<Sprite>("Sprites/Hud/CutIn/cutin_paper"));
        root.gameObject.SetActive(false);
    }

    private static RectTransform Child(string name, Transform parent, Vector2 size)
    {
        RectTransform rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = size;
        return rt;
    }

    private static Image AddImage(RectTransform rt, Sprite sprite)
    {
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private IEnumerator Run(string character)
    {
        Sprite strip = Resources.Load<Sprite>("Sprites/Hud/CutIn/cutin_lines_" + character);
        foreach (Image l in lineImages) l.sprite = strip;
        string portraitName = character == "Sofia" ? "characters_1" : "characters_0";
        foreach (Sprite s in Resources.LoadAll<Sprite>("Sprites/Hud/hud_chracters"))
            if (s.name == portraitName) portraitImage.sprite = s;

        ProgressionAssets sfx = ProgressionAssets.Instance;
        if (sfx != null) GameSfx.Play(sfx.cutInSound, 0.9f);

        root.gameObject.SetActive(true);
        float total = OpenTime + HoldTime + CloseTime;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            // Abre num estalo (passa um pouco do tamanho), segura e fecha
            float open = t < OpenTime ? Mathf.SmoothStep(0f, 1.12f, t / OpenTime)
                       : t < OpenTime + 0.08f ? Mathf.Lerp(1.12f, 1f, (t - OpenTime) / 0.08f)
                       : Mathf.Clamp01((total - t) / CloseTime);
            root.localScale = new Vector3(1f, open, 1f);

            float scroll = Mathf.Repeat(t * 3400f, Width);
            lines[0].anchoredPosition = Snap(-scroll, 0f);
            lines[1].anchoredPosition = Snap(Width - scroll, 0f);

            float slide = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.32f), 3f);
            // Rosto: entra da esquerda e depois só desliza devagar; a altura deixa os olhos no meio da faixa
            portrait.anchoredPosition = Snap(Mathf.Lerp(-1300f, -20f, slide) + t * 45f, 40f);
            yield return null;
        }
        root.gameObject.SetActive(false);
    }

    private static Vector2 Snap(float x, float y) => new Vector2(Mathf.Round(x / Pixel) * Pixel, Mathf.Round(y / Pixel) * Pixel);
}
