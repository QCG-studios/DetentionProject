using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Coroa de Favos: o inimigo derrotado solta um favo (o pote de mel que já existe em Items.png),
/// que pula e voa até o player para curar 1 de vida.
/// </summary>
public class HoneyDrop : MonoBehaviour
{
    private static Sprite sprite;
    private static readonly Rect HoneyRect = new Rect(20, 67, 8, 10);
    private float age;
    private Vector2 velocity;

    public static Sprite Sprite
    {
        get
        {
            if (sprite == null)
            {
                Texture2D tex = Resources.Load<Texture2D>("Sprites/Items/Items");
                if (tex != null) sprite = UnityEngine.Sprite.Create(tex, HoneyRect, new Vector2(0.5f, 0.5f), 16f);
            }
            return sprite;
        }
    }

    public static void Spawn(Vector3 position)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = player != null ? player.GetComponent<PlayerLife>() : null;
        if (life == null || life.IsDead || life.CurrentHealth >= life.MaxHealth) return;
        SpriteRenderer sr = BossFx.MakeSprite("Favo", Sprite, position, Color.white, BossFx.AirLayer, 25);
        sr.transform.localScale = Vector3.one * 0.8f;
        Light2D light = BossFx.AddLight(sr.gameObject, new Color(1f, 0.75f, 0.25f), 0.9f, 1.4f);
        light.intensity = 0.9f;
        HoneyDrop d = sr.gameObject.AddComponent<HoneyDrop>();
        d.velocity = new Vector2(Random.Range(-2f, 2f), Random.Range(3f, 4.5f));
    }

    private void Update()
    {
        age += Time.deltaTime;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null || age > 4f) { Destroy(gameObject); return; }

        Vector2 target = (Vector2)player.transform.position + Vector2.up * 0.3f;
        if (age < 0.35f)
        {
            velocity += Vector2.down * 12f * Time.deltaTime;
        }
        else
        {
            Vector2 to = target - (Vector2)transform.position;
            velocity = Vector2.Lerp(velocity, to.normalized * (6f + age * 8f), 1f - Mathf.Exp(-9f * Time.deltaTime));
            if (to.magnitude < 0.35f)
            {
                PlayerLife life = player.GetComponent<PlayerLife>();
                if (life != null && life.Heal(1))
                {
                    HitFx.Burst(transform.position, new Color(1f, 0.8f, 0.3f), 6, 2.5f, 1.6f);
                    if (ProgressionAssets.Instance != null) GameSfx.Play(ProgressionAssets.Instance.healSound, 0.35f, 1.2f, 1.3f);
                }
                Destroy(gameObject);
                return;
            }
        }
        transform.position += (Vector3)(velocity * Time.deltaTime);
    }
}
