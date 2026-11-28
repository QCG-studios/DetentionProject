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
