using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gerenciador persistente criado automaticamente. Cuida de:
/// - posicionar o player no spawn correto ao trocar de cena;
/// - reviver o player depois da morte;
/// - remover players / SoundManagers duplicados;
/// - configurar chefes e bloqueios de cada cena;
/// - mostrar o objetivo atual no HUD.
/// </summary>
public class ProgressionManager : MonoBehaviour
{
    public static ProgressionManager Instance { get; private set; }

    private static readonly HashSet<string> MenuScenes = new HashSet<string>
    {
        Loader.Scene.MainMenu.ToString(),
        Loader.Scene.PlayerSelection.ToString(),
    };

    private int pendingSpawn = -1;
    private string previousScene;
    private string currentScene;
    private bool reviving;
    private bool toCheckpoint;
    private bool respawning;
    private readonly Dictionary<string, Vector3> arrivalPositions = new Dictionary<string, Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("[ProgressionManager]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<ProgressionManager>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameProgress.OnProgressChanged += OnProgressChanged;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        GameProgress.OnProgressChanged -= OnProgressChanged;
    }

    private void OnProgressChanged()
    {
        if (currentScene != null && !MenuScenes.Contains(currentScene))
            GameUI.Instance.RefreshObjective();
    }

    /// <summary>Chamado por MapTransition / Door / Stair antes de carregar a próxima cena.</summary>
    public static void SetPendingSpawn(int spawnPoint)
    {
        if (Instance != null) Instance.pendingSpawn = spawnPoint;
    }

    /// <summary>Chamado pelo PlayerLife depois da animação de morte.</summary>
    public static void RespawnAfterDeath()
    {
        if (Instance == null) return;
        Instance.StartCoroutine(Instance.RespawnRoutine());
    }

    /// <summary>
    /// Morte: escurece a tela e recarrega direto a cena da última cafeteira (ou a atual).
    /// Não usa a tela de Loading: carregar por ela a partir da morte deixava o jogo preso
    /// no Loading com o player estático.
    /// </summary>
    private IEnumerator RespawnRoutine()
    {
        if (respawning) yield break;
        respawning = true;

        yield return GameUI.Instance.FadeTo(1f, 0.5f);
        Time.timeScale = 1f;

        ProgressData d = GameProgress.Data;
        string target = SceneManager.GetActiveScene().name;
        toCheckpoint = false;
        if (d.hasCheckpoint && !string.IsNullOrEmpty(d.checkpointScene) && Application.CanStreamedLevelBeLoaded(d.checkpointScene))
        {
            target = d.checkpointScene;
            toCheckpoint = true;
        }
        reviving = true;
        pendingSpawn = -1;

        AsyncOperation op = SceneManager.LoadSceneAsync(target);
        while (op != null && !op.isDone) yield return null;

        yield return new WaitForSecondsRealtime(0.2f);
        yield return GameUI.Instance.FadeTo(0f, 0.5f);
        respawning = false;
    }

    /// <summary>Botão "Continuar": volta para a última cafeteira (ou para a escola).</summary>
    public static void ContinueGame()
    {
        if (Instance != null && Instance.TryLoadCheckpoint()) return;
        Loader.Load(Loader.Scene.FirstFloor);
    }

    private bool TryLoadCheckpoint()
    {
        ProgressData d = GameProgress.Data;
        if (!d.hasCheckpoint || string.IsNullOrEmpty(d.checkpointScene)) return false;
        if (!System.Enum.TryParse(d.checkpointScene, out Loader.Scene target)) return false;
        toCheckpoint = true;
        Loader.Load(target);
        return true;
    }

    /// <summary>Chamado ao iniciar um jogo novo.</summary>
    public static void ResetSession()
    {
        if (Instance == null) return;
        Instance.pendingSpawn = -1;
        Instance.reviving = false;
        Instance.arrivalPositions.Clear();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == Loader.Scene.Loading.ToString())
        {
            GameUI.Instance.HideBossBar();
            GameUI.Instance.SetObjectiveVisible(false);
            return;
        }

        previousScene = currentScene;
        currentScene = scene.name;

        if (MenuScenes.Contains(scene.name))
        {
            CleanupPersistentObjects();
            GameUI.Instance.HideAll();
            pendingSpawn = -1;
            reviving = false;
            arrivalPositions.Clear();
            return;
        }

        GameUI.Instance.CancelDialogue();
        RemoveDuplicates(scene, "SoundManager");
        GameObject player = RemoveDuplicates(scene, "Player");
        if (player == null) player = SpawnMissingPlayer(scene);
        EnsureSoundManager(scene);

        if (player != null)
        {
            // Garante que o player continue existindo na próxima cena, mesmo em cenas
            // que não têm o PreserveOnLoad (ex.: Caverna, Tutorial).
            if (player.scene == scene && player.transform.parent == null)
                DontDestroyOnLoad(player);

            if (player.GetComponent<PlayerItems>() == null)
                player.AddComponent<PlayerItems>();
            if (player.GetComponent<PlayerOrbs>() == null)
                player.AddComponent<PlayerOrbs>();

            PlacePlayer(player, scene);

            if (reviving)
            {
                PlayerLife life = player.GetComponent<PlayerLife>();
                if (life != null) life.Revive();
                PlayerItems.RefillCoffee();
                PlayerOrbs.Refill();
            }

            // A barra da cena nova começa cheia: mostra a vida de verdade
            PlayerLife current = player.GetComponent<PlayerLife>();
            if (current != null) current.BroadcastHealth();
        }
        reviving = false;
        toCheckpoint = false;
        pendingSpawn = -1;

