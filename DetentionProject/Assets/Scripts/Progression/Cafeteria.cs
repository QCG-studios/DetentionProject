using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Cafeteira: ponto de descanso (como as fogueiras de Dark Souls).
/// Descansar recupera toda a vida, enche a caneca de café e vira o ponto de retorno
/// ao morrer e ao "Continuar". Criada pelo SceneRules em cada área.
/// Sprite em pixel art gerado por código, com vapor animado por curl noise e luz quente.
/// </summary>
public class Cafeteria : MonoBehaviour
{
    public float interactRange = 1.4f;

    private static Cafeteria restingAt;
    /// <summary>O player está descansando agora (os inimigos ficam congelados).</summary>
    public static bool IsResting => restingAt != null && restingAt.resting;

    private static Sprite machineSprite;
    private static Sprite puffSprite;

    private SpriteRenderer sr;
    private TextMeshPro prompt;
    private Light2D glow;
    private Transform player;
    private PlayerInputReader input;
    private bool inRange;
    private bool resting;
    private float puffTimer;
    private readonly List<(Transform t, SpriteRenderer r, float born, Vector2 seed)> puffs = new List<(Transform, SpriteRenderer, float, Vector2)>();

    /// <summary>
    /// Cria a cafeteira alinhada ao Grid do tilemap: procura, perto da posição desejada,
    /// uma célula com chão e sem parede/objeto (nem na célula de cima, já que ela tem
    /// 1,5 tile de altura) e coloca a base dela na base da célula.
    /// </summary>
    public static Cafeteria Place(Scene scene, Vector3 desired)
    {
        Vector3 position = SnapToFreeCell(scene, desired);
        GameObject go = new GameObject("Cafeteira");
        go.transform.position = new Vector3(position.x, position.y, 0);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go.AddComponent<Cafeteria>();
    }

    /// <summary>Posição escolhida à mão (base da célula), sem procurar célula livre.</summary>
    public static Cafeteria PlaceAt(Scene scene, Vector3 basePosition)
    {
        GameObject go = new GameObject("Cafeteira");
        go.transform.position = new Vector3(basePosition.x, basePosition.y, 0);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go.AddComponent<Cafeteria>();
    }

    private static Vector3 SnapToFreeCell(Scene scene, Vector3 desired) => FindFreeCell(scene, desired, true, true);

    /// <summary>
    /// Célula livre do grid perto de "desired" (chão, sem parede/móvel/colisor).
    /// preferWall: prefere células com parede (ou morro/penhasco) logo acima.
    /// baseOfCell: devolve a base da célula (pivô na base) em vez do centro.
    /// </summary>
    public static Vector3 FindFreeCell(Scene scene, Vector3 desired, bool preferWall, bool baseOfCell)
    {
        Grid grid = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            grid = root.GetComponentInChildren<Grid>();
            if (grid != null) break;
        }
        if (grid == null) return desired;

        Tilemap[] maps = grid.GetComponentsInChildren<Tilemap>();
        Vector3Int start = grid.WorldToCell(desired);
        List<Vector3> npcs = new List<Vector3>();
        foreach (NPCInteraction n in Object.FindObjectsOfType<NPCInteraction>())
            if (n.gameObject.scene == scene) npcs.Add(n.transform.position);
        List<Bounds> exits = new List<Bounds>();
        foreach (MapTransition t in Object.FindObjectsOfType<MapTransition>())
        {
            if (t.gameObject.scene != scene) continue;
            Collider2D col = t.GetComponent<Collider2D>();
            exits.Add(col != null ? col.bounds : new Bounds(t.transform.position, Vector3.one));
        }
        Vector3 cell = grid.cellSize;

