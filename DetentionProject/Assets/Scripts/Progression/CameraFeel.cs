using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Câmera: olha um pouco para a frente do player e abre o enquadramento nas lutas de chefe
/// (fora das cutscenes, que têm a própria câmera).
/// </summary>
public class CameraFeel : MonoBehaviour
{
    private const float LookAhead = 0.8f, BossZoom = 1f;

    private class Cam
    {
        public CinemachineVirtualCamera cam;
        public CinemachineFramingTransposer body;
        public Vector3 baseOffset;
        public float baseZoom;
    }

    private readonly List<Cam> cams = new List<Cam>();
    private PlayerMovement player;
    private Vector2 ahead;
    private float zoom;
    private bool zooming;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        GameObject go = new GameObject("[CameraFeel]");
        DontDestroyOnLoad(go);
        CameraFeel f = go.AddComponent<CameraFeel>();
        SceneManager.sceneLoaded += (s, m) => { if (f != null) f.cams.Clear(); };
    }

    private void Collect()
    {
        ahead = Vector2.zero;
        zoom = 0f;
        foreach (CinemachineVirtualCamera c in FindObjectsOfType<CinemachineVirtualCamera>())
        {
            CinemachineFramingTransposer body = c.GetCinemachineComponent<CinemachineFramingTransposer>();
            cams.Add(new Cam { cam = c, body = body, baseOffset = body != null ? body.m_TrackedObjectOffset : Vector3.zero, baseZoom = c.m_Lens.OrthographicSize });
        }
    }

    private void LateUpdate()
    {
        if (cams.Count == 0) Collect();
        if (cams.Count == 0) return;
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            player = p != null ? p.GetComponent<PlayerMovement>() : null;
            if (player == null) return;
        }

        bool scripted = DirectorIntro.IsPlaying || ItemCutscene.IsPlaying || FightCamera.Active || GameUI.LetterboxOn;

        // A direção olhada é local ao player? O offset do Cinemachine gira com o alvo: desfaz o giro
        Vector2 want = scripted ? Vector2.zero : player.LastDirection.normalized * LookAhead * new Vector2(1f, 0.7f);
        ahead = Vector2.Lerp(ahead, want, 1f - Mathf.Exp(-1.6f * Time.deltaTime));
        bool flipped = Mathf.Abs(Mathf.DeltaAngle(player.transform.eulerAngles.y, 180f)) < 90f;

        bool fight = BossController.FightRunning && !scripted;
        zoom = Mathf.Lerp(zoom, fight ? BossZoom : 0f, 1f - Mathf.Exp(-2.5f * Time.deltaTime));
        bool applyZoom = !scripted && (fight || zooming);
        zooming = fight || zoom > 0.005f;

        foreach (Cam c in cams)
        {
            if (c.cam == null) continue;
            if (c.body != null)
                c.body.m_TrackedObjectOffset = c.baseOffset + (c.cam.Follow == player.transform ? new Vector3(flipped ? -ahead.x : ahead.x, ahead.y, 0f) : Vector3.zero);
            if (applyZoom) c.cam.m_Lens.OrthographicSize = c.baseZoom + (zooming ? zoom : 0f);
        }
        cams.RemoveAll(c => c.cam == null);
    }
}
