using UnityEngine;

/// <summary>
/// Referências de assets usadas pela progressão em tempo de execução
/// (fica em Resources/Progression/ProgressionAssets).
/// </summary>
[CreateAssetMenu(menuName = "Progression/Progression Assets", fileName = "ProgressionAssets")]
public class ProgressionAssets : ScriptableObject
{
    [Tooltip("NPC da quest opcional das gosmas, colocado no Campus Leste.")]
    public GameObject ronaldaPrefab;
    [Tooltip("Posição da Ronalda em relação à Laura no Campus Leste.")]
    public Vector2 ronaldaOffsetFromLaura = new Vector2(2.5f, 0f);

    [Tooltip("Espada que fica na sala do diretor (Interiores da escola).")]
    public GameObject swordPrefab;
    [Tooltip("Posição da espada na cena SchoolInteriors (sala do diretor, na frente da mesa).")]
    public Vector2 swordPosition = new Vector2(-15.5f, 41.5f);
    [Tooltip("Slime da missão da Alice.")]
    public GameObject slimePrefab;
    [Tooltip("Efeito de partículas quando um inimigo surge.")]
    public GameObject spawnEffectPrefab;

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
