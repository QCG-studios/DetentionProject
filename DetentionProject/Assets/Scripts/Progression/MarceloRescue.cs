using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Missão da Gabriela: o irmão dela, Marcelo, está cercado de slimes no Campus Leste.
/// Cria o Marcelo e os slimes (SceneRules) e conta os slimes derrotados.
/// </summary>
public static class MarceloRescue
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        EnemyLife.OnEnemyKilled -= OnEnemyKilled;
        EnemyLife.OnEnemyKilled += OnEnemyKilled;
    }

    /// <summary>O Marcelo saiu da escola: some do corredor desde o fim da missão da Alice até ser salvo.</summary>
    public static bool IsAwayFromSchool
    {
        get
        {
            ProgressData d = GameProgress.Data;
            return d.aliceStep == AliceStep.Done && d.gabrielaStep <= GabrielaStep.FindMarcelo;
        }
    }

    /// <summary>Slimes em volta do Marcelo (só os que ainda faltam derrotar).</summary>
    public static void SpawnSlimes(Scene scene, Vector3 center)
    {
        ProgressData d = GameProgress.Data;
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets == null || assets.slimePrefab == null) return;

        int remaining = GameProgress.MarceloSlimes - d.marceloSlimeKills;
        for (int i = 0; i < remaining; i++)
        {
            float angle = (i * 360f / GameProgress.MarceloSlimes + 20f) * Mathf.Deg2Rad;
            Vector3 pos = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * 2.2f;
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                pos = new Vector3(hit.position.x, hit.position.y, 0);
            GameObject slime = Object.Instantiate(assets.slimePrefab, pos, Quaternion.identity);
            slime.name = "Slime do Marcelo " + (i + 1);
            SceneManager.MoveGameObjectToScene(slime, scene);
            slime.AddComponent<MarceloSlimeMarker>();
        }
    }

    private static void OnEnemyKilled(EnemyLife enemy)
    {
        if (enemy.GetComponent<MarceloSlimeMarker>() == null) return;
        ProgressData d = GameProgress.Data;
        if (d.gabrielaStep != GabrielaStep.FindMarcelo) return;

        d.marceloSlimeKills++;
        if (d.marceloSlimeKills >= GameProgress.MarceloSlimes)
            GameUI.Instance.ShowMessage("Os slimes foram derrotados! Fale com o Marcelo.");
        GameProgress.Save();
    }

    /// <summary>Depois de agradecer, o Marcelo volta para a escola (some do campus).</summary>
    public static void LeaveForSchool(GameObject marcelo)
    {
        GameUI.Instance.StartCoroutine(Leave(marcelo));
    }

    private static IEnumerator Leave(GameObject marcelo)
    {
        while (ItemCutscene.IsPlaying || GameUI.IsAnyModalOpen) yield return null;
        if (marcelo == null) yield break;

        // Desaparece aos poucos (ele "foi embora")
        Transform root = marcelo.transform.root;
        SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>();
        for (float t = 0; t < 0.8f && root != null; t += Time.deltaTime)
        {
            foreach (SpriteRenderer r in renderers)
            {
                if (r == null) continue;
                Color c = r.color;
                c.a = 1f - t / 0.8f;
                r.color = c;
            }
            yield return null;
        }
        if (root != null) Object.Destroy(root.gameObject);
    }
}

/// <summary>Marca os slimes que cercam o Marcelo.</summary>
public class MarceloSlimeMarker : MonoBehaviour { }
