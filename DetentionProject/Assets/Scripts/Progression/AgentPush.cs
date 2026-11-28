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
