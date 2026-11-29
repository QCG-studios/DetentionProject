using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// O personagem que o jogador NÃO escolheu (André ou Sofia) aparece correndo, dá uma espadada no
/// Diretor e vai embora. Usa os sprites, as animações e a espada do próprio jogo.
/// </summary>
public class PartnerAssist : MonoBehaviour
{
    private const float RunTime = 0.38f, LeaveTime = 0.45f;

    /// <summary>"Andre" ou "Sofia": quem não foi escolhido.</summary>
    public static string PartnerName
    {
        get
        {
            PlayerData data = SaveManager.LoadPlayerData();
            return data != null && data.playerName == "Sofia" ? "Andre" : "Sofia";
        }
    }

    private SpriteRenderer sr, sword;
    private Animator anim;
    private Color tint;

    /// <summary>Corre até o alvo e golpeia; termina no instante do golpe (a saída continua sozinha).</summary>
    public static IEnumerator Strike(Transform player, Vector3 target, float arenaLeft, float arenaRight, SpriteRenderer like)
    {
        PlayerLoader loader = player != null ? player.GetComponentInChildren<PlayerLoader>(true) : null;
        if (loader == null && player != null) loader = player.GetComponentInParent<PlayerLoader>();
        SpriteRenderer playerSr = player != null ? player.GetComponent<SpriteRenderer>() : null;
        if (loader == null || playerSr == null) yield break;

        string who = PartnerName;
        GameObject go = new GameObject("Ajuda_" + who);
        SceneManager.MoveGameObjectToScene(go, like.gameObject.scene);
        PartnerAssist p = go.AddComponent<PartnerAssist>();
        p.tint = who == "Sofia" ? (Color)new Color32(247, 141, 141, 255) : (Color)new Color32(94, 233, 233, 255);
        p.sr = go.AddComponent<SpriteRenderer>();
        p.sr.sharedMaterial = like.sharedMaterial;
        p.sr.sprite = playerSr.sprite;
        p.sr.sortingLayerID = like.sortingLayerID;
        p.sr.sortingOrder = like.sortingOrder + 6;
        p.anim = go.AddComponent<Animator>();
        p.anim.runtimeAnimatorController = who == "Sofia" ? loader.alternateAnimatorController : loader.defaultAnimatorController;

        Sword playerSword = player.GetComponentInChildren<Sword>(true);
        SpriteRenderer swordSr = playerSword != null ? playerSword.GetComponent<SpriteRenderer>() : null;
        if (swordSr != null)
        {
            p.sword = BossFx.MakeSprite("Espada", swordSr.sprite, go.transform.position, Color.white, "Default", 0, go.transform);
            p.sword.sharedMaterial = like.sharedMaterial;
            p.sword.sortingLayerID = like.sortingLayerID;
            p.sword.sortingOrder = like.sortingOrder + 7;
            p.sword.enabled = false;
        }

        // Vem do lado oposto ao do player
        float side = player.position.x < target.x ? 1f : -1f;
        Vector3 to = target + new Vector3(side * 2.4f, 0f, 0f);
        Vector3 from = new Vector3(Mathf.Clamp(target.x + side * 11f, arenaLeft, arenaRight), to.y - 0.6f, 0f);
        if (Mathf.Abs(from.x - to.x) < 3f) // encostado na parede desse lado: vem do outro
        {
            side = -side;
            to = target + new Vector3(side * 2.4f, 0f, 0f);
            from = new Vector3(Mathf.Clamp(target.x + side * 11f, arenaLeft, arenaRight), to.y - 0.6f, 0f);
        }
        go.transform.position = from;
        p.Face(-side);
        yield return p.Run(from, to, RunTime);
        p.StartCoroutine(p.SwingAndLeave(target, side));
        yield return new WaitForSeconds(0.07f); // a lâmina chega
    }

    private void Face(float x)
    {
        transform.eulerAngles = new Vector3(0f, x > 0f ? 0f : 180f, 0f);
        anim.SetFloat("LastHorizontal", x);
        anim.SetFloat("LastVertical", 0f);
    }

