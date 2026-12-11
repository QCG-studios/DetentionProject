using System.Collections.Generic;
using Cinemachine;
using UnityEngine;

/// <summary>
/// Enquadra o player e o chefe por um instante (a espadada do outro personagem acontece no chefe, que
/// pode estar fora da tela) e devolve a câmera ao player. Se for destruída no meio, também devolve.
/// </summary>
public class FightCamera : MonoBehaviour
{
    /// <summary>Enquadrando uma luta agora.</summary>
    public static bool Active => count > 0;
    private static int count;
    private void Awake() => count++;

    private const float WideZoom = 7.6f, ReturnTime = 0.5f;

    private readonly List<CinemachineVirtualCamera> cams = new List<CinemachineVirtualCamera>();
    private Transform player, target;
    private Vector3 targetOffset;
    private float baseZoom = 6f, zoom, returning = -1f;

    public static FightCamera Frame(Transform player, Transform target, Vector3 targetOffset)
    {
        GameObject go = new GameObject("EnquadraLuta");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, target.gameObject.scene);
        FightCamera c = go.AddComponent<FightCamera>();
        c.player = player;
        c.target = target;
        c.targetOffset = targetOffset;
        c.cams.AddRange(FindObjectsOfType<CinemachineVirtualCamera>());
        if (c.cams.Count > 0) c.baseZoom = c.cams[0].m_Lens.OrthographicSize;
        c.zoom = c.baseZoom;
        go.transform.position = player.position;
        foreach (CinemachineVirtualCamera cam in c.cams) cam.Follow = go.transform;
        return c;
    }

    /// <summary>Volta para o player e se destrói.</summary>
    public void Release()
    {
        if (returning < 0f) returning = 0f;
    }

    private void LateUpdate()
    {
        if (player == null) { Destroy(gameObject); return; }
        bool back = returning >= 0f;
        if (back) returning += Time.deltaTime;
        float speed = 1f - Mathf.Exp(-(back ? 9f : 6f) * Time.deltaTime);
        Vector3 want = back || target == null ? player.position : Vector3.Lerp(player.position, target.position + targetOffset, 0.6f);
        transform.position = Vector3.Lerp(transform.position, want, speed);
        zoom = Mathf.Lerp(zoom, back ? baseZoom : WideZoom, speed);
        foreach (CinemachineVirtualCamera cam in cams) if (cam != null) cam.m_Lens.OrthographicSize = zoom;
        if (back && returning >= ReturnTime) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        count--;
        foreach (CinemachineVirtualCamera cam in cams)
        {
            if (cam == null) continue;
            cam.m_Lens.OrthographicSize = baseZoom;
            cam.Follow = player; // sem player, o CinemachineFollowPlayer procura de novo
        }
    }
}
