using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ataque à distância (abelha soldado): na sua vez (EnemyCoordinator), para, brilha preparando
/// o tiro (~0,4 s), atira e volta a rondar. O intervalo entre tiros varia um pouco.
/// </summary>
public class RangedEnemyAttack : EnemyAttack
{
    [SerializeField] protected GameObject bullet;
    [SerializeField] protected Transform bulletSpawner;

    private float timer;
    private float nextShot;
    private bool shooting;
    private EnemyMovement movement;
    private SpriteRenderer sprite;

    public GameObject BulletPrefab => bullet;
    public Transform SpawnPoint => bulletSpawner != null ? bulletSpawner : transform;
    [SerializeField] private Animator _animator;

    protected override void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        movement = GetComponent<EnemyMovement>();
        sprite = GetComponent<SpriteRenderer>();
        nextShot = attackSpeed * Random.Range(0.6f, 1.3f);
    }

    protected override void Update()
    {
        if (player == null || !player.activeInHierarchy)
        {
            player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;
        }
        if (shooting || EnemyFreeze.Active || Defeated) return;

        float distance = Vector2.Distance(transform.position, player.transform.position);
        if (distance >= attackDistance) return;

        timer += Time.deltaTime;
        if (timer < nextShot) return;
        if (movement != null && !EnemyCoordinator.TryTakeToken(movement, true)) return; // espera a vez

        StartCoroutine(ShootRoutine());
    }

    private EnemyLife life;
    /// <summary>Morreu (a animação de morte ainda toca): não atira mais.</summary>
    private bool Defeated
    {
        get
        {
            if (life == null) life = GetComponent<EnemyLife>();
            return life != null && life.IsDefeated;
        }
    }

    private IEnumerator ShootRoutine()
    {
        shooting = true;
        if (movement != null) movement.HoldStill(0.65f);

        // Prepara: pisca em amarelo (aviso de tiro)
        Color baseColor = sprite != null ? sprite.color : Color.white;
        for (float t = 0; t < 0.4f; t += Time.deltaTime)
        {
            if (EnemyFreeze.Active || Defeated) break; // o player começou a conversar: desiste do tiro
            if (sprite != null) sprite.color = Color.Lerp(baseColor, new Color(1f, 0.9f, 0.4f, baseColor.a), Mathf.PingPong(t * 10f, 1f));
            yield return null;
        }
        if (sprite != null) sprite.color = baseColor;
        if (EnemyFreeze.Active || Defeated)
        {
            if (movement != null) EnemyCoordinator.ReleaseToken(movement);
            timer = 0f;
            shooting = false;
            yield break;
        }

        if (_animator != null) _animator.SetTrigger("Attack");
        Shoot();
        if (movement != null) EnemyCoordinator.ReleaseToken(movement);

        timer = 0f;
        nextShot = attackSpeed * Random.Range(0.8f, 1.5f);
        shooting = false;
    }

    private void OnDisable()
    {
        shooting = false;
        if (movement != null) EnemyCoordinator.ReleaseToken(movement);
    }

    protected void Shoot()
    {
        Instantiate(bullet, bulletSpawner.position, Quaternion.identity);
    }
}
