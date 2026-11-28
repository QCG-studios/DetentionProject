using System.Collections;
using UnityEngine;

/// <summary>
/// "Hit stop": congela o jogo por alguns centésimos de segundo quando um golpe acerta,
/// para o impacto ficar mais forte. Não age com o jogo pausado.
/// </summary>
public class HitStop : MonoBehaviour
{
    private static HitStop instance;
    private bool running;

    public static void Trigger(float duration)
    {
        if (Time.timeScale == 0f) return;
        if (instance == null)
        {
            GameObject go = new GameObject("[HitStop]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HitStop>();
        }
        if (!instance.running) instance.StartCoroutine(instance.Run(duration));
    }

    private IEnumerator Run(float duration)
    {
        running = true;
        float previous = Time.timeScale;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(duration);
        // Se alguém pausou nesse meio tempo, não desfaz a pausa
        if (Time.timeScale == 0.05f) Time.timeScale = previous;
        running = false;
    }
}
