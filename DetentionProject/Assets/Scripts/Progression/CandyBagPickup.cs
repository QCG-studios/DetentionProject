using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Missão da Laura: o pão de queijo está caído no fundo da Caverna dos Slimes. Encostou, pegou;
/// os slimes em volta percebem e cercam o player na saída.
/// </summary>
public class CandyBagPickup : MonoBehaviour
{
    private static readonly Vector2 Spot = new Vector2(-93.5f, 24.5f); // parede do fundo, do outro lado da caverna
    private const int SurgeCount = 4;

    private SpriteRenderer sr;
    private Light2D glow;
    private Vector3 basePosition;
    private bool taken;

    public static void Place(Scene scene)
    {
        ProgressData d = GameProgress.Data;
        if (d.lauraQuest != QuestState.Active || d.hasCandyBag) return;
        Vector3 pos = Spot;
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 4f, NavMesh.AllAreas)) pos = new Vector3(hit.position.x, hit.position.y, 0f);

        GameObject go = new GameObject("PaoDeQueijo");
        go.transform.position = pos;
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<CandyBagPickup>();
    }

    private void Start()
    {
        basePosition = transform.position;
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = KeyItems.GetSprite(KeyItem.CandyBag);
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        SpriteRenderer psr = p != null ? p.GetComponent<SpriteRenderer>() : null;
        if (psr != null) { sr.sortingLayerID = psr.sortingLayerID; sr.sortingOrder = psr.sortingOrder; }
        if (sr.sprite != null) transform.localScale = Vector3.one * (0.75f / Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y));
        glow = BossFx.AddLight(gameObject, new Color(1f, 0.85f, 0.45f), 1.1f, 3f);
    }

    private void Update()
    {
        if (taken) return;
        transform.position = basePosition + Vector3.up * (Mathf.Sin(Time.time * 2.4f) * 0.1f);
        if (glow != null) glow.intensity = 1.1f + Mathf.Sin(Time.time * 4f) * 0.3f;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        if (life == null || life.IsDead || GameUI.IsAnyModalOpen) return;
        if (Vector2.Distance(player.transform.position, basePosition) < 1.1f) StartCoroutine(Take(player.transform));
    }

    private IEnumerator Take(Transform player)
    {
        taken = true;
        sr.enabled = false;
        glow.enabled = false;
        GameProgress.Data.lauraQuest = QuestState.ReadyToTurnIn;
        KeyItems.Grant(KeyItem.CandyBag, basePosition);
        while (ItemCutscene.IsPlaying) yield return null;
        yield return new WaitForSeconds(0.3f);

        // Os slimes sentem o cheiro
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets != null && assets.slimePrefab != null && player != null)
        {
            if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(3f, 0.5f);
            for (int i = 0; i < SurgeCount; i++)
            {
                float a = (200f + i * 140f / (SurgeCount - 1)) * Mathf.Deg2Rad; // meia-lua entre o player e a saída
                Vector3 pos = player.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 4f;
                if (!NavMesh.SamplePosition(pos, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) continue;
                GameObject slime = Instantiate(assets.slimePrefab, new Vector3(hit.position.x, hit.position.y, 0f), Quaternion.identity);
                slime.name = "Slime do pão de queijo " + (i + 1);
                SceneManager.MoveGameObjectToScene(slime, gameObject.scene);
                EnemySpawnAnimation anim = slime.AddComponent<EnemySpawnAnimation>();
                anim.delay = 0.15f * i;
                anim.effectPrefab = assets.spawnEffectPrefab;
            }
        }
        Destroy(gameObject);
    }
}
