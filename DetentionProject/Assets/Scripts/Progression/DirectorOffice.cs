using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Deixa a sala do diretor (sala do meio dos Interiores) revirada usando os próprios
/// tiles da cena: cadeiras e objetos de outras salas são espalhados e tombados pelo
/// chão, e a mesa do diretor fica torta. A disposição é sempre a mesma (semente fixa).
/// </summary>
public static class DirectorOffice
{
    // Interior da sala (células do Grid, tamanho 1): paredes em x -26/-6 e y 37/50
    public static readonly RectInt Interior = new RectInt(-25, 38, 19, 12);
    public static readonly Vector3Int DeskCell = new Vector3Int(-16, 43, 0);
    public const int ItemCount = 12;

    // Só objetos soltos do tileset OBJ_School: cadeira, mochilas, lixeira e relógio.
    // (Os pedaços de lousa verdes ficavam estranhos espalhados pelo chão.)
    private static readonly HashSet<string> AllowedSprites = new HashSet<string>
    {
        "OBJ_School_17", "OBJ_School_18", "OBJ_School_19", "OBJ_School_20",
        "OBJ_School_21", "OBJ_School_10", "OBJ_School_5"
    };

    public static void Ransack(Scene scene)
    {
        Tilemap chairs = FindTilemap(scene, "chairs");
        Tilemap objects = FindTilemap(scene, "objects");
        if (chairs == null) return;

        // Tiles pequenos de outras salas (cadeiras/objetos) para espalhar
        List<(Tilemap map, TileBase tile)> pool = new List<(Tilemap, TileBase)>();
        Collect(chairs, pool);
        if (objects != null) Collect(objects, pool);
        if (pool.Count == 0) return;

        System.Random rng = new System.Random(1987);
        HashSet<Vector3Int> used = new HashSet<Vector3Int>();
        int placed = 0, attempts = 0;
        while (placed < ItemCount && attempts++ < 400)
        {
            Vector3Int cell = new Vector3Int(
                Interior.xMin + rng.Next(Interior.width),
                Interior.yMin + rng.Next(Interior.height), 0);
            if (!IsFreeSpot(cell, used, chairs, objects)) continue;

            var (map, tile) = pool[rng.Next(pool.Count)];
            map.SetTile(cell, tile);
            map.SetTileFlags(cell, TileFlags.None);
            float angle = new[] { 90f, -90f, 180f, 25f, -30f, 65f, -70f }[rng.Next(7)];
            Vector3 offset = new Vector3((float)rng.NextDouble() * 0.4f - 0.2f, (float)rng.NextDouble() * 0.4f - 0.2f, 0);
            map.SetTransformMatrix(cell, Matrix4x4.TRS(offset, Quaternion.Euler(0, 0, angle), Vector3.one));
            used.Add(cell);
            placed++;
        }

        // Mesa do diretor torta
        if (objects != null && objects.HasTile(DeskCell))
        {
            objects.SetTileFlags(DeskCell, TileFlags.None);
            objects.SetTransformMatrix(DeskCell, Matrix4x4.TRS(new Vector3(0.15f, -0.1f, 0), Quaternion.Euler(0, 0, 9f), Vector3.one));
        }
    }

    /// <summary>Evita a porta, o caminho até a espada, a mesa e células já ocupadas.</summary>
    private static bool IsFreeSpot(Vector3Int c, HashSet<Vector3Int> used, Tilemap chairs, Tilemap objects)
    {
        if (used.Contains(c)) return false;
        if (c.x >= -19 && c.x <= -13 && c.y <= 45) return false;               // corredor porta -> espada -> mesa
        if (Mathf.Abs(c.x - DeskCell.x) <= 2 && Mathf.Abs(c.y - DeskCell.y) <= 1) return false;
        if (chairs.HasTile(c) || (objects != null && objects.HasTile(c))) return false;
        foreach (Vector3Int u in used)
            if (Mathf.Abs(u.x - c.x) <= 1 && Mathf.Abs(u.y - c.y) <= 1) return false;  // espaçado
        return true;
    }

    private static void Collect(Tilemap map, List<(Tilemap, TileBase)> pool)
    {
        BoundsInt b = map.cellBounds;
        HashSet<TileBase> seen = new HashSet<TileBase>();
        foreach (Vector3Int pos in b.allPositionsWithin)
        {
            if (Interior.Contains(new Vector2Int(pos.x, pos.y))) continue;
            TileBase tile = map.GetTile(pos);
            if (tile == null || seen.Contains(tile)) continue;
            Sprite sprite = map.GetSprite(pos);
            if (sprite == null || !AllowedSprites.Contains(sprite.name)) continue;
            seen.Add(tile);
            pool.Add((map, tile));
        }
    }

    private static Tilemap FindTilemap(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Tilemap t in root.GetComponentsInChildren<Tilemap>(true))
                if (t.name == name) return t;
        return null;
    }
}
