using UnityEngine;

/// <summary>
/// Referências de assets usadas pela progressão em tempo de execução
/// (fica em Resources/Progression/ProgressionAssets).
/// </summary>
[CreateAssetMenu(menuName = "Progression/Progression Assets", fileName = "ProgressionAssets")]
public class ProgressionAssets : ScriptableObject
{
    [Tooltip("NPC da quest opcional das gárgulas, colocado no Campus Leste.")]
    public GameObject ronaldaPrefab;
    [Tooltip("Posição da Ronalda em relação à Laura no Campus Leste.")]
    public Vector2 ronaldaOffsetFromLaura = new Vector2(2.5f, 0f);

    [Tooltip("Gabriela (missão dos orbes azuis), numa sala de aula dos Interiores da escola.")]
    public GameObject gabrielaPrefab;
    [Tooltip("Marcelo, irmão da Gabriela, que aparece cercado de slimes no Campus Leste durante a missão.")]
    public GameObject marceloPrefab;
    [Tooltip("Otton, na Caverna: missão de slimes que dá um orbe.")]
    public GameObject ottoPrefab;

    [Tooltip("Espada que fica na sala do diretor (Interiores da escola).")]
    public GameObject swordPrefab;
    [Tooltip("Posição da espada na cena SchoolInteriors (sala do diretor, na frente da mesa).")]
    public Vector2 swordPosition = new Vector2(-15.5f, 41.5f);
    [Tooltip("Slime da missão da Alice.")]
    public GameObject slimePrefab;
    [Tooltip("Efeito de partículas quando um inimigo surge.")]
    public GameObject spawnEffectPrefab;

    [Header("Player (para Continuar / reaparecer em qualquer cena)")]
    public GameObject playerPrefab;
    public GameObject soundManagerPrefab;

    [Header("Cafeteira")]
    public Vector2 cafeteriaSize = new Vector2(1f, 1.5f);

    [Header("Ícones de tecla (tutoriais)")]
    public Sprite keyAttack;
    public Sprite keyUseItem;
    public Sprite keyUltimate;
    public Sprite keyInteract;
    public Sprite keyOrb;

    [Header("Rainha: lacaio invocado na luta (Abelha Soldado)")]
    public GameObject queenMinionPrefab;

    [Header("Preenchimento dos mapas (MapFill)")]
    public GameObject krokaPrefab;
    public GameObject gargoylePrefab;
    public GameObject fireSkullPrefab;
    public GameObject torchPrefab;
    public GameObject chestPrefab;
    public GameObject spikesPrefab;

    [Header("Sons de tiros e explosões (grupo SoundEffects do mixer)")]
    public UnityEngine.Audio.AudioMixerGroup sfxMixerGroup;
    public AudioClip shotSound;      // ferrões e projéteis dos inimigos/chefes
    public AudioClip rockSound;      // pedras do Golem (arremesso e queda)
    public AudioClip slamSound;      // golpe pesado do Golem no chão
    public AudioClip fireballSound;  // bola de fogo do player
    public AudioClip orbSound;       // explosão do orbe azul
    public AudioClip transformChargeSound; // Diretor virando dragão: carga
    public AudioClip transformBurstSound;  // Diretor virando dragão: explosão e rugido
    public AudioClip cutInSound;           // faixa do personagem que vem ajudar
    public AudioClip slashSound;           // espadada dele

    [Header("Sons")]
    public AudioClip itemGetSound;
    public AudioClip uiMoveSound;
    public AudioClip walletOpenSound;
    public AudioClip walletCloseSound;
    public AudioClip drinkSound;
    public AudioClip healSound;
    public AudioClip restSound;

    private static ProgressionAssets instance;

    public static ProgressionAssets Instance
    {
        get
        {
            if (instance == null) instance = Resources.Load<ProgressionAssets>("Progression/ProgressionAssets");
            return instance;
        }
    }
}
