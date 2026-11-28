using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Empurrão de inimigos com NavMeshAgent (knockback da espada, orbe azul).
///
/// Neste projeto 2D (NavMeshPlus) o agent soma o baseOffset à posição do transform: mexer em
/// agent.nextPosition / Move / Warp durante o empurrão fazia o inimigo "teleportar" (subia
/// ~1,5 por quadro e voltava). Aqui o agent para de controlar o transform durante o empurrão
/// (updatePosition = false), o corpo desliza até o ponto limitado pela borda do NavMesh e,
/// no fim, a simulação do agent é recolocada embaixo do corpo, sem salto.
/// </summary>
public static class AgentPush
{
    private static readonly System.Collections.Generic.Dictionary<NavMeshAgent, float> activeUntil =
        new System.Collections.Generic.Dictionary<NavMeshAgent, float>();

    /// <summary>Há um empurrão em andamento neste agent?</summary>
    public static bool IsActive(NavMeshAgent agent) =>
        agent != null && activeUntil.TryGetValue(agent, out float until) && Time.time < until;

    /// <summary>
    /// Devolve o controle ao agent se um empurrão foi interrompido no meio (a corrotina foi parada):
    /// sem isto o inimigo ficava parado para sempre.
    /// </summary>
    public static void Recover(NavMeshAgent agent)
    {
        if (agent == null || agent.updatePosition || IsActive(agent)) return;
        Transform body = agent.transform;
        Vector3 keep = body.position;
        if (agent.isActiveAndEnabled && agent.isOnNavMesh &&
            NavMesh.SamplePosition(keep, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            agent.nextPosition = hit.position;
        agent.updatePosition = true;
        agent.isStopped = false;
        body.position = keep;
    }
    public static IEnumerator Push(NavMeshAgent agent, Vector2 delta, float duration, float stun = 0f)
    {
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) yield break;
        Transform body = agent.transform;

        // Diferença entre o corpo e a posição do agent na malha (é o baseOffset, em qualquer eixo)
        Vector3 offset = body.position - agent.nextPosition;
        Vector3 feetFrom = agent.nextPosition;
        Vector3 feetTo = feetFrom + new Vector3(delta.x, delta.y, 0f);
        if (NavMesh.Raycast(feetFrom, feetTo, out NavMeshHit hit, NavMesh.AllAreas)) feetTo = hit.position; // para na parede

        bool wasStopped = agent.isStopped;
        activeUntil[agent] = Time.time + duration + stun + 0.2f;
        agent.isStopped = true;
        agent.updatePosition = false;
        Vector3 from = body.position;
        Vector3 to = feetTo + offset;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (agent == null) yield break;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / duration), 2f); // sai rápido e freia
            body.position = Vector3.Lerp(from, to, k);
            yield return null;
        }
        if (agent == null) yield break;
        body.position = to;

        // Recoloca a simulação embaixo do corpo e devolve o controle ao agent
        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            agent.nextPosition = feetTo;
            agent.velocity = Vector3.zero;
        }
        agent.updatePosition = true;
        body.position = to;

        if (stun > 0f) yield return new WaitForSeconds(stun);
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = wasStopped;
    }
}
