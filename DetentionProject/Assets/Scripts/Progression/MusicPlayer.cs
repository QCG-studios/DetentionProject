using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Música de fundo por cena (AudioLibrary), com troca suave. Nas arenas, a música muda quando a luta
/// começa e volta à da região quando o chefe cai. Respeita o volume de música das Configurações.
/// </summary>
public class MusicPlayer : MonoBehaviour
{
    private const float FadeTime = 1.2f;

    private class Deck
    {
        public AudioSource intro, loop;
        public AudioLibrary.Track track;
        public float level;
    }

    private readonly Deck[] decks = new Deck[2];
    private int active;
    private string playing = "";
    private float checkAt;

    /// <summary>Música tocando agora (teste automático).</summary>
    public static string Current { get; private set; } = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (AudioLibrary.Instance == null) return;
        GameObject go = new GameObject("[MusicPlayer]");
        DontDestroyOnLoad(go);
        go.AddComponent<MusicPlayer>();
    }

    private void Awake()
    {
        for (int i = 0; i < decks.Length; i++)
            decks[i] = new Deck { intro = NewSource(false), loop = NewSource(true) };
    }

    private AudioSource NewSource(bool loop)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;
        s.ignoreListenerPause = true;
        s.outputAudioMixerGroup = AudioLibrary.Instance.musicGroup;
        s.volume = 0f;
        return s;
    }

    private static string Desired(string scene)
    {
        switch (scene)
        {
            case nameof(Loader.Scene.MainMenu):
            case nameof(Loader.Scene.PlayerSelection):
                return "menu";
            case nameof(Loader.Scene.FirstFloor):
            case nameof(Loader.Scene.SchoolInteriors):
            case nameof(Loader.Scene.Tutorial):
                return "escola";
            case nameof(Loader.Scene.EastCampus):
            case nameof(Loader.Scene.WestCampus):
                return "campus";
            case nameof(Loader.Scene.Cave):
            case nameof(Loader.Scene.SlimeCave):
            case nameof(Loader.Scene.PinkForestConectionCave):
                return "caverna";
            case nameof(Loader.Scene.PinkForest):
                return "floresta";
            case nameof(Loader.Scene.UndergroundDungeon):
                return "subsolo";
            case nameof(Loader.Scene.QueenBeeBattle):
                return Arena(BossId.QueenBee, "chefe", "floresta");
            case nameof(Loader.Scene.GolemBattle):
                return Arena(BossId.Golem, "chefe", "caverna");
            case nameof(Loader.Scene.DirectorBattle):
                return Arena(BossId.Director, "diretor", "");
        }
        return null; // Loading e testes: mantém a que está tocando
    }

    private static string Arena(BossId id, string fight, string calm)
    {
        if (BossController.FightRunning) return fight;
        return GameProgress.IsBossDefeated(id) ? calm : "antes";
    }

    private void Update()
    {
        if (Time.unscaledTime >= checkAt)
        {
            checkAt = Time.unscaledTime + 0.25f;
            string want = Desired(SceneManager.GetActiveScene().name);
            if (want != null && want != playing) Switch(want);
        }

        for (int i = 0; i < decks.Length; i++)
        {
            Deck d = decks[i];
            float target = i == active && d.track != null ? 1f : 0f;
            d.level = Mathf.MoveTowards(d.level, target, Time.unscaledDeltaTime / FadeTime);
            float volume = d.track != null ? d.track.volume * d.level : 0f;
            d.intro.volume = d.loop.volume = volume;
            if (i != active && d.level <= 0f && d.track != null)
            {
                d.intro.Stop();
                d.loop.Stop();
                d.track = null;
            }
        }
    }

    private void Switch(string id)
    {
        playing = id;
        Current = id;
        active = 1 - active;
        Deck d = decks[active];
        d.intro.Stop();
        d.loop.Stop();
        d.level = 0f;
        d.track = AudioLibrary.Instance.Find(id);
        if (d.track == null || d.track.loop == null) { d.track = null; return; }

        double start = AudioSettings.dspTime + 0.15;
        d.loop.clip = d.track.loop;
        if (d.track.intro != null)
        {
            d.intro.clip = d.track.intro;
            d.intro.PlayScheduled(start);
            d.loop.PlayScheduled(start + (double)d.track.intro.samples / d.track.intro.frequency);
        }
        else d.loop.PlayScheduled(start);
    }
}
