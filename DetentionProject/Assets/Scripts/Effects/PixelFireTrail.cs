using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rastro de fogo pixelado: cada partícula é um quadrado de pixels inteiros, preso à grade de
/// 1/16 (a mesma dos sprites), com paleta em degraus, e é carregada pelo campo de curl noise
/// (CurlNoise), então o rastro se enrola em redemoinhos em vez de só esmaecer.
/// Fica no mundo: continua se movendo e queimando depois que a bola de fogo some.
/// </summary>
public class PixelFireTrail : MonoBehaviour
{
    private const float Ppu = 16f;

    private struct Pixel
    {
        public Vector2 position, velocity;
        public float age, life, size, swirl;
    }

    // Do mais quente ao mais frio; sem meio-termo entre as cores
    private static readonly (float until, Color32 color)[] Palette =
    {
        (0.12f, new Color32(255, 250, 205, 255)),
        (0.30f, new Color32(255, 214, 84, 255)),
        (0.50f, new Color32(255, 148, 38, 255)),
        (0.70f, new Color32(226, 78, 26, 255)),
        (0.87f, new Color32(146, 36, 28, 255)),
        (1.01f, new Color32(70, 28, 32, 255)),
    };

    public float curlStrength = 3.4f;
    public float curlFrequency = 0.7f;
    public float spacing = 0.04f;      // distância entre pixels emitidos
    public float perSecond = 45f;      // emissão extra com a bola devagar

    private readonly List<Pixel> pixels = new List<Pixel>();
    private Transform source;
    private Vector2 lastPosition;
    private float emitTime;
    private Vector2 fieldOffset;
    private Mesh mesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color32> colors = new List<Color32>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();
    private static Texture2D white;
    private bool manual; // emitido por fora (Spray/Burst) até StopEmitting

    public int Count => pixels.Count;

    /// <summary>Cria o rastro usando o material e a camada de uma partícula existente.</summary>
    public static PixelFireTrail Create(string name, ParticleSystemRenderer like, Transform source, SpriteRenderer behind = null)
    {
        PixelFireTrail trail = Build(name, like.sharedMaterial, like.sortingLayerID, like.sortingOrder, source);
        if (behind != null) // o rastro fica atrás da bola
        {
            MeshRenderer r = trail.GetComponent<MeshRenderer>();
            r.sortingLayerID = behind.sortingLayerID;
            r.sortingOrder = behind.sortingOrder - 1;
        }
        return trail;
    }

    /// <summary>Fogo emitido à mão (Spray/Burst); some depois de StopEmitting, quando o último pixel apagar.</summary>
    public static PixelFireTrail Create(string name, Material material, int sortingLayerID, int sortingOrder, UnityEngine.SceneManagement.Scene scene)
    {
        PixelFireTrail trail = Build(name, material, sortingLayerID, sortingOrder, null);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(trail.gameObject, scene);
        trail.manual = true;
        return trail;
    }

