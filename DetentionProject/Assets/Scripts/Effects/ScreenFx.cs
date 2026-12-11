using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Bordas vermelhas da tela (vinheta do pós-processamento): um pulso ao tomar dano e um
/// batimento leve enquanto a vida está baixa.
/// </summary>
public class ScreenFx : MonoBehaviour
{
    private static ScreenFx instance;
    private Volume volume;
    private float hurt;

    /// <summary>0 = vida boa; até 1 = por um fio.</summary>
    public static float LowHealth { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        GameObject go = new GameObject("[ScreenFx]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ScreenFx>();
        instance.volume = go.AddComponent<Volume>();
        instance.volume.isGlobal = true;
        instance.volume.priority = 100f;
        instance.volume.weight = 0f;
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        Vignette vignette = profile.Add<Vignette>(true);
        vignette.color.Override(new Color(0.75f, 0.05f, 0.08f));
        vignette.intensity.Override(0.46f);
        vignette.smoothness.Override(0.6f);
        instance.volume.sharedProfile = profile;
    }

    /// <summary>O player tomou dano.</summary>
    public static void Hurt()
    {
        if (instance != null) instance.hurt = 1f;
    }

    private void Update()
    {
        hurt = Mathf.MoveTowards(hurt, 0f, Time.unscaledDeltaTime * 2.2f);
        float low = LowHealth > 0f ? LowHealth * (0.35f + 0.25f * Mathf.Sin(Time.time * 5f)) : 0f;
        float weight = Mathf.Clamp01(Mathf.Max(hurt, low));
        volume.weight = weight;
        volume.enabled = weight > 0.001f;
    }
}
