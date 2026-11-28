using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efeitos sonoros de tiros, projéteis e explosões (arquivos do próprio jogo, referenciados no
/// ProgressionAssets). Toca pelo grupo "SoundEffects" do AudioMixer, então respeita o volume
/// de efeitos das Configurações. O mesmo som não repete em menos de ~0,06 s: uma rajada de
/// 16 ferrões soa como um disparo, não como 16 sobrepostos.
/// </summary>
public static class GameSfx
{
    private const int PoolSize = 10;
    private const float MinInterval = 0.06f;

    private static AudioSource[] pool;
    private static int next;
    private static readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();

    /// <summary>Quantas vezes cada som tocou (usado pelo teste automático).</summary>
    public static readonly Dictionary<string, int> PlayCount = new Dictionary<string, int>();

    public static void Play(AudioClip clip, float volume = 1f, float pitchMin = 0.92f, float pitchMax = 1.08f)
    {
        if (clip == null) return;
        if (lastPlayed.TryGetValue(clip, out float last) && Time.unscaledTime - last < MinInterval) return;
        lastPlayed[clip] = Time.unscaledTime;

        EnsurePool();
        AudioSource source = pool[next];
        next = (next + 1) % pool.Length;
        source.pitch = Random.Range(pitchMin, pitchMax);
        source.PlayOneShot(clip, volume);

        PlayCount.TryGetValue(clip.name, out int n);
        PlayCount[clip.name] = n + 1;
    }

    private static void EnsurePool()
    {
        if (pool != null && pool[0] != null) return;
        GameObject go = new GameObject("[GameSfx]");
        Object.DontDestroyOnLoad(go);
        ProgressionAssets assets = ProgressionAssets.Instance;
        pool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f; // 2D: o jogo é visto de cima, a câmera segue o player
            if (assets != null) s.outputAudioMixerGroup = assets.sfxMixerGroup;
            pool[i] = s;
        }
    }
}