    private static PixelFireTrail Build(string name, Material material, int sortingLayerID, int sortingOrder, Transform source)
    {
        GameObject go = new GameObject(name);
        if (source != null) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, source.gameObject.scene);
        PixelFireTrail trail = go.AddComponent<PixelFireTrail>();
        trail.source = source;
        trail.lastPosition = source != null ? (Vector2)source.position : Vector2.zero;
        trail.fieldOffset = new Vector2(Random.Range(0f, 500f), Random.Range(0f, 500f));
        trail.mesh = new Mesh { name = name };
        trail.mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = trail.mesh;

        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.sortingLayerID = sortingLayerID;
        r.sortingOrder = sortingOrder;
        // Quadrado liso: a cor vem do vértice
        if (white == null)
        {
            white = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            white.SetPixel(0, 0, Color.white);
            white.Apply();
        }
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        block.SetTexture("_MainTex", white);
        block.SetTexture("_BaseMap", white);
        r.SetPropertyBlock(block);
        return trail;
    }

    /// <summary>Para de emitir; os pixels que já existem terminam de queimar.</summary>
    public void StopEmitting()
    {
        source = null;
        manual = false;
    }

    /// <summary>Emite um pixel com velocidade própria.</summary>
    public void Spray(Vector2 position, Vector2 velocity, float life, float size, float swirl)
    {
        pixels.Add(new Pixel { position = position, velocity = velocity, life = life, size = size, swirl = swirl });
    }

    /// <summary>Estouro de pixels (impacto).</summary>
    public void Burst(Vector2 position, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            pixels.Add(new Pixel
            {
                position = position,
                velocity = dir * speed * Random.Range(0.35f, 1f),
                life = Random.Range(0.3f, 0.65f),
                size = Random.Range(2f, 5f),
                swirl = Random.Range(0.8f, 1.4f),
            });
        }
    }

    private void Emit(Vector2 position)
    {
        bool ember = Random.value < 0.18f; // brasas: um pixel só, duram mais e se enrolam mais
        pixels.Add(new Pixel
        {
            position = position + Random.insideUnitCircle * (ember ? 0.22f : 0.15f),
            velocity = Random.insideUnitCircle * 0.35f,
            life = ember ? Random.Range(0.9f, 1.4f) : Random.Range(0.55f, 1.1f),
            size = ember ? 1f : Random.Range(2f, 5f),
            swirl = ember ? Random.Range(1.2f, 1.5f) : Random.Range(0.85f, 1.1f),
        });
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (source != null && dt > 0f)
        {
            Vector2 now = source.position;
            float distance = Vector2.Distance(lastPosition, now);
            int steps = Mathf.Min(60, Mathf.FloorToInt(distance / spacing));
            for (int i = 1; i <= steps; i++) Emit(Vector2.Lerp(lastPosition, now, (float)i / steps));
            if (steps > 0) lastPosition = now;
            emitTime += dt * perSecond;
            for (; emitTime >= 1f; emitTime -= 1f) Emit(now);
        }

        Vector2 scroll = fieldOffset + new Vector2(Time.time * 0.35f, Time.time * 0.25f);
        for (int i = pixels.Count - 1; i >= 0; i--)
        {
            Pixel p = pixels[i];
            p.age += dt;
            if (p.age >= p.life) { pixels.RemoveAt(i); continue; }
            float k = p.age / p.life;
            Vector2 curl = CurlNoise.Sample(p.position * curlFrequency + scroll);
            p.velocity *= Mathf.Clamp01(1f - 3f * dt);
            // Nasce colado na bola e vai sendo levado pelo redemoinho
            p.position += (p.velocity + curl * (curlStrength * p.swirl * Mathf.SmoothStep(0.15f, 1f, k * 1.6f)) + new Vector2(0f, 0.35f * k)) * dt;
            pixels[i] = p;
        }

        if (source == null && !manual && pixels.Count == 0) { Destroy(gameObject); return; }
        Rebuild();
    }

    private void Rebuild()
    {
        vertices.Clear(); colors.Clear(); uvs.Clear(); triangles.Clear();
        // Os mais velhos (escuros) primeiro: os quentes ficam por cima
        for (int stage = Palette.Length - 1; stage >= 0; stage--)
        {
            // Espaço de cor linear: a cor do vértice não é convertida pela Unity (saía lavada)
            Color32 color = QualitySettings.activeColorSpace == ColorSpace.Linear ? (Color32)((Color)Palette[stage].color).linear : Palette[stage].color;
            float from = stage == 0 ? -1f : Palette[stage - 1].until;
            foreach (Pixel p in pixels)
            {
                float k = p.age / p.life;
                if (k < from || k >= Palette[stage].until) continue;
                int px = Mathf.Max(1, Mathf.CeilToInt(p.size * (1f - k * 0.85f)));
                float x = Mathf.Round(p.position.x * Ppu - px * 0.5f) / Ppu;
                float y = Mathf.Round(p.position.y * Ppu - px * 0.5f) / Ppu;
                float s = px / Ppu;
                int v = vertices.Count;
                vertices.Add(new Vector3(x, y, 0f));
                vertices.Add(new Vector3(x, y + s, 0f));
                vertices.Add(new Vector3(x + s, y + s, 0f));
                vertices.Add(new Vector3(x + s, y, 0f));
                for (int c = 0; c < 4; c++) { colors.Add(color); uvs.Add(new Vector2(0.5f, 0.5f)); }
                triangles.Add(v); triangles.Add(v + 1); triangles.Add(v + 2);
                triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 3);
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
