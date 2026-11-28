using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Os fundos dos menus são imagens de 1920x1080 centralizadas num Canvas que escala pela
/// largura. Em telas mais altas que 16:9 (ex.: 16:10, 1440x900) sobravam faixas em cima e
/// embaixo. Aqui essas imagens passam a cobrir a tela inteira (cortando as bordas se precisar),
/// em qualquer proporção.
/// </summary>
public static class MenuBackgroundFit
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Fit(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Fit(scene);

    private static void Fit(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Image img in root.GetComponentsInChildren<Image>(true))
            {
                RectTransform rt = img.rectTransform;
                if (img.GetComponent<AspectRatioFitter>() != null) continue;
                // Fundo de tela cheia "desenhado" em 1920x1080 com âncora no centro
                bool centered = rt.anchorMin == new Vector2(0.5f, 0.5f) && rt.anchorMax == new Vector2(0.5f, 0.5f);
                if (!centered) continue;

                // Fundo de cor sólida "do tamanho da tela" (ex.: tela de loading): estica para a tela toda
                if (img.sprite == null && rt.sizeDelta.x >= 1900f && rt.sizeDelta.y >= 1060f)
                {
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.sizeDelta = Vector2.zero;
                    rt.anchoredPosition = Vector2.zero;
                    continue;
                }

                bool fullHd = Mathf.Abs(rt.sizeDelta.x - 1920f) < 2f && Mathf.Abs(rt.sizeDelta.y - 1080f) < 2f;
                if (!fullHd) continue;

                AspectRatioFitter fitter = img.gameObject.AddComponent<AspectRatioFitter>();
                // Tela de loading: o desenho tem texto e personagem nas bordas, então aparece inteiro
                // (o fundo preto completa a tela). Menus: o céu estrelado cobre a tela toda.
                fitter.aspectMode = scene.name == "Loading"
                    ? AspectRatioFitter.AspectMode.FitInParent
                    : AspectRatioFitter.AspectMode.EnvelopeParent;

                // A barra de progresso foi posicionada sobre a moldura desenhada na imagem de loading:
                // passa a ser filha da imagem (mesmas âncoras), para continuar alinhada em qualquer tela.
                if (scene.name == "Loading")
                {
                    foreach (RectTransform bar in root.GetComponentsInChildren<RectTransform>(true))
                        if (bar.name == "LoadingBar" && bar.parent != rt) bar.SetParent(rt, false);
                }
                fitter.aspectRatio = 1920f / 1080f;
            }
        }
    }
}
