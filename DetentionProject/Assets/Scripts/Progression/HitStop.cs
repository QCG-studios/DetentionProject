using System.Collections;
using UnityEngine;

/// <summary>
/// "Hit stop": congela o jogo por alguns centésimos de segundo quando um golpe acerta,
/// para o impacto ficar mais forte. Não age com o jogo pausado. Um golpe mais forte no meio
/// de um mais fraco estende a pausa.
/// </summary>
public class HitStop : MonoBehaviour
{
    public const float Light = 0.04f;   // golpe comum
    public const float Medium = 0.09f;  // golpe que mata / terceiro do combo
    public const float Heavy = 0.12f;   // o player tomou dano

    private static HitStop instance;
    private bool running;
    private bool slowMotion;
    private float until;

    private static HitStop Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("[HitStop]");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<HitStop>();
            }
            return instance;
        }
    }

    public static void Trigger(float duration)
    {
        if (Time.timeScale == 0f) return;
        Instance.until = Mathf.Max(Instance.until, Time.unscaledTime + duration);
        if (!Instance.running) Instance.StartCoroutine(Instance.Run());
    }

    private IEnumerator Run()
    {
        running = true;
        float previous = Time.timeScale;
        Time.timeScale = 0.05f;
        while (Time.unscaledTime < until) yield return null;
        // Se alguém pausou nesse meio tempo, não desfaz a pausa
        if (Time.timeScale == 0.05f) Time.timeScale = previous;
        running = false;
    }

    /// <summary>Câmera lenta (queda de um chefe).</summary>
    public static void SlowMotion(float scale, float duration)
    {
        if (Time.timeScale == 0f || Instance.slowMotion) return;
        Instance.StartCoroutine(Instance.Slow(scale, duration));
    }

    private IEnumerator Slow(float scale, float duration)
    {
        slowMotion = true;
        Time.timeScale = scale;
        float end = Time.unscaledTime + duration;
        while (Time.unscaledTime < end) yield return null;
        if (Time.timeScale != 0f) Time.timeScale = 1f;
        slowMotion = false;
    }
}
