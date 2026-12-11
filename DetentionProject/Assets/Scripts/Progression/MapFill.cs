using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Preenche os mapas sem mexer no que já existe: baús, tochas, inimigos e móveis nos trechos vazios,
/// usando só prefabs e tiles do projeto. Chamado pelo SceneRules em cada cena.
/// </summary>
public static class MapFill
{
    private static ProgressionAssets A => ProgressionAssets.Instance;

    public static void Apply(Scene scene)
    {
        if (A == null) return;
        switch (scene.name)
        {
            case nameof(Loader.Scene.FirstFloor):
                // Corredor norte (vazio): armários, estante e planta copiados do corredor das salas
                CopyFurniture(scene, new RectInt(-45, 32, 3, 4), new Vector2Int(28, 18));
                CopyFurniture(scene, new RectInt(-40, 32, 8, 4), new Vector2Int(26, 18));
                CopyFurniture(scene, new RectInt(-30, 32, 7, 4), new Vector2Int(25, 18));
                TreasureChest.Place(scene, "escola_norte", ChestReward.Bottle, new Vector2(-6.5f, 49.5f));
                break;

            case nameof(Loader.Scene.WestCampus):
                // Trilha sudoeste: guardas no caminho e baú no fim
                Group(scene, A.krokaPrefab, new Vector2(-82f, -27f), 2, 2f);
                Group(scene, A.krokaPrefab, new Vector2(-78f, -41f), 2, 2f);
                Group(scene, A.slimePrefab, new Vector2(-92f, -52f), 3, 2.5f);
                TreasureChest.Place(scene, "oeste_trilha", ChestReward.Honey, new Vector2(-108.5f, -57.5f));
                Group(scene, A.krokaPrefab, new Vector2(-105f, -56f), 2, 2f);
                // Clareira do meio e caminho da Floresta Rosa
                Group(scene, A.slimePrefab, new Vector2(-54f, 15f), 3, 3f);
                Group(scene, A.slimePrefab, new Vector2(-34f, 46f), 3, 3f);
                break;

            case nameof(Loader.Scene.EastCampus):
                // Metade direita: krokas guardando o baú
                Group(scene, A.krokaPrefab, new Vector2(61f, 14f), 2, 1.5f);
                Group(scene, A.krokaPrefab, new Vector2(52f, 9f), 2, 2f);
                TreasureChest.Place(scene, "leste_fundo", ChestReward.Coffee, new Vector2(63.5f, 15.5f));
                LightningStorm.Place(scene);
                break;

            case nameof(Loader.Scene.Cave):
                foreach (Vector2 p in new[] { new Vector2(-45f, -15f), new Vector2(-30f, -9.4f), new Vector2(-53.5f, 23.4f), new Vector2(-38f, 20.2f),
                                              new Vector2(-18f, 24.4f), new Vector2(-1f, 27.3f), new Vector2(10f, 27.3f), new Vector2(24f, 24.4f) })
                    Torch(scene, p);
                TreasureChest.Place(scene, "caverna_galeria", ChestReward.Honey, new Vector2(4.5f, 25.5f));
                Group(scene, A.gargoylePrefab, new Vector2(4f, 20f), 2, 3f);
                Group(scene, A.krokaPrefab, new Vector2(-57f, 18f), 2, 3f);
                GlowSlimes(scene);
                break;

            case nameof(Loader.Scene.SlimeCave):
                TreasureChest.Place(scene, "slimes_canto", ChestReward.Bottle, new Vector2(-79.5f, 21.5f));
                GlowSlimes(scene);
                break;

            case nameof(Loader.Scene.PinkForest):
                Group(scene, A.krokaPrefab, new Vector2(-12f, 20f), 3, 3f);
                Group(scene, A.krokaPrefab, new Vector2(-10f, 37f), 2, 2f);
                Group(scene, A.queenMinionPrefab, new Vector2(-45f, 48f), 2, 3f);
                Group(scene, A.queenMinionPrefab, new Vector2(-60f, 54f), 2, 2.5f);
                TreasureChest.Place(scene, "rosa_norte", ChestReward.Honey, new Vector2(-32.5f, 69.5f));
                break;

            case nameof(Loader.Scene.PinkForestConectionCave):
                Torch(scene, new Vector2(-92.5f, 21.4f));
                Torch(scene, new Vector2(-84f, 22.3f));
                Group(scene, A.slimePrefab, new Vector2(-90f, 17f), 3, 3f);
                GlowSlimes(scene);
                TreasureChest.Place(scene, "conexao", ChestReward.Coffee, new Vector2(-97.5f, 15.5f));
                break;

            case nameof(Loader.Scene.UndergroundDungeon):
                Strengthen(scene);
                TreasureChest.Place(scene, "subsolo_oeste", ChestReward.Honey, new Vector2(3.5f, -11.5f));
                // Espinhos no meio das salas grandes (sempre com passagem dos lados)
                Spikes(scene, new Vector2(114f, -28f), 4, 2);
                Spikes(scene, new Vector2(81f, -47f), 3, 2);
                Group(scene, A.fireSkullPrefab, new Vector2(138f, -28f), 1, 0f);
                Group(scene, A.fireSkullPrefab, new Vector2(141.5f, -28f), 1, 0f);
                break;

            case nameof(Loader.Scene.DirectorBattle):
                foreach (Vector2 p in new[] { new Vector2(-13.5f, 25.2f), new Vector2(0.5f, 25.2f), new Vector2(-12.5f, -17.6f), new Vector2(-0.5f, -17.6f) })
                    Torch(scene, p);
                break;
        }
        PlayerLantern.Apply(scene);
    }

