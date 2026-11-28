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
                bool fullHd = Mathf.Abs(rt.sizeDelta.x - 1920f) < 2f && Mathf.Abs(rt.sizeDelta.y - 1080f) < 2f;
                if (!centered || !fullHd) continue;

                AspectRatioFitter fitter = img.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = 1920f / 1080f;
            }
        }
    }
}