        SceneRules.Apply(scene);

        GameUI.Instance.HideBossBar();
        GameUI.Instance.SetObjectiveVisible(true);
    }

    private void PlacePlayer(GameObject player, Scene scene)
    {
        bool sameSceneReload = previousScene == scene.name;

        ProgressData d = GameProgress.Data;
        if (toCheckpoint && d.hasCheckpoint && d.checkpointScene == scene.name)
        {
            Vector3 cp = new Vector3(d.checkpointX, d.checkpointY, 0);
            MovePlayer(player, cp);
            arrivalPositions[scene.name] = cp;
            return;
        }

        if (reviving && arrivalPositions.TryGetValue(scene.name, out Vector3 arrival))
        {
            MovePlayer(player, arrival);
            return;
        }

        if (pendingSpawn >= 0)
        {
            GameObject spawn = FindSpawn(scene, "SpawnPoint" + pendingSpawn);
            if (spawn != null)
            {
                MovePlayer(player, spawn.transform.position);
            }
            else if (!TryPlaceNearReturnTransition(player, scene))
            {
                Debug.LogWarning($"SpawnPoint{pendingSpawn} não existe em {scene.name}");
            }
        }

        if (!sameSceneReload || !arrivalPositions.ContainsKey(scene.name))
            arrivalPositions[scene.name] = player.transform.position;
    }

    /// <summary>
    /// Só a escola cria o player sozinha (MapInitialize). Ao continuar/reaparecer em outra
    /// área, o player é criado aqui.
    /// </summary>
    private static GameObject SpawnMissingPlayer(Scene scene)
    {
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets == null || assets.playerPrefab == null) return null;
        GameObject spawn = FindSpawn(scene, "SpawnPoint1");
        Vector3 pos = spawn != null ? spawn.transform.position : Vector3.zero;
        GameObject player = Instantiate(assets.playerPrefab, pos, Quaternion.identity);
        player.name = assets.playerPrefab.name;
        DontDestroyOnLoad(player);
        return player;
    }

    private static void EnsureSoundManager(Scene scene)
    {
        if (GameObject.FindGameObjectWithTag("SoundManager") != null) return;
        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets == null || assets.soundManagerPrefab == null) return;
        GameObject sm = Instantiate(assets.soundManagerPrefab);
        sm.name = assets.soundManagerPrefab.name;
        DontDestroyOnLoad(sm);
    }

    private static void MovePlayer(GameObject player, Vector3 position)
    {
        position.z = player.transform.position.z;
        player.transform.position = position;
        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = position;
            if (rb.bodyType == RigidbodyType2D.Dynamic) rb.velocity = Vector2.zero;
        }
    }

    private static GameObject FindSpawn(Scene scene, string tag)
    {
        GameObject[] spawns;
        try
        {
            spawns = GameObject.FindGameObjectsWithTag(tag);
        }
        catch (UnityException)
        {
            return null; // tag não existe
        }
        foreach (GameObject s in spawns)
        {
            if (s.scene == scene) return s;
        }
        return spawns.Length > 0 ? spawns[0] : null;
    }

    /// <summary>
    /// Se o spawn configurado não existir, coloca o player logo abaixo da transição
    /// que leva de volta para a cena anterior (evita o player aparecer em lugar aleatório).
    /// </summary>
    private bool TryPlaceNearReturnTransition(GameObject player, Scene scene)
    {
        if (string.IsNullOrEmpty(previousScene)) return false;
        if (!System.Enum.TryParse(previousScene, out Loader.Scene prev)) return false;

        foreach (MapTransition t in FindObjectsOfType<MapTransition>())
        {
            if (t.gameObject.scene != scene || t.Destination != prev) continue;
            Collider2D col = t.GetComponent<Collider2D>();
            Vector3 pos = col != null
                ? new Vector3(col.bounds.center.x, col.bounds.min.y - 1f, 0)
                : t.transform.position + Vector3.down * 2f;
            MovePlayer(player, pos);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Mantém só um objeto com a tag (o que já veio de outra cena) e remove os
    /// que vieram junto com a cena recém-carregada.
    /// </summary>
    private static GameObject RemoveDuplicates(Scene scene, string tag)
    {
        GameObject[] found = GameObject.FindGameObjectsWithTag(tag);
        if (found.Length == 0) return null;

        GameObject keep = null;
        foreach (GameObject go in found)
        {
            if (go.scene != scene) { keep = go; break; }
        }
        if (keep == null) return found[0];

        foreach (GameObject go in found)
        {
            if (go == keep || go.scene != scene) continue;
            if (tag == "Player") RetargetCameras(go, keep);
            go.SetActive(false);
            Destroy(go);
        }
        return keep;
    }

    private static void RetargetCameras(GameObject from, GameObject to)
    {
        foreach (CinemachineVirtualCamera cam in FindObjectsOfType<CinemachineVirtualCamera>())
        {
            if (cam.Follow == from.transform || cam.Follow == null) cam.Follow = to.transform;
            if (cam.LookAt == from.transform) cam.LookAt = to.transform;
        }
    }

    /// <summary>
    /// Ao voltar ao menu, destrói o player persistente. Sem isso o player antigo
    /// (com o personagem antigo e vida atual) voltava no próximo jogo.
    /// </summary>
    private static void CleanupPersistentObjects()
    {
        foreach (GameObject go in GameObject.FindGameObjectsWithTag("Player"))
        {
            if (go.scene.name == "DontDestroyOnLoad")
            {
                go.SetActive(false);
                Destroy(go);
            }
        }
    }
}
