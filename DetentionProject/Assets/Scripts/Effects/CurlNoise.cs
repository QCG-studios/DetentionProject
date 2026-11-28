using UnityEngine;

/// <summary>
/// Curl noise 2D: campo de velocidades sem divergência obtido do rotacional de um
/// potencial de Perlin noise. Gera movimentos que "giram" e se enrolam suavemente,
/// sem acumular nem espalhar demais (bom para fumaça, fogo e partículas mágicas).
///
///   psi(x, y) = Perlin(x, y)
///   curl(psi) = ( dpsi/dy , -dpsi/dx )
/// </summary>
public static class CurlNoise
{
    private const float Epsilon = 0.01f;

    /// <summary>Potencial escalar (Perlin com 2 oitavas).</summary>
    public static float Potential(float x, float y)
    {
        return Mathf.PerlinNoise(x, y) + 0.5f * Mathf.PerlinNoise(x * 2.03f + 17.1f, y * 2.03f + 9.7f);
    }

    /// <summary>Vetor do campo de curl noise no ponto (x, y). Magnitude típica ~1.</summary>
    public static Vector2 Sample(float x, float y)
    {
        float dPdy = (Potential(x, y + Epsilon) - Potential(x, y - Epsilon)) / (2f * Epsilon);
        float dPdx = (Potential(x + Epsilon, y) - Potential(x - Epsilon, y)) / (2f * Epsilon);
        return new Vector2(dPdy, -dPdx);
    }

    public static Vector2 Sample(Vector2 p) => Sample(p.x, p.y);
}
