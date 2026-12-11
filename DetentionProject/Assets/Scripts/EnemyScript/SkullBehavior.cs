using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SkullBehavior : EnemyMovement
{
    [SerializeField] private GameObject explosionCollider; 
    [SerializeField] private float explosionRadius = 1.5f; 
    [SerializeField] private float explosionDelay = 1f;

    private bool isExploding = false;
    protected new void Update()
    {
        if (HandleFreeze()) return;
        if (!EnsureNavMesh()) return;
        CaptureHome();
        DetectPlayer();

        if (isTargetDefined && !isExploding)
        {
            float distance = Vector2.Distance(new Vector2(transform.position.x, transform.position.y),
                                              new Vector2(target.position.x, target.position.y));

            if (distance <= explosionRadius)
            {
                StartCoroutine(Explode());
            }
            else if (distance <= chaseRadius)
            {
                agent.SetDestination(target.position);
                animator.SetBool("isMoving", true);

                Vector3 agentVelocity = agent.velocity;
                Vector3 movementDirection = agentVelocity.normalized;

                animator.SetFloat("Horizontal", movementDirection.x);
                animator.SetFloat("Vertical", movementDirection.y);

                if (movementDirection.x != 0)
                {
                    Vector3 scale = transform.localScale;
                    scale.x = Mathf.Abs(scale.x) * (movementDirection.x > 0 ? -1 : 1); 
                    transform.localScale = scale;
                }

            }
            else
            {
                agent.ResetPath();
                isTargetDefined = false;
                animator.SetBool("isMoving", false);

                animator.SetFloat("Horizontal", 0f);
                animator.SetFloat("Vertical", 0f);
            }
        }
    }

    private void DetectPlayer()
    {
        if (!isTargetDefined)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                target = player.transform;
                isTargetDefined = true;
            }
        }
    }

    protected override void ReturnHome()
    {
        if (!isExploding) base.ReturnHome();
    }

    /// <summary>Espera que não anda enquanto os inimigos estão congelados (conversa, cutscene).</summary>
    private static IEnumerator WaitUnfrozen(float seconds)
    {
        while (seconds > 0f)
        {
            if (!EnemyFreeze.Active) seconds -= Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator Explode()
    {
        isExploding = true;
        agent.ResetPath();
        animator.SetBool("isMoving", false);
        animator.SetTrigger("Death");
        rigidbody2D.bodyType = RigidbodyType2D.Static;

        yield return WaitUnfrozen(explosionDelay);
        if (explosionCollider != null)
        {
            explosionCollider.SetActive(true);
        }
        // Explosão: clarão, estouro, som e tremida
        HitFx.Burst(transform.position, new Color(1f, 0.55f, 0.15f), 28, 7f, 4f);
        BossFx.Shockwave(transform.position, explosionRadius, new Color(1f, 0.7f, 0.3f, 0.8f), 0.3f);
        GameAudio.Explosion();
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(5f, 0.3f);

        yield return WaitUnfrozen(explosionDelay);

        Destroy(gameObject, 0.2f); 
    }
}
