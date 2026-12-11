using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Cutscene de obtenção de item principal (TCC 3.2.4): barras de cinema, câmera vai até
/// a origem (chefe derrotado ou NPC), o item sobe brilhando, nome e descrição aparecem
/// na caixa de diálogo do jogo e o item voa até o player. Em seguida, se o item libera
/// uma mecânica, toca o tutorial dela (MechanicTutorial).
/// </summary>
public class ItemCutscene : MonoBehaviour
{
    /// <summary>O que aparece na cutscene (itens da Carteira ou outros, como os orbes azuis).</summary>
    public class Entry
    {
        public Sprite sprite;
        public string name;
        public string description;
        public string effect;
        public Mechanic? mechanic;
    }

    private static ItemCutscene runner;
    private readonly Queue<(Entry item, Vector3 source)> queue = new Queue<(Entry, Vector3)>();

    public static bool IsPlaying => runner != null && (runner.playing || runner.queue.Count > 0);
    private bool playing;

    public static void Play(KeyItem item, Vector3 source)
    {
        KeyItems.Info info = KeyItems.Get(item);
        Play(new Entry
        {
            sprite = KeyItems.GetSprite(item),
            name = info.name,
            description = info.description,
            effect = info.effect + ((item == KeyItem.GolemCore || item == KeyItem.HoneyCrown) && GameProgress.Data.hasCoffee
                ? "\nA caneca de café ganhou mais uma carga!" : ""),
            mechanic = MechanicTutorial.ForItem(item),
        }, source);
    }

    public static void Play(Entry item, Vector3 source)
    {
        if (runner == null)
        {
            GameObject go = new GameObject("[ItemCutscene]");
            DontDestroyOnLoad(go);
            runner = go.AddComponent<ItemCutscene>();
        }
        runner.queue.Enqueue((item, source));
        if (!runner.playing) runner.StartCoroutine(runner.RunQueue());
    }

    private IEnumerator RunQueue()
    {
        playing = true;
        while (queue.Count > 0)
        {
            var (item, source) = queue.Dequeue();
            yield return PlayOne(item, source);
        }
        playing = false;
    }

    private IEnumerator PlayOne(Entry item, Vector3 source)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        PlayerInputReader input = life != null ? life.input : null;
        if (input != null) input.DisablePlayerAction();
        Scene startScene = SceneManager.GetActiveScene();
        GameObject shown = null, focus = null;

        // Se a cena mudar no meio (morte, troca de mapa), a cutscene é encerrada sem erro
        bool Aborted() => SceneManager.GetActiveScene() != startScene;
        void Cleanup()
        {
            if (shown != null) Destroy(shown);
            if (focus != null) Destroy(focus);
            GameUI.Instance.CancelDialogue();
            GameUI.Instance.SetLetterbox(false);
            if (input != null) input.EnablePlayerAction();
        }

        GameUI.Instance.SetLetterbox(true);

        // Câmera desliza até a origem do item
        List<CinemachineVirtualCamera> cams = new List<CinemachineVirtualCamera>(FindObjectsOfType<CinemachineVirtualCamera>());
        focus = new GameObject("ItemCutsceneFocus");
        focus.transform.position = player != null ? player.transform.position : source;
        foreach (CinemachineVirtualCamera cam in cams) cam.Follow = focus.transform;
        yield return Move(focus.transform, source, 0.7f);
        if (Aborted()) { Cleanup(); yield break; }

        // Item surge e sobe brilhando
        shown = new GameObject("ItemShown");
        shown.transform.position = source;
        SpriteRenderer sr = shown.AddComponent<SpriteRenderer>();
        sr.sprite = item.sprite;
        SpriteRenderer reference = player != null ? player.GetComponent<SpriteRenderer>() : null;
        if (reference != null)
        {
            sr.sortingLayerID = reference.sortingLayerID;
            sr.sortingOrder = reference.sortingOrder + 60;
        }
        float size = sr.sprite != null ? Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y) : 1f;
        Vector3 baseScale = Vector3.one * (0.9f / Mathf.Max(0.01f, size));
        Light2D glow = shown.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.color = new Color(1f, 0.86f, 0.5f);
        glow.pointLightOuterRadius = 2.2f;
        glow.pointLightInnerRadius = 0.2f;

        ProgressionAssets assets = ProgressionAssets.Instance;
        if (assets != null && assets.itemGetSound != null)
            GameSfx.Play(assets.itemGetSound, 0.8f, 1f, 1f);

        for (float t = 0; t < 1.1f; t += Time.deltaTime)
        {
            if (Aborted() || shown == null) { Cleanup(); yield break; }
            float k = Mathf.SmoothStep(0, 1, t / 1.1f);
            shown.transform.position = source + Vector3.up * Mathf.Lerp(0.2f, 1.4f, k);
            shown.transform.localScale = baseScale * Mathf.Lerp(0.2f, 1f, k);
            glow.intensity = Mathf.Lerp(0f, 1.4f, k);
            yield return null;
        }

        // Nome e descrição na caixa de diálogo do jogo, com o item flutuando
        bool done = false;
        GameUI.Instance.ShowDialogue("Você obteve: " + item.name, new List<string> { item.description, item.effect }, () => done = true);
        float bob = 0f;
        Vector3 top = shown.transform.position;
        while (!done)
        {
            if (Aborted() || shown == null) { Cleanup(); yield break; }
            bob += Time.deltaTime;
            shown.transform.position = top + Vector3.up * Mathf.Sin(bob * 3f) * 0.08f;
            glow.intensity = 1.2f + Mathf.Sin(bob * 5f) * 0.25f;
            yield return null;
        }
        if (input != null) input.DisablePlayerAction(); // o diálogo reativa os controles ao fechar

        // Item voa até o player
        Vector3 start = shown.transform.position;
        StartCoroutine(Move(focus.transform, player != null ? player.transform.position : source, 0.5f));
        for (float t = 0; t < 0.5f && player != null; t += Time.deltaTime)
        {
            if (Aborted() || shown == null) { Cleanup(); yield break; }
            float k = t / 0.5f;
            shown.transform.position = Vector3.Lerp(start, player.transform.position + Vector3.up * 0.5f, k * k);
            shown.transform.localScale = baseScale * Mathf.Lerp(1f, 0.3f, k);
            yield return null;
        }
        Destroy(shown);

        foreach (CinemachineVirtualCamera cam in cams)
            if (cam != null && player != null) cam.Follow = player.transform;
        Destroy(focus);
        GameUI.Instance.SetLetterbox(false);
        yield return new WaitForSeconds(0.4f);

        if (item.mechanic.HasValue && !Aborted()) yield return MechanicTutorial.Run(item.mechanic.Value);

        if (input != null) input.EnablePlayerAction();
    }

    private static IEnumerator Move(Transform t, Vector3 target, float time)
    {
        Vector3 start = t.position;
        for (float e = 0; e < time && t != null; e += Time.deltaTime)
        {
            t.position = Vector3.Lerp(start, target, Mathf.SmoothStep(0, 1, e / time));
            yield return null;
        }
        if (t != null) t.position = target;
    }
}
