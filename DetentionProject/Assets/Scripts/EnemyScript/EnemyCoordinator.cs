using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Coordena os inimigos que estão lutando com o player:
///  - distribui posições em volta dele (corpo a corpo num anel logo fora do alcance da espada,
///    à distância num anel maior), espalhadas por igual e girando devagar: eles cercam o player
///    e chegam pelos lados e por trás, em vez de todos virem em linha reta pela frente;
///  - controla a "vez de atacar": só alguns atacam ao mesmo tempo, os outros rondam esperando.
/// </summary>
public static class EnemyCoordinator
{
    public const float MeleeRing = 1.95f;   // um pouco além do alcance da espada (1,45 + corpo)
    public const float RangedRing = 5f;
    private const int MaxMeleeAttackers = 2;
    private const int MaxRangedShooters = 2;

    private static readonly List<EnemyMovement> melee = new List<EnemyMovement>();
    private static readonly List<EnemyMovement> ranged = new List<EnemyMovement>();
    private static readonly HashSet<EnemyMovement> meleeTokens = new HashSet<EnemyMovement>();
    private static readonly HashSet<EnemyMovement> rangedTokens = new HashSet<EnemyMovement>();
    private static readonly Dictionary<EnemyMovement, float> slotAngle = new Dictionary<EnemyMovement, float>();
    private static int computedFrame = -1;
    private static Vector3 center;

    public static int ActiveCount => melee.Count + ranged.Count;

    public static void Join(EnemyMovement e, bool isRanged)
    {
        List<EnemyMovement> list = isRanged ? ranged : melee;
        if (!list.Contains(e)) list.Add(e);
    }

    public static void Leave(EnemyMovement e)
    {
        melee.Remove(e);
        ranged.Remove(e);
        ReleaseToken(e);
        slotAngle.Remove(e);
    }

    public static bool TryTakeToken(EnemyMovement e, bool isRanged)
    {
        HashSet<EnemyMovement> tokens = isRanged ? rangedTokens : meleeTokens;
        tokens.RemoveWhere(t => t == null || !t.isActiveAndEnabled);
        if (tokens.Contains(e)) return true;
        int max = isRanged ? MaxRangedShooters : (melee.Count <= 2 ? 1 : MaxMeleeAttackers);
        if (tokens.Count >= max) return false;
        tokens.Add(e);
        return true;
    }

    public static void ReleaseToken(EnemyMovement e)
    {
        meleeTokens.Remove(e);
        rangedTokens.Remove(e);
    }

    /// <summary>Posição (no mundo) que este inimigo deve ocupar em volta do player.</summary>
    public static Vector3 GetSlot(EnemyMovement e, Vector3 playerPosition, bool isRanged, float radiusJitter)
    {
        if (computedFrame != Time.frameCount) Recompute(playerPosition);
        if (!slotAngle.TryGetValue(e, out float angle))
        {
            Vector2 d = e.transform.position - playerPosition;
            angle = Mathf.Atan2(d.y, d.x);
        }
        float radius = (isRanged ? RangedRing : MeleeRing) + radiusJitter;
        return playerPosition + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
    }

    /// <summary>
    /// Posições estáveis: cada inimigo guarda o próprio ângulo em volta do player (começa onde ele
    /// está) e os ângulos se repelem aos poucos até ficarem espaçados por igual, com uma rotação
    /// lenta. (Reordenar a cada quadro fazia as posições "pularem" e eles se amontoarem.)
    /// </summary>
    private static void Recompute(Vector3 playerPosition)
    {
        computedFrame = Time.frameCount;
        center = playerPosition;
        melee.RemoveAll(m => m == null || !m.isActiveAndEnabled);
        ranged.RemoveAll(m => m == null || !m.isActiveAndEnabled);
        Relax(melee, 0.25f);
        Relax(ranged, -0.18f);
    }

    private static void Relax(List<EnemyMovement> list, float spin)
    {
        int n = list.Count;
        if (n == 0) return;
        foreach (EnemyMovement e in list)
            if (!slotAngle.ContainsKey(e)) slotAngle[e] = CurrentAngle(e);
        if (n == 1) return;

        float spacing = Mathf.PI * 2f / n;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        var push = new float[n];
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (i == j) continue;
                float d = Mathf.DeltaAngle(slotAngle[list[j]] * Mathf.Rad2Deg, slotAngle[list[i]] * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                float gap = Mathf.Abs(d);
                if (gap < spacing) push[i] += Mathf.Sign(d == 0 ? (i - j) : d) * (spacing - gap);
            }
        for (int i = 0; i < n; i++)
            slotAngle[list[i]] += (push[i] * 2.5f + spin) * dt;
    }

    private static float CurrentAngle(EnemyMovement e)
    {
        Vector2 d = e.transform.position - center;
        return Mathf.Atan2(d.y, d.x);
    }
}
