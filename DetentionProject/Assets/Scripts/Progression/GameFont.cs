using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Fonte do jogo: Pixelify Sans (SIL Open Font License, uso livre inclusive comercial;
/// licença em Resources/Fonts/PixelifySans-OFL.txt). Tem todos os acentos do português.
///
/// O asset do TextMesh Pro é criado em tempo de execução a partir do .ttf (atlas dinâmico),
/// e os textos que usavam as fontes antigas (quadriana / minecraft) passam a usar a nova
/// em todas as cenas, sem precisar editar cada tela.
/// </summary>
public class GameFont : MonoBehaviour
{
    private static TMP_FontAsset asset;
    private static readonly string[] OldFonts = { "quadriana", "minecraft" };

    public static TMP_FontAsset Asset
    {
        get
        {
            if (asset != null) return asset;
            Font source = Resources.Load<Font>("Fonts/PixelifySans");
            if (source != null)
            {
                asset = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (asset != null)
                {
                    asset.name = "Pixelify Sans (runtime)";
                    // Caracteres que faltarem caem na fonte padrão do TMP
                    if (TMP_Settings.defaultFontAsset != null)
                        asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
                }
            }
            if (asset == null) asset = TMP_Settings.defaultFontAsset;
            return asset;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        GameObject go = new GameObject("[GameFont]");
        DontDestroyOnLoad(go);
        go.AddComponent<GameFont>();
    }

    private void Awake()
    {
        SceneManager.sceneLoaded += (s, m) => ReplaceAll();
    }

    private IEnumerator Start()
    {
        // Textos criados depois (listas de diálogo, objetos instanciados) também são trocados
        WaitForSecondsRealtime wait = new WaitForSecondsRealtime(0.5f);
        while (true)
        {
            ReplaceAll();
            yield return wait;
        }
    }

    public static void ReplaceAll()
    {
        TMP_FontAsset target = Asset;
        if (target == null) return;
        foreach (TMP_Text text in FindObjectsOfType<TMP_Text>(true))
        {
            if (text.font == null || text.font == target) continue;
            string n = text.font.name.ToLower();
            foreach (string old in OldFonts)
            {
                if (n.Contains(old))
                {
                    text.font = target;
                    break;
                }
            }
        }
    }
}
