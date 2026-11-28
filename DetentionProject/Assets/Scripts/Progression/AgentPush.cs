using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Empurrão de inimigos com NavMeshAgent (knockback da espada, orbe azul, avanço do ataque).
///
/// Neste projeto 2D (NavMeshPlus) o agent soma o baseOffset à posição do transform: mexer em
/// agent.nextPosition / Move durante o empurrão fazia o inimigo "teleportar". Aqui o agent para de
/// controlar o transform (updatePosition = false), o corpo desliza até o ponto limitado pela borda
/// do NavMesh e, no fim, a simulação do agent é recolocada embaixo do corpo (Warp).
///
/// Só existe UM empurrão por inimigo: um novo (ex.: golpe de espada no meio do avanço) assume do
/// ponto onde o corpo está e o anterior é abandonado. Antes os dois corriam juntos, e o segundo
/// somava o deslocamento do primeiro: o slime saltava quase 6 unidades.
/// </summary>
public static class AgentPush
{
    private class State
    {
        public int id;             // dono atual: cada empurrão novo pega um id maior
        public Vector3 offset;     // corpo - posição do agent na malha (baseOffset), medido em repouso
        public float until;        // previsão de fim (para o Recover)
    }

    private static readonly Dictionary<NavMeshAgent, State> states = new Dictionary<NavMeshAgent, State>();

    /// <summary>Teste automático: maior número de empurrões ao mesmo tempo no mesmo inimigo.</summary>
    public static int MaxConcurrent;

    private static State Get(NavMeshAgent agent)
    {
        if (!states.TryGetValue(agent, out State s)) states[agent] = s = new State();
        return s;
    }

    /// <summary>Há um empurrão em andamento neste agent?</summary>
    public static bool IsActive(NavMeshAgent agent) =>
        agent != null && states.TryGetValue(agent, out State s) && Time.time < s.until;

    /// <summary>
    /// Devolve o controle ao agent se um empurrão foi interrompido no meio (a corrotina foi parada):
    /// sem isto o inimigo ficava parado para sempre.
    /// </summary>
    public static void Recover(NavMeshAgent agent)
    {
        if (agent == null || agent.updatePosition || IsActive(agent)) return;
        Finish(agent, agent.transform.position, Get(agent).offset);
        agent.isStopped = false;
    }

    /// <summary>Recoloca a simulação do agent embaixo do corpo, sem mover o corpo.</summary>
    private static void Finish(NavMeshAgent agent, Vector3 bodyPosition, Vector3 offset)
    {
        if (agent.isActiveAndEnabled)
        {
            // Neste 2D o Warp desconta o baseOffset em Y (Warp(P) deixa a simulacao em P - 0,8): mede o
            // erro e corrige, senao o agent puxava o corpo para baixo no quadro seguinte.
            Vector3 want = bodyPosition - offset;
            agent.Warp(want);
            Vector3 error = agent.nextPosition - want;
            error.z = 0f;
            if (error.sqrMagnitude > 0.0001f) agent.Warp(want - error);
            agent.velocity = Vector3.zero;
            if (agent.isOnNavMesh) agent.ResetPath();
        }
        agent.updatePosition = true;
        agent.transform.position = bodyPosition;
    }

    public static IEnumerator Push(NavMeshAgent agent, Vector2 delta, float duration, float stun = 0f)
    {
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) yield break;
        Transform body = agent.transform;
        State s = Get(agent);

        // O offset só é medido com o agent controlando o corpo; num empurrão por cima de outro ele é o mesmo
        if (agent.updatePosition) s.offset = body.position - agent.nextPosition;
        Vector3 offset = s.offset;
        int id = ++s.id; // quem chega depois assume; o anterior percebe que perdeu a vez e sai
        MaxConcurrent = Mathf.Max(MaxConcurrent, agent.updatePosition ? 1 : 2);

        Vector3 feetFrom = body.position - offset;
        Vector3 feetTo = feetFrom + new Vector3(delta.x, delta.y, 0f);
        if (NavMesh.Raycast(feetFrom, feetTo, out NavMeshHit hit, NavMesh.AllAreas))
            feetTo = new Vector3(hit.position.x, hit.position.y, feetFrom.z); // para na parede

        s.until = Time.time + duration + stun + 0.2f;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.updatePosition = false;

        Vector3 from = body.position;
        Vector3 to = feetTo + offset;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (agent == null || s.id != id) yield break; // outro empurrão assumiu (ele cuida do fim)
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / duration), 2f); // sai rápido e freia
            body.position = Vector3.Lerp(from, to, k);
            yield return null;
        }
        if (agent == null || s.id != id) yield break;

        Finish(agent, to, offset);
        s.until = Time.time + stun;

        if (stun > 0f) yield return new WaitForSeconds(stun);
        if (agent != null && s.id == id && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = false;
    }
}
