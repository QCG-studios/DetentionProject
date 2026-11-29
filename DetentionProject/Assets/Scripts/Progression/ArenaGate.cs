using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Entrada da arena de um chefe. Quando a luta começa, pedras caem e fecham a passagem atrás do
/// player; só abrem (desmoronam) quando o chefe é derrotado. Ao morrer, a cena recarrega aberta.
/// As três arenas têm uma única entrada, por baixo. Criada pelo SceneRules.
/// </summary>
public class ArenaGate : MonoBehaviour
{
    private static readonly string[] RockSprites = { "OBJ_Forest_12", "OBJ_Forest_15", "OBJ_Forest_18" };
    private const float InsideMargin = 1.9f;

    private float width;
    private bool closed;
    private BoxCollider2D blocker;
    private float lastMessage = -10f;
    private readonly List<SpriteRenderer> rocks = new List<SpriteRenderer>();

    public bool IsClosed => closed;

    public static void Place(Scene scene, Vector3 center, float width)
    {
        GameObject go = new GameObject("EntradaDaArena");
        go.transform.position = new Vector3(center.x, center.y, 0f);
        SceneManager.MoveGameObjectToScene(go, scene);
        ArenaGate gate = go.AddComponent<ArenaGate>();
        gate.width = width;
        gate.blocker = go.AddComponent<BoxCollider2D>();
        gate.blocker.size = new Vector2(width + 1f, 1.7f);
        gate.blocker.enabled = false;
    }

    /// <summary>Já passou da entrada, com folga para as pedras não caírem em cima dele?</summary>
    public bool IsInside(Vector3 position) => position.y > transform.position.y + InsideMargin;

    private void Update()
    {
        bool fight = BossController.FightRunning;
        if (fight == closed) return;
        closed = fight;
        blocker.enabled = closed;
        StopAllCoroutines();
        if (closed) Close();
        else Open();
    }

    private void Close()
    {
        Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        foreach (Sprite s in Resources.LoadAll<Sprite>("Sprites/Enviroment/OBJ_Forest")) sprites[s.name] = s;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        SpriteRenderer psr = p != null ? p.GetComponent<SpriteRenderer>() : null;

        int perRow = Mathf.Max(2, Mathf.CeilToInt(width));
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < perRow; i++)
            {
                GameObject rock = new GameObject("Pedra");
                rock.transform.SetParent(transform, false);
                float x = -width / 2f + (i + 0.5f) * width / perRow + (row == 1 ? 0.15f : -0.15f);
                SpriteRenderer sr = rock.AddComponent<SpriteRenderer>();
                sprites.TryGetValue(RockSprites[(i + row) % RockSprites.Length], out Sprite sp);
                sr.sprite = sp;
                if (psr != null)
                {
                    sr.sortingLayerID = psr.sortingLayerID;
                    sr.sortingOrder = psr.sortingOrder;
                }
                rocks.Add(sr);
                StartCoroutine(Fall(sr, new Vector3(x, row == 0 ? 0.4f : -0.4f, 0f), Random.Range(0f, 0.25f)));
            }
    }

    private IEnumerator Fall(SpriteRenderer rock, Vector3 ground, float delay)
    {
        rock.color = new Color(1f, 1f, 1f, 0f);
        yield return new WaitForSeconds(delay);
        const float time = 0.28f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            rock.transform.localPosition = ground + Vector3.up * 5f * (1f - k * k);
            rock.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 2f));
            yield return null;
        }
        rock.transform.localPosition = ground;
        rock.color = Color.white;
        BossFx.Dust(rock.transform.position, 2, 0.4f, 1.2f);
        ProgressionAssets sfx = ProgressionAssets.Instance;
        if (sfx != null) GameSfx.Play(sfx.rockSound, 0.35f);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(2.5f, 0.15f);
    }

    private void Open()
    {
        foreach (SpriteRenderer rock in rocks)
        {
            if (rock == null) continue;
            BossFx.Dust(rock.transform.position, 3, 0.4f, 1.5f);
            BossFx.Chips(rock.transform.position, 2, 3f, null);
            Destroy(rock.gameObject);
        }
        rocks.Clear();
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!closed || !collision.collider.CompareTag("Player") || Time.time - lastMessage < 3f) return;
        lastMessage = Time.time;
        GameUI.Instance.ShowMessage("Não dá para fugir agora!", 2f);
    }
}
