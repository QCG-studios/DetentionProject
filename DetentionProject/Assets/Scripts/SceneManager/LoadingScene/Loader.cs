using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Troca de cena: escurece a tela, carrega por trás e clareia na cena nova.</summary>
public static class Loader {

    private class LoadingMonoBehaviour : MonoBehaviour { }

    public enum Scene {
        MainMenu,
        PlayerSelection,
        Loading,
        FirstFloor,
        TestScene,
        EastCampus,
        WestCampus,
        UndergroundDungeon,
        Tutorial,
        PinkForest,
        QueenBeeBattle,
        GolemBattle,
        DirectorBattle,
        SchoolInteriors,
        Cave,
        SlimeCave,
        PinkForestConectionCave,
    }

    private const float FadeOut = 0.22f, FadeIn = 0.28f;

    private static LoadingMonoBehaviour runner;
    private static AsyncOperation loadingAsyncOperation;

    /// <summary>Trocando de cena (o player não anda, não ataca e não toma dano).</summary>
    public static bool IsLoading { get; private set; }

    public static void Load(Scene scene) {
        if (IsLoading) return;
        if (runner == null) {
            GameObject go = new GameObject("[Loader]");
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<LoadingMonoBehaviour>();
        }
        IsLoading = true;
        runner.StartCoroutine(LoadRoutine(scene));
    }

    private static IEnumerator LoadRoutine(Scene scene) {
        PlayerInputReader input = PlayerInput();
        if (input != null) input.DisablePlayerAction();

        yield return GameUI.Instance.FadeTo(1f, FadeOut);
        Time.timeScale = 1f;

        loadingAsyncOperation = SceneManager.LoadSceneAsync(scene.ToString());
        while (loadingAsyncOperation != null && !loadingAsyncOperation.isDone) yield return null;
        loadingAsyncOperation = null;
        yield return null; // um quadro para a cena nova se arrumar (câmera, player, chefes)

        IsLoading = false;
        input = PlayerInput();
        if (input != null && !GameUI.ControlsHeld) input.EnablePlayerAction();
        yield return GameUI.Instance.FadeTo(0f, FadeIn);
    }

    private static PlayerInputReader PlayerInput() {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        return life != null && !life.IsDead ? life.input : null;
    }

    public static float GetLoadingProgress() {
        return loadingAsyncOperation != null ? loadingAsyncOperation.progress : 1f;
    }

    /// <summary>Chamado pela cena Loading (não é mais usada nas trocas de cena).</summary>
    public static void LoaderCallback() { }

    public static UnityEngine.SceneManagement.Scene GetCurrentScene()
    {
        return SceneManager.GetActiveScene();
    }
}
