using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class SlimeMovement : EnemyMovement
{
    private void Start()
    {
        agent.speed = Random.Range(4.1f, 4.3f);
        hopPhase = Random.value * 10f;
    }

    private float hopPhase;

    // Anda aos pulinhos: rápido no meio do pulo, quase parado entre um e outro
    protected override float SpeedPulse => !IsSlime ? 1f : 0.35f + 1.1f * Mathf.Max(0f, Mathf.Sin(Time.time * 7f + hopPhase));
}