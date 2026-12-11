using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Pedras (sprites de pedra da caverna, OBJ_Forest_12/15/18) bloqueando uma passagem.
/// Têm colisor sólido. Sem o Núcleo do Golem: encostar mostra que são pesadas demais.
/// Com o Núcleo: chegar perto e interagir empurra as pedras para o lado; fica salvo.
/// Criadas pelo SceneRules sobre a transição para a Floresta Rosa.
/// </summary>
public class PushableRocks : MonoBehaviour
{
    public string saveKey;

    private static readonly string[] RockSprites = { "OBJ_Forest_12", "OBJ_Forest_15", "OBJ_Forest_18" };
    private readonly List<SpriteRenderer> rocks = new List<SpriteRenderer>();
    private BoxCollider2D blocker;
    private Bounds area;
    private PlayerInputReader input;
    private Transform player;
    private TextMeshPro prompt;
    private bool pushing;
    private float lastMessage = -10f;

    public static void Place(Scene scene, MapTransition passage, string saveKey)
    {
        if (passage == null || GameProgress.Data.IsRockPushed(saveKey)) return;
        Collider2D col = passage.GetComponent<Collider2D>();
        Bounds b = col != null ? col.bounds : new Bounds(passage.transform.position, Vector3.one);

        GameObject go = new GameObject("Pedras (" + saveKey + ")");
        SceneManager.MoveGameObjectToScene(go, scene);
        PushableRocks r = go.AddComponent<PushableRocks>();
        r.saveKey = saveKey;
        r.Build(scene, b);
    }

    private static Material litMaterial;
    private static Material LitMaterial
    {
        get
        {
            if (litMaterial == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
                if (s != null) litMaterial = new Material(s);
            }
            return litMaterial;
        }
    }

    private void Build(Scene scene, Bounds passage)
    {
        Grid grid = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            grid = root.GetComponentInChildren<Grid>();
            if (grid != null) break;
        }

        // Células do grid que cobrem a passagem (com folga de meia célula)
        Vector3 min = passage.min - new Vector3(0.5f, 0.5f, 0);
        Vector3 max = passage.max + new Vector3(0.5f, 0.5f, 0);
        List<Vector3> centers = new List<Vector3>();
        if (grid != null)
        {
            Vector3Int c0 = grid.WorldToCell(min), c1 = grid.WorldToCell(max);
            for (int x = c0.x; x <= c1.x; x++)
                for (int y = c0.y; y <= c1.y; y++)
                    centers.Add(grid.GetCellCenterWorld(new Vector3Int(x, y, c0.z)));
        }
        // Não desenha pedra em cima de penhasco/parede/árvore (células com colisor de tilemap)
        if (grid != null)
        {
            TilemapCollider2D[] solid = grid.GetComponentsInChildren<TilemapCollider2D>();
            centers.RemoveAll(c =>
            {
                foreach (TilemapCollider2D m in solid)
                {
                    Tilemap map = m.GetComponent<Tilemap>();
                    if (map != null && map.HasTile(map.WorldToCell(c))) return true;
                }
                return false;
            });
        }
        if (centers.Count == 0) centers.Add(passage.center);

        Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        foreach (Sprite s in Resources.LoadAll<Sprite>("Sprites/Enviroment/OBJ_Forest")) sprites[s.name] = s;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        SpriteRenderer psr = p != null ? p.GetComponent<SpriteRenderer>() : null;

        area = new Bounds(passage.center, passage.size);
        for (int i = 0; i < centers.Count; i++)
        {
            GameObject rock = new GameObject("Pedra");
            rock.transform.SetParent(transform, false);
            rock.transform.position = new Vector3(centers[i].x, centers[i].y, 0);
            SpriteRenderer sr = rock.AddComponent<SpriteRenderer>();
            sprites.TryGetValue(RockSprites[i % RockSprites.Length], out Sprite sp);
            sr.sprite = sp;
            if (LitMaterial != null) sr.sharedMaterial = LitMaterial; // no escuro ela brilhava
            if (psr != null)
            {
                sr.sortingLayerID = psr.sortingLayerID;
                sr.sortingOrder = psr.sortingOrder;
            }
            rocks.Add(sr);
            area.Encapsulate(rock.transform.position);
        }
        area.Expand(new Vector3(1f, 1f, 0));

