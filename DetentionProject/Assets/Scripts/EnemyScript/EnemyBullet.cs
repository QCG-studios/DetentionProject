using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyBullet : MonoBehaviour
{
    private GameObject player;
    private Rigidbody2D rigidBody;
    [SerializeField] private float speed;
    private Vector2 startPosition;
    private float distance;
    [SerializeField] private float maxDistance;
    [SerializeField] private List<string> tags;

    private bool hasLaunchDirection;
    private AudioClip launchSound;
    private bool silent;

    /// <summary>Som próprio ao disparar (ex.: pedra do Golem). Chamar antes do Start.</summary>
    public void SetLaunchSound(AudioClip clip, bool mute = false)
    {
        launchSound = clip;
        silent = mute;
    }
    private Vector2 launchDirection;

    /// <summary>
    /// Define a direção do projétil (usado pelos padrões de ataque dos chefes).
    /// Deve ser chamado logo depois do Instantiate, antes do Start.
    /// </summary>
    public void Launch(Vector2 direction, float newSpeed = -1f)
    {
        hasLaunchDirection = true;
        launchDirection = direction.normalized;
        if (newSpeed > 0) speed = newSpeed;
    }

    void Start()
    {
        startPosition = transform.position;
        rigidBody = GetComponent<Rigidbody2D>();
        player = GameObject.FindGameObjectWithTag("Player");

        if (!hasLaunchDirection && player == null)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 direction = hasLaunchDirection
            ? (Vector3)launchDirection
            : player.transform.position - transform.position;
        rigidBody.velocity = new Vector2(direction.x, direction.y).normalized * speed;

        if (!silent)
        {
            ProgressionAssets assets = ProgressionAssets.Instance;
            GameSfx.Play(launchSound != null ? launchSound : assets != null ? assets.shotSound : null, 0.55f);
        }
        
        float rot = Mathf.Atan2(-direction.y, -direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, rot - 90);
    }


    void Update()
    {
        distance = Vector2.Distance(startPosition, transform.position);
        if (distance > 20)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        foreach (string tag in tags)
        {
            if (collision.CompareTag(tag))
            {
                Destroy(gameObject);
            }
        }  
    }
}
