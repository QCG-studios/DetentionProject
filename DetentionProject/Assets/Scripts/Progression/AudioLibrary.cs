using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Músicas e efeitos sonoros (arquivos que já estavam no projeto), em Resources/Progression/AudioLibrary.
/// </summary>
[CreateAssetMenu(menuName = "Progression/Audio Library", fileName = "AudioLibrary")]
public class AudioLibrary : ScriptableObject
{
    [System.Serializable]
    public class Track
    {
        public string id;
        [Tooltip("Opcional: toca uma vez e emenda no loop.")]
        public AudioClip intro;
        public AudioClip loop;
        [Range(0f, 1f)] public float volume = 0.5f;
    }

    [Header("Música")]
    public AudioMixerGroup musicGroup;
    public Track[] tracks;

    [Header("Golpes")]
    public AudioClip[] hitFlesh;
    public AudioClip[] hitStone;
    public AudioClip[] hitFinisher;
    public AudioClip enemyDeath;
    public AudioClip playerHurt;
    public AudioClip explosion;

    [Header("Passos")]
    public AudioClip stepGrass;
    public AudioClip stepStone;
    public AudioClip stepWood;

    [Header("Interface e mundo")]
    public AudioClip confirm;
    public AudioClip denied;
    public AudioClip objective;
    public AudioClip dialogueBlip;
    public AudioClip chest;
    public AudioClip bossIntro;
    public AudioClip bossDefeated;
    public AudioClip[] thunder;

    private static AudioLibrary instance;
    public static AudioLibrary Instance
    {
        get
        {
            if (instance == null) instance = Resources.Load<AudioLibrary>("Progression/AudioLibrary");
            return instance;
        }
    }

    public Track Find(string id)
    {
        if (tracks != null && !string.IsNullOrEmpty(id))
            foreach (Track t in tracks)
                if (t.id == id) return t;
        return null;
    }
}