        blocker = gameObject.AddComponent<BoxCollider2D>();
        blocker.offset = area.center - transform.position;
        blocker.size = area.size;

        GameObject text = new GameObject("Prompt");
        text.transform.SetParent(transform, false);
        text.transform.position = new Vector3(area.center.x, area.max.y + 0.4f, 0);
        prompt = text.AddComponent<TextMeshPro>();
        prompt.font = GameFont.Asset;
        prompt.fontSize = 3.2f;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.rectTransform.sizeDelta = new Vector2(6, 1);
        if (psr != null)
        {
            prompt.renderer.sortingLayerID = psr.sortingLayerID;
            prompt.renderer.sortingOrder = psr.sortingOrder + 100;
        }
        prompt.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (pushing) return;
        if (player == null || !player.gameObject.activeInHierarchy)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            player = p != null ? p.transform : null;
            PlayerLife life = p != null ? p.GetComponent<PlayerLife>() : null;
            SetInput(life != null ? life.input : null);
        }
        bool near = player != null && Vector2.Distance(blocker.bounds.ClosestPoint(player.position), player.position) < 1.2f;
        bool canPush = near && GameProgress.Data.hasGolemCore;
        if (prompt.gameObject.activeSelf != canPush) prompt.gameObject.SetActive(canPush);
        if (canPush) prompt.text = $"[{GamepadSupport.InteractKey}] Empurrar";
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

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (pushing || !collision.collider.CompareTag("Player")) return;
        if (GameProgress.Data.hasGolemCore || Time.time - lastMessage < 3f) return;
        lastMessage = Time.time;
        GameUI.Instance.ShowMessage("Pedras enormes bloqueiam o caminho.\nSó alguém com uma força sobre-humana conseguiria empurrá-las...");
    }

    private void OnInteract()
    {
        if (pushing || player == null || !GameProgress.Data.hasGolemCore || GameUI.IsAnyModalOpen) return;
        if (Vector2.Distance(blocker.bounds.ClosestPoint(player.position), player.position) >= 1.2f) return;
        StartCoroutine(Push());
    }

    private IEnumerator Push()
    {
        pushing = true;
        prompt.gameObject.SetActive(false);
        PlayerInputReader playerInput = input;
        if (playerInput != null) playerInput.DisablePlayerAction();
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(5f, 0.8f);

        // Empurra para longe do player: as pedras deslizam e somem
        Vector2 away = ((Vector2)area.center - (Vector2)player.position).normalized;
        if (away == Vector2.zero) away = Vector2.right;
        List<Vector3> starts = new List<Vector3>();
        foreach (SpriteRenderer r in rocks) starts.Add(r.transform.position);
        for (float t = 0; t < 1.1f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0, 1, t / 1.1f);
            for (int i = 0; i < rocks.Count; i++)
            {
                Vector3 jitter = new Vector3(Mathf.Sin(t * 60f + i) * 0.03f, 0, 0);
                rocks[i].transform.position = starts[i] + (Vector3)(away * 1.6f * k) + jitter;
                Color c = rocks[i].color;
                c.a = 1f - Mathf.Clamp01((k - 0.5f) * 2f);
                rocks[i].color = c;
            }
            yield return null;
        }

        GameProgress.Data.SetRockPushed(saveKey);
        GameProgress.Save();
        if (playerInput != null) playerInput.EnablePlayerAction();
        GameUI.Instance.ShowMessage("Com o Núcleo do Golem, você empurrou as pedras!", 2.5f);
        Destroy(gameObject);
    }
}
