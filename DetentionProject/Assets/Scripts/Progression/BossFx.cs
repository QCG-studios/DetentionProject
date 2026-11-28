using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Efeitos visuais dos chefes feitos por código (não há arte própria para eles):
/// círculos de aviso no chão, poeira, lascas de pedra, ondas de choque e luzes.
/// Os sprites são gerados uma vez e reaproveitados.
/// </summary>
public static class BossFx
{
    /// <summary>Acima do chão e dos tapetes, abaixo de paredes, objetos e personagens.</summary>
    public const string GroundLayer = "Default";
    /// <summary>Acima de tudo (pedras caindo do teto).</summary>
    public const string AirLayer = "WallFrame";

    public static readonly Color DustColor = new Color(0.66f, 0.6f, 0.54f, 0.85f);

    private static Sprite disc, ring, softDisc, pixel, star;

    /// <summary>Círculo cheio de 1 unidade de diâmetro.</summary>
    public static Sprite Disc => disc != null ? disc : (disc = MakeCircle(80, 0f, false));
    /// <summary>Contorno de círculo de 1 unidade de diâmetro.</summary>
    public static Sprite Ring => ring != null ? ring : (ring = MakeCircle(80, 4f, false));
    /// <summary>Círculo com borda suave (sombras, poeira).</summary>
    public static Sprite SoftDisc => softDisc != null ? softDisc : (softDisc = MakeCircle(32, 0f, true));
    /// <summary>Quadrado branco de 1x1 unidade (faixas e linhas).</summary>
    public static Sprite Pixel
    {
        get
        {
            if (pixel != null) return pixel;
            Texture2D tex = NewTexture(4, 4);
            Color32[] px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            return pixel = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }
    }
    /// <summary>Estrelinha de tontura (pixel art 5x5).</summary>
    public static Sprite Star
    {
        get
        {
            if (star != null) return star;
            string[] rows = { "..#..", ".###.", "#####", ".###.", "..#.." };
            Texture2D tex = NewTexture(5, 5);
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 5; x++)
                    tex.SetPixel(x, 4 - y, rows[y][x] == '#' ? Color.white : Color.clear);
            tex.Apply();
            return star = Sprite.Create(tex, new Rect(0, 0, 5, 5), new Vector2(0.5f, 0.5f), 16f);
        }
    }

    private static Texture2D NewTexture(int w, int h)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
    }

    /// <param name="ringPixels">0 = círculo cheio; senão, espessura do contorno em pixels.</param>
    private static Sprite MakeCircle(int size, float ringPixels, bool soft)
    {
        Texture2D tex = NewTexture(size, size);
        float r = size * 0.5f;
        Color32[] px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a;
                if (soft) a = Mathf.Pow(Mathf.Clamp01(1f - d / r), 1.4f);
                else if (ringPixels > 0f) a = d <= r && d >= r - ringPixels ? 1f : 0f;
                else a = d <= r ? 1f : 0f;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    /// <summary>Cria um objeto com SpriteRenderer.</summary>
    public static SpriteRenderer MakeSprite(string name, Sprite sprite, Vector3 position, Color color,
                                            string sortingLayer, int order, Transform parent = null)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(position.x, position.y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>Luz 2D pontual (começa com a intensidade dada).</summary>
    public static Light2D AddLight(GameObject go, Color color, float intensity, float radius)
    {
        Light2D light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightOuterRadius = radius;
        light.pointLightInnerRadius = radius * 0.15f;
        return light;
    }

    private static BossFxParticle Particle(Sprite sprite, Vector3 position, Color color, string layer, int order,
                                           float lifetime, Vector3 startScale, Vector3 endScale)
    {
        SpriteRenderer sr = MakeSprite("Fx", sprite, position, color, layer, order);
        BossFxParticle p = sr.gameObject.AddComponent<BossFxParticle>();
        p.lifetime = lifetime;
        p.startScale = startScale;
        p.endScale = endScale;
        sr.transform.localScale = startScale;
        return p;
    }

    /// <summary>Nuvem de poeira saindo de um ponto.</summary>
    public static void Dust(Vector3 position, int count, float spread, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Vector3 p = position + (Vector3)(dir * Random.Range(0f, spread));
            float size = Random.Range(0.35f, 0.75f);
            BossFxParticle part = Particle(SoftDisc, p, DustColor, GroundLayer, 510, Random.Range(0.45f, 0.8f),
                                           Vector3.one * size, Vector3.one * size * 2.2f);
            part.velocity = dir * speed * Random.Range(0.5f, 1f) + Vector2.up * 0.4f;
            part.drag = 4f;
            part.fadeStart = 0.2f;
        }
    }

    /// <summary>Lascas de pedra pulando num arco.</summary>
    public static void Chips(Vector3 position, int count, float speed, Sprite rock)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Sprite s = rock != null ? rock : Pixel;
            float size = rock != null ? Random.Range(0.25f, 0.45f) : Random.Range(0.12f, 0.22f);
            Color c = rock != null ? Color.white : new Color(0.5f, 0.5f, 0.55f);
            BossFxParticle part = Particle(s, position, c, AirLayer, 20, Random.Range(0.5f, 0.75f),
                                           Vector3.one * size, Vector3.one * size * 0.8f);
            part.velocity = dir * speed * Random.Range(0.5f, 1f);
            part.drag = 1.5f;
            part.jump = Random.Range(3f, 6f);
            part.gravity = 22f;
            part.spin = Random.Range(-540f, 540f);
            part.fadeStart = 0.7f;
        }
    }

    /// <summary>Anel que se expande e some (impacto no chão).</summary>
    public static void Shockwave(Vector3 position, float radius, Color color, float duration)
    {
        BossFxParticle p = Particle(Ring, position, color, GroundLayer, 512, duration,
                                    Vector3.one * radius * 0.4f, Vector3.one * radius * 2f);
        p.drag = 0f;
        p.fadeStart = 0f;
    }

    /// <summary>Marca escura no chão que some devagar (rachadura do golpe).</summary>
    public static void Scorch(Vector3 position, float radius, float duration)
    {
        BossFxParticle p = Particle(SoftDisc, position, new Color(0.08f, 0.06f, 0.05f, 0.6f), GroundLayer, 499,
                                    duration, Vector3.one * radius * 1.7f, Vector3.one * radius * 1.8f);
        p.fadeStart = 0.35f;
    }
}