    public static bool IsDark(Scene scene)
    {
        foreach (Light2D l in Object.FindObjectsOfType<Light2D>())
            if (l.lightType == Light2D.LightType.Global && l.gameObject.scene == scene) return l.intensity < 0.35f;
        return false;
    }

    private static GameObject Spawn(Scene scene, GameObject prefab, Vector2 position)
    {
        GameObject go = Object.Instantiate(prefab, position, Quaternion.identity);
        go.name = prefab.name;
        go.SetActive(true); // alguns prefabs de inimigo estão salvos desativados
        SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    /// <summary>Grupo de inimigos em volta de um ponto, sempre em chão alcançável.</summary>
    private static void Group(Scene scene, GameObject prefab, Vector2 center, int count, float radius)
    {
        bool dark = IsDark(scene);
        if (prefab == null || !NavMesh.SamplePosition(center, out NavMeshHit origin, 3f, NavMesh.AllAreas)) return;
        NavMeshPath path = new NavMeshPath();
        for (int i = 0; i < count; i++)
        {
            float a = (i / (float)count) * Mathf.PI * 2f + center.x;
            Vector3 p = origin.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius * 0.7f;
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1f, NavMesh.AllAreas)) hit = origin;
            if (!NavMesh.CalculatePath(origin.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete ||
                !Cafeteria.IsFloorAt(scene, hit.position)) hit = origin; // a malha sobra para fora das paredes
            GameObject e = Spawn(scene, prefab, hit.position);
            if (dark && e.GetComponentInChildren<Light2D>() == null) BossFx.AddLight(e, new Color(1f, 0.9f, 0.8f), 0.4f, 1.6f); // dá para ver no escuro
        }
    }

    private static void Torch(Scene scene, Vector2 position)
    {
        if (A.torchPrefab != null) Spawn(scene, A.torchPrefab, position);
    }

    private static void Spikes(Scene scene, Vector2 corner, int columns, int rows)
    {
        if (A.spikesPrefab == null) return;
        for (int x = 0; x < columns; x++)
            for (int y = 0; y < rows; y++)
                Spawn(scene, A.spikesPrefab, corner + new Vector2(x + 0.5f, y + 0.5f));
    }