    private IEnumerator Run(Vector3 from, Vector3 to, float time, bool vanish = false)
    {
        anim.SetFloat("Horizontal", Mathf.Sign(to.x - from.x));
        anim.SetFloat("Vertical", 0f);
        anim.speed = 1.8f;
        float ghost = 0f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            transform.position = Vector3.Lerp(from, to, vanish ? k * k : 1f - (1f - k) * (1f - k));
            float a = vanish ? Mathf.Clamp01((1f - k) * 2f) : Mathf.Clamp01(k * 4f);
            sr.color = new Color(1f, 1f, 1f, a);
            if ((ghost -= Time.deltaTime) <= 0f)
            {
                ghost = 0.045f;
                SpriteRenderer g = BossFx.MakeSprite("Rastro", sr.sprite, transform.position, new Color(tint.r, tint.g, tint.b, 0.55f * a), "Default", 0);
                g.transform.rotation = transform.rotation;
                g.sortingLayerID = sr.sortingLayerID;
                g.sortingOrder = sr.sortingOrder - 1;
                g.gameObject.AddComponent<BossFxParticle>().lifetime = 0.28f;
            }
            yield return null;
        }
        transform.position = to;
        anim.SetFloat("Horizontal", 0f);
        anim.speed = 1f;
    }

    private IEnumerator SwingAndLeave(Vector3 target, float side)
    {
        anim.SetTrigger("Attack");
        ProgressionAssets sfx = ProgressionAssets.Instance;
        if (sfx != null) GameSfx.Play(sfx.slashSound, 1f);
        StartCoroutine(Slash(target, side));

        // Espada girando na frente do corpo (a pose do ataque é um quadro só)
        const float swing = 0.22f;
        if (sword != null) sword.enabled = true;
        for (float t = 0f; t < swing; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / swing, 3f);
            float a = Mathf.Lerp(110f, -70f, k);
            if (sword != null)
            {
                sword.transform.localPosition = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0f) * 0.75f + new Vector3(0f, 0.1f, 0f);
                sword.transform.localRotation = Quaternion.Euler(0f, 0f, a - 45f);
            }
            yield return null;
        }
        yield return new WaitForSeconds(0.28f);
        if (sword != null) sword.enabled = false;

        // Vai embora pelo lado por onde veio
        Face(side);
        BossFx.Dust(transform.position + Vector3.down * 0.5f, 4, 0.3f, 1.5f);
        yield return Run(transform.position, transform.position + new Vector3(side * 7f, 0f, 0f), LeaveTime, true);
        Destroy(gameObject);
    }

    // ------------------------------------------------------------------ corte

    private const int SlashSize = 112;

    /// <summary>Arco do corte em pixel art (grade de 1/16), desenhado e apagado da ponta para o fim.</summary>
    private IEnumerator Slash(Vector3 target, float side)
    {
        Texture2D tex = new Texture2D(SlashSize, SlashSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color32[] px = new Color32[SlashSize * SlashSize];
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, SlashSize, SlashSize), new Vector2(0.5f, 0.5f), 16f);
        SpriteRenderer arc = BossFx.MakeSprite("Corte", sprite, target + new Vector3(side * 0.4f, 0.4f, 0f), Color.white, "Default", 0);
        arc.sortingLayerID = sr.sortingLayerID;
        arc.sortingOrder = sr.sortingOrder + 3;
        arc.flipX = side > 0f; // o arco se abre para o lado do alvo
        Color32 hot = new Color32(255, 255, 255, 255), edge = tint, dark = Color.Lerp(tint, new Color(0.12f, 0.04f, 0.05f), 0.45f);

        const float time = 0.34f, c = SlashSize * 0.5f, outer = 52f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float head = Mathf.Clamp01(t / 0.09f), tail = Mathf.Clamp01((t - 0.07f) / (time - 0.07f));
            for (int y = 0; y < SlashSize; y++)
                for (int x = 0; x < SlashSize; x++)
                {
                    float dx = x + 0.5f - c, dy = (y + 0.5f - c) * 1.15f;
                    // 0 = em cima, 1 = embaixo, passando pela direita
                    float u = (100f - Mathf.Atan2(dy, dx) * Mathf.Rad2Deg) / 200f;
                    Color32 col = new Color32(0, 0, 0, 0);
                    if (u >= tail && u <= head && u >= 0f && u <= 1f)
                    {
                        float thick = 17f * Mathf.Sin(u * Mathf.PI) * (1f - 0.5f * tail);
                        float depth = outer - Mathf.Sqrt(dx * dx + dy * dy);
                        if (depth >= 0f && depth <= thick) col = depth < thick * 0.55f ? hot : depth < thick * 0.8f ? edge : dark;
                    }
                    px[y * SlashSize + x] = col;
                }
            tex.SetPixels32(px);
            tex.Apply();
            yield return null;
        }
        Destroy(arc.gameObject);
        Destroy(sprite);
        Destroy(tex);
    }
}