        // Procura a melhor célula num raio de 10: livre, com espaço na frente e, de preferência,
        // encostada numa parede (como os outros objetos do cenário).
        Vector3Int best = start;
        float bestScore = float.MaxValue;
        for (int dx = -10; dx <= 10; dx++)
            for (int dy = -10; dy <= 10; dy++)
            {
                Vector3Int c = new Vector3Int(start.x + dx, start.y + dy, start.z);
                if (!IsFloor(maps, c) || !IsFloor(maps, c + Vector3Int.down)) continue;
                // NPC (sem parede atrás): a cabeça ocupa a célula de cima, que também tem que ser chão
                if (!preferWall && !IsFloor(maps, c + Vector3Int.up)) continue;
                if (!IsAreaClear(grid, c)) continue;
                Vector3 world = grid.GetCellCenterWorld(c);
                if (NearAny(npcs, world, 1.25f) || NearExit(exits, world, 2.5f)) continue;
                // Não fica na frente de móveis/objetos (estantes, armários...): a cafeteira tem 1,5 tile de altura
                // Móveis altos ficam ancorados na linha de cima e ocupam as colunas vizinhas: deixa uma coluna livre de cada lado
                bool nearObject = false;
                for (int ox = -1; ox <= 1 && !nearObject; ox++)
                    for (int oy = 0; oy <= 2 && !nearObject; oy++)
                        if (HasObject(maps, c + new Vector3Int(ox, oy, 0))) nearObject = true;
                if (nearObject) continue;
                bool againstWall = IsWall(maps, c + Vector3Int.up);
                float score = dx * dx + dy * dy + (preferWall && !againstWall ? 400f : 0f);
                if (score < bestScore) { bestScore = score; best = c; }
            }