    /// <summary>Nas cavernas escuras os slimes brilham de leve (só uma luz 2D).</summary>
    private static void GlowSlimes(Scene scene)
    {
        foreach (EnemyMovement e in Object.FindObjectsOfType<EnemyMovement>())
            if (e.gameObject.scene == scene && e.IsSlime && e.GetComponent<Light2D>() == null)
                BossFx.AddLight(e.gameObject, new Color(0.45f, 1f, 0.4f), 0.45f, 1.8f);
    }

    /// <summary>Subsolo: o player já chega com a espada mais forte; os inimigos de lá aguentam mais.</summary>
    private static void Strengthen(Scene scene)
    {
        foreach (EnemyMovement e in Object.FindObjectsOfType<EnemyMovement>())
        {
            if (e.gameObject.scene != scene) continue;
            EnemyLife life = e.GetComponent<EnemyLife>();
            if (life == null || life is BossLife) continue;
            life.Toughen(1.8f);
            SpriteRenderer sr = e.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = new Color(1f, 0.72f, 0.72f, sr.color.a);
            e.transform.localScale *= 1.12f;
            if (e.GetComponentInChildren<Light2D>() == null) BossFx.AddLight(e.gameObject, new Color(1f, 0.35f, 0.3f), 0.5f, 1.7f);
        }
    }

    /// <summary>Copia os móveis (tilemap "objects") de um trecho de parede para outro igual, só em células livres.</summary>
    private static void CopyFurniture(Scene scene, RectInt source, Vector2Int offset)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Tilemap map in root.GetComponentsInChildren<Tilemap>(true))
            {
                if (map.name != "objects") continue;
                var copies = new List<(Vector3Int cell, TileBase tile, Matrix4x4 matrix)>();
                foreach (Vector2Int c in source.allPositionsWithin)
                {
                    Vector3Int from = new Vector3Int(c.x, c.y, 0);
                    TileBase tile = map.GetTile(from);
                    if (tile != null) copies.Add((from + (Vector3Int)offset, tile, map.GetTransformMatrix(from)));
                }
                foreach (var (cell, tile, matrix) in copies)
                {
                    if (map.HasTile(cell)) continue;
                    map.SetTile(cell, tile);
                    map.SetTransformMatrix(cell, matrix);
                }
            }
    }
}

/// <summary>Luz fraca no player nas áreas escuras (cavernas e subsolo).</summary>
public static class PlayerLantern
{
    public static void Apply(Scene scene)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;
        Transform old = player.transform.Find("LuzDoPlayer");
        bool dark = MapFill.IsDark(scene);
        if (old == null && dark)
        {
            GameObject go = new GameObject("LuzDoPlayer");
            go.transform.SetParent(player.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            BossFx.AddLight(go, new Color(1f, 0.9f, 0.75f), 0.55f, 4.5f);
            old = go.transform;
        }
        if (old != null) old.gameObject.SetActive(dark);
    }
}

/// <summary>Tempestade do Campus Leste: de vez em quando um clarão e, pouco depois, o trovão.</summary>
public class LightningStorm : MonoBehaviour
{
    private Light2D sky;
    private float baseIntensity, next, flash, thunderAt = -1f;

    public static void Place(Scene scene)
    {
        GameObject go = new GameObject("Tempestade");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<LightningStorm>();
    }

    private void Start()
    {
        foreach (Light2D l in FindObjectsOfType<Light2D>())
            if (l.lightType == Light2D.LightType.Global && l.gameObject.scene == gameObject.scene) sky = l;
        if (sky == null) { enabled = false; return; }
        baseIntensity = sky.intensity;
        next = Time.time + Random.Range(6f, 14f);
    }

    private void Update()
    {
        if (Time.time >= next)
        {
            next = Time.time + Random.Range(14f, 30f);
            flash = 1f;
            thunderAt = Time.time + Random.Range(0.5f, 1.4f);
        }
        if (thunderAt > 0f && Time.time >= thunderAt)
        {
            thunderAt = -1f;
            GameAudio.Thunder();
        }
        // Um clarão só, que apaga aos poucos (sem piscar rápido)
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.6f);
        sky.intensity = baseIntensity + flash * flash * 0.55f;
    }
}
