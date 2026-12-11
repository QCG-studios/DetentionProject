using UnityEngine;
using Cinemachine;

/// <summary>
/// Tremida de câmera. Vai diminuindo até parar, e uma tremida fraca não corta uma forte:
/// 2 = golpe, 4 = inimigo morto, 7 = player atingido, mais que isso só para chefes.
/// </summary>
public class CinemachineShake : MonoBehaviour
{
    public static CinemachineShake Instance { get; private set; }

    private CinemachineBasicMultiChannelPerlin noise;
    private float intensity, duration, remaining;

    private void Awake() {
        Instance = this;
        CinemachineVirtualCamera cam = GetComponent<CinemachineVirtualCamera>();
        if (cam != null) noise = cam.GetCinemachineComponent<CinemachineBasicMultiChannelPerlin>();
    }

    private float Amplitude => remaining > 0f && duration > 0f ? intensity * (remaining / duration) : 0f;

    public void shakeCamera(float newIntensity, float time) {
        if (noise == null || time <= 0f || newIntensity < Amplitude) return;
        intensity = newIntensity;
        duration = remaining = time;
        noise.m_AmplitudeGain = intensity;
    }

    private void Update()
    {
        if (remaining <= 0f || noise == null) return;
        remaining -= Time.deltaTime;
        noise.m_AmplitudeGain = Amplitude;
    }
}