        Vector3 center = grid.GetCellCenterWorld(best);
        return baseOfCell ? new Vector3(center.x, center.y - cell.y * 0.5f, 0) : new Vector3(center.x, center.y, 0);
    }

    private static bool NearAny(List<Vector3> points, Vector3 p, float radius)
    {
        foreach (Vector3 q in points)
            if (Vector2.Distance(p, q) < radius) return true;
        return false;
    }

    /// <summary>Não bloqueia passagens: nada perto das saídas do mapa (MapTransition).</summary>
    private static bool NearExit(List<Bounds> exits, Vector3 p, float radius)
    {
        foreach (Bounds b in exits)
            if (Vector2.Distance(b.ClosestPoint(new Vector3(p.x, p.y, b.center.z)), p) < radius) return true;
        return false;
    }

    /// <summary>Tilemaps de móveis/objetos soltos (o resto dos tilemaps sólidos são paredes, morros e penhascos).</summary>
    private static bool IsFurnitureMap(Tilemap map)
    {
        string n = map.name.ToLower();
        return n.Contains("object") || n.Contains("chair") || n.Contains("decoration");
    }

    private static bool IsWallMap(Tilemap map) =>
        map.GetComponent<TilemapCollider2D>() != null && !IsFurnitureMap(map) && !map.name.ToLower().Contains("frame"); // a moldura fina entre sala e corredor não é parede

    private static bool IsRug(Tilemap[] maps, Vector3Int c)
    {
        foreach (Tilemap map in maps)
        {
            string n = map.name.ToLower();
            if ((n.Contains("rug") || n.Contains("carpet") || n.Contains("tapete")) && map.HasTile(c)) return true;
        }
        return false;
    }

    /// <summary>Parede de verdade: paredes da escola/caverna e morros/penhascos ao ar livre, não móveis.</summary>
    private static bool IsWall(Tilemap[] maps, Vector3Int c)
    {
        foreach (Tilemap map in maps)
            if (IsWallMap(map) && map.HasTile(c)) return true;
        return false;
    }

    /// <summary>Objeto sólido que não é parede (estantes, mesas, cadeiras...).</summary>
    private static bool HasObject(Tilemap[] maps, Vector3Int c)
    {
        foreach (Tilemap map in maps)
            if (IsFurnitureMap(map) && map.GetComponent<TilemapCollider2D>() != null && map.HasTile(c)) return true;
        return false;
    }

    /// <summary>O ponto é chão de verdade (tile sem parede nem móvel sólido)?</summary>
    public static bool IsFloorAt(Scene scene, Vector3 point)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Grid grid = root.GetComponentInChildren<Grid>();
            if (grid != null) return IsFloor(grid.GetComponentsInChildren<Tilemap>(), grid.WorldToCell(point));
        }
        return true;
    }

    private static bool IsFloor(Tilemap[] maps, Vector3Int c)
    {
        bool ground = false;
        foreach (Tilemap map in maps)
        {
            if (!map.HasTile(c)) continue;
            if (map.GetComponent<TilemapCollider2D>() != null) return false;
            ground = true;
        }
        return ground;
    }

    /// <summary>Nada sólido (árvores, móveis, NPCs) ocupando a célula.</summary>
    private static bool IsAreaClear(Grid grid, Vector3Int c)
    {
        Vector3 center = grid.GetCellCenterWorld(c);
        foreach (Collider2D col in Physics2D.OverlapBoxAll(center, new Vector2(grid.cellSize.x * 0.9f, grid.cellSize.y * 0.9f), 0f))
        {
            if (col.isTrigger || col.CompareTag("Player") || col is TilemapCollider2D || col is CompositeCollider2D) continue;
            return false;
        }
        return true;
    }

    private void Awake()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = GetMachineSprite();

        // Colisão só na base (pé da máquina): o player esbarra nela, mas pode passar por trás
        // da parte de cima, como nos outros móveis com ordenação por altura.
        BoxCollider2D body = gameObject.AddComponent<BoxCollider2D>();
        body.size = new Vector2(0.8f, 0.45f);
        body.offset = new Vector2(0f, 0.25f);

        // Mesma camada de desenho do player, ordenada pela altura (como o resto do cenário).
        // O material NÃO é copiado do player: o dele é instanciado e recebe o flash de dano.
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        SpriteRenderer psr = p != null ? p.GetComponent<SpriteRenderer>() : null;
        if (psr != null)
        {
            sr.sortingLayerID = psr.sortingLayerID;
            sr.sortingOrder = psr.sortingOrder;
        }

        glow = gameObject.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.color = new Color(1f, 0.72f, 0.4f);
        glow.intensity = 0.9f;
        glow.pointLightOuterRadius = 2.6f;
        glow.pointLightInnerRadius = 0.3f;

        GameObject text = new GameObject("Prompt");
        text.transform.SetParent(transform, false);
        text.transform.localPosition = new Vector3(0, 1.9f, 0);
        prompt = text.AddComponent<TextMeshPro>();
        prompt.font = GameFont.Asset;
        prompt.fontSize = 3.2f;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.rectTransform.sizeDelta = new Vector2(6, 1);
        prompt.color = new Color(1f, 0.9f, 0.7f);
        // Mesma camada de desenho da cafeteira, acima de tudo nela (senão a parede cobre o texto)
        prompt.renderer.sortingLayerID = sr.sortingLayerID;
        prompt.renderer.sortingOrder = sr.sortingOrder + 100;
        prompt.gameObject.SetActive(false);
    }

    private void Update()
    {
        UpdateSteam();
        if (glow != null) glow.intensity = 0.85f + CurlNoise.Sample(Time.time * 1.3f, 4.2f).x * 0.15f;

        if (player == null || !player.gameObject.activeInHierarchy)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            player = p != null ? p.transform : null;
            SetInput(p != null && p.GetComponent<PlayerLife>() != null ? p.GetComponent<PlayerLife>().input : null);
        }
        if (player == null) return;

        bool near = !resting && Vector2.Distance(player.position, transform.position) <= interactRange;
        if (near != inRange)
        {
            inRange = near;
            prompt.gameObject.SetActive(near);
        }
        if (inRange) prompt.text = $"[{GamepadSupport.InteractKey}] Descansar";
    }

    private void SetInput(PlayerInputReader newInput)
    {
        if (input == newInput) return;
        if (input != null) input.InteractEvent -= OnInteract;
        input = newInput;
        if (input != null) input.InteractEvent += OnInteract;
    }

    private void OnDestroy()
    {
        if (input != null) input.InteractEvent -= OnInteract;
    }

    private void OnInteract()
    {
        if (!inRange || resting || GameUI.IsAnyModalOpen) return;
        StartCoroutine(Rest());
    }

    private IEnumerator Rest()
    {
        resting = true;
        restingAt = this;
        prompt.gameObject.SetActive(false);
        PlayerInputReader playerInput = input;
        if (playerInput != null) playerInput.DisablePlayerAction();

        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets != null && assets.restSound != null)
            GameSfx.Play(assets.restSound, 0.8f, 1f, 1f);

        yield return GameUI.Instance.FadeTo(1f, 0.6f);

        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        if (life != null) life.Heal(life.MaxHealth);
        PlayerItems.RefillCoffee();
        PlayerOrbs.Refill();
        EnemyMovement.ReturnAllHome(); // com a tela preta: inimigos voltam ao lugar original
        Vector3 spot = transform.position + Vector3.down * 1.1f;
        GameProgress.SetCheckpoint(gameObject.scene.name, spot);
        if (player != null)
        {
            player.position = new Vector3(spot.x, spot.y, player.position.z);
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = spot;
        }

        yield return new WaitForSecondsRealtime(0.5f);
        yield return GameUI.Instance.FadeTo(0f, 0.6f);

        GameUI.Instance.PulseCoffee();
        GameUI.Instance.ShowMessage(GameProgress.Data.hasCoffee
            ? "Você descansou. A caneca de café está cheia."
            : "Você descansou e recuperou as energias.", 2.5f);
        if (playerInput != null) playerInput.EnablePlayerAction();
        resting = false;
    }

    // ------------------------------------------------------------------ vapor
    private void UpdateSteam()
    {
        puffTimer -= Time.deltaTime;
        if (puffTimer <= 0f)
        {
            puffTimer = 0.28f;
            GameObject puff = new GameObject("Steam");
            puff.transform.SetParent(transform, false);
            puff.transform.localPosition = new Vector3(0.12f, 0.55f, 0);
            SpriteRenderer r = puff.AddComponent<SpriteRenderer>();
            r.sprite = GetPuffSprite();
            r.sortingLayerID = sr.sortingLayerID;
            r.sortingOrder = sr.sortingOrder + 1;
            puffs.Add((puff.transform, r, Time.time, new Vector2(Random.value * 50f, Random.value * 50f)));
        }

        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            float age = Time.time - p.born;
            if (age > 1.6f || p.t == null)
            {
                if (p.t != null) Destroy(p.t.gameObject);
                puffs.RemoveAt(i);
                continue;
            }
            // Sobe e se enrola seguindo o curl noise
            Vector2 curl = CurlNoise.Sample(p.seed + new Vector2(age * 1.5f, age));
            p.t.localPosition += (Vector3)(new Vector2(curl.x * 0.25f, 0.55f + curl.y * 0.1f) * Time.deltaTime);
            float k = age / 1.6f;
            p.t.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.6f, k);
            p.r.color = new Color(1, 1, 1, Mathf.Lerp(0.55f, 0f, k));
        }
    }

    // ------------------------------------------------------------- pixel art
    private static Sprite GetPuffSprite()
    {
        if (puffSprite != null) return puffSprite;
        Texture2D tex = new Texture2D(4, 4) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Color w = Color.white, c = new Color(1, 1, 1, 0);
        tex.SetPixels(new[] { c, w, w, c, w, w, w, w, w, w, w, w, c, w, w, c });
        tex.Apply();
        puffSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 32f);
        return puffSprite;
    }

    /// <summary>Cafeteira 16x24 desenhada pixel a pixel (paleta escura com detalhes quentes).</summary>
    private static Sprite GetMachineSprite()
    {
        if (machineSprite != null) return machineSprite;
        string[] art =
        {
            // linha de cima primeiro (24 linhas x 16 colunas)
            "................",
            "...OOOOOOOOOO...",
            "..OhhhhhhhhhhO..",
            "..OhBBBBBBBBhO..",
            "..OBBBBBBBBBBO..",
            "..OBBrBBBBgBBO..",
            "..OBBBBBBBBBBO..",
            "..OOOOOOOOOOOO..",
            "...OBBBOOBBBO...",
            "...OBBBOsOBBO...",
            "...OBBO...OBO...",
            "...OBO.GGGG.O...",
            "...OBOGgggGGO...",
            "...OBOGccccGO...",
            "...OBOGccccGO...",
            "...OBOGccccGO...",
            "...OBOGGGGGGO...",
            "..OOOOOOOOOOOO..",
            "..OhhhhhhhhhhO..",
            "..OBBBBBBBBBBO..",
            "..OBBBBBBBBBBO..",
            "..OOOOOOOOOOOO..",
            "...OO......OO...",
            "................",
        };
        var palette = new Dictionary<char, Color>
        {
            { '.', new Color(0, 0, 0, 0) },
            { 'O', new Color(0.09f, 0.07f, 0.09f) },   // contorno
            { 'B', new Color(0.32f, 0.29f, 0.33f) },   // corpo
            { 'h', new Color(0.52f, 0.48f, 0.52f) },   // brilho do metal
            { 'r', new Color(0.95f, 0.25f, 0.2f) },    // luz vermelha
            { 'g', new Color(0.55f, 0.95f, 0.5f) },    // luz verde / reflexo do vidro
            { 's', new Color(0.75f, 0.72f, 0.7f) },    // bico
            { 'G', new Color(0.62f, 0.78f, 0.85f) },   // jarra de vidro
            { 'c', new Color(0.42f, 0.24f, 0.12f) },   // café
        };
        const int w = 16, h = 24;
        Texture2D tex = new Texture2D(w, h) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, h - 1 - y, palette.TryGetValue(art[y][x], out Color col) ? col : Color.magenta);
        tex.Apply();
        // pivô na base (como os outros objetos do cenário); 16 px por unidade
        machineSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.05f), 16f);
        return machineSprite;
    }
}
