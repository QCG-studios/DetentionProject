using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Orbes azuis (TCC 3.4.7: "pequenas esferas azuis que indicam a disponibilidade das esferas,
/// que geram pequenas explosões afastando os inimigos").
/// Até 5 orbes: 3 da missão da Gabriela, 1 da Laura e 1 do Otton (Caverna). Q / L3 solta uma explosão em volta do player que
/// empurra os inimigos (sem dano) e apaga os tiros deles. As cargas só voltam ao descansar numa cafeteira.
/// Adicionado ao player pelo ProgressionManager.
/// </summary>
public class PlayerOrbs : MonoBehaviour
{
    public float radius = 3.2f;
    public float pushDistance = 2.4f;
    public float pushDuration = 0.3f;
    public float stunAfterPush = 0.35f;

    private PlayerLife life;
    private SpriteRenderer playerSprite;
    private float nextUse;
    private static Sprite ringSprite;
    private static Sprite fallbackOrbSprite;

    private void Awake()
    {
        life = GetComponent<PlayerLife>();
        playerSprite = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return; // pausado
        bool pressed = (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ||
                       (Gamepad.current != null && Gamepad.current.leftStickButton.wasPressedThisFrame);
        if (pressed) TryBlast();
    }

    private bool CanAct()
    {
        if (life == null || life.IsDead) return false;
        if (GameUI.IsAnyModalOpen) return false;
        if (life.input != null && !life.input.IsPlayerActionEnabled) return false;
        return true;
    }

    private void TryBlast()
    {
        ProgressData d = GameProgress.Data;
        if (d.orbsOwned <= 0 || !CanAct() || Time.time < nextUse) return;
        if (d.orbCharges <= 0)
        {
            GameUI.Instance.ShowMessage("Sem orbes azuis. Descanse numa cafeteira para recarregar.", 2f);
            nextUse = Time.time + 1f;
            return;
        }
        d.orbCharges--;
        GameProgress.Save();
        nextUse = Time.time + 0.5f;
        Blast();
    }

    /// <summary>Explosão de demonstração (tutorial): não gasta carga.</summary>
    public void DemoBlast() => Blast();

    private void Blast()
    {
        Vector2 center = transform.position;
        StartCoroutine(BlastEffect(center));
        StartCoroutine(EraseBullets(center));
        if (ProgressionAssets.Instance != null) GameSfx.Play(ProgressionAssets.Instance.orbSound, 0.8f);
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(3f, 0.25f);

        // Empurra cada inimigo uma vez (os colisores podem estar em filhos)
        HashSet<EnemyLife> pushed = new HashSet<EnemyLife>();
        foreach (Collider2D col in Physics2D.OverlapCircleAll(center, radius))
        {
            EnemyLife enemy = col.GetComponentInParent<EnemyLife>();
            if (enemy == null || enemy.IsDefeated || !pushed.Add(enemy)) continue;
            if (enemy is BossLife || enemy.GetComponent<BossController>() != null) continue; // chefes não são empurrados
            Vector2 dir = (Vector2)enemy.transform.position - center;
            if (dir.sqrMagnitude < 0.0001f) dir = Random.insideUnitCircle;
            enemy.StartCoroutine(Push(enemy, dir.normalized));
        }
    }

    /// <summary>Teste automático: tiros apagados pelos orbes.</summary>
    public static int BulletsErased;

    /// <summary>Apaga os tiros dos inimigos na área, e os que entrarem nela enquanto a onda dura.</summary>
    private IEnumerator EraseBullets(Vector2 center)
    {
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            foreach (EnemyBullet bullet in FindObjectsOfType<EnemyBullet>())
            {
                if (Vector2.Distance(bullet.transform.position, center) > radius) continue;
                BossFx.Shockwave(bullet.transform.position, 0.45f, new Color(0.55f, 0.8f, 1f, 0.9f), 0.22f);
                BulletsErased++;
                Destroy(bullet.gameObject);
            }
            yield return null;
        }
    }

    private IEnumerator Push(EnemyLife enemy, Vector2 dir)
    {
        NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
        Rigidbody2D rb = enemy.GetComponent<Rigidbody2D>();
        // Quanto mais perto, mais longe vai
        float distance = pushDistance;

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            yield return AgentPush.Push(agent, dir * distance, pushDuration, stunAfterPush);
        }
        else if (rb != null)
        {
            Vector2 from = rb.position;
            for (float t = 0; t < pushDuration && rb != null; t += Time.fixedDeltaTime)
            {
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / pushDuration), 2f);
                rb.MovePosition(from + dir * distance * k);
                yield return new WaitForFixedUpdate();
            }
            if (rb != null) rb.velocity = Vector2.zero;
        }
    }

    private IEnumerator BlastEffect(Vector2 center)
    {
        if (ringSprite == null) ringSprite = MakeRing(64, 0.78f);

        GameObject fx = new GameObject("OrbeAzul");
        fx.transform.position = new Vector3(center.x, center.y, 0);
        SpriteRenderer outer = AddRing(fx.transform, new Color(0.45f, 0.75f, 1f, 1f), 10);
        SpriteRenderer inner = AddRing(fx.transform, new Color(0.85f, 0.95f, 1f, 1f), 11);
        Light2D light = fx.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = new Color(0.4f, 0.7f, 1f);
        light.pointLightInnerRadius = 0.2f;

        const float duration = 0.4f;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float ease = 1f - (1f - k) * (1f - k);
            float size = Mathf.Lerp(0.3f, radius * 2f, ease);
            outer.transform.localScale = Vector3.one * size;
            inner.transform.localScale = Vector3.one * size * 0.7f;
            outer.color = new Color(0.45f, 0.75f, 1f, 1f - k);
            inner.color = new Color(0.85f, 0.95f, 1f, (1f - k) * 0.8f);
            light.pointLightOuterRadius = size * 0.8f;
            light.intensity = Mathf.Lerp(2.2f, 0f, k);
            yield return null;
        }
        Destroy(fx);
    }

    private SpriteRenderer AddRing(Transform parent, Color color, int orderOffset)
    {
        GameObject go = new GameObject("Anel");
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ringSprite;
        sr.color = color;
        if (playerSprite != null)
        {
            sr.sortingLayerID = playerSprite.sortingLayerID;
            sr.sortingOrder = playerSprite.sortingOrder + orderOffset;
        }
        return sr;
    }

    /// <summary>Anel pixelado (textura gerada), 1 unidade de diâmetro.</summary>
    private static Sprite MakeRing(int size, float innerFraction)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        float r = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = d <= 1f && d >= innerFraction ? 1f : 0f;
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    /// <summary>Esfera azul (para a cutscene), caso o HUD da cena não tenha o desenho.</summary>
    public static Sprite OrbSprite
    {
        get
        {
            Sprite hud = GameUI.Instance != null ? GameUI.Instance.OrbSprite : null;
            if (hud != null) return hud;
            if (fallbackOrbSprite == null)
            {
                const int size = 16;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8, 8)) / 7f;
                        Color c = d > 1f ? Color.clear : Color.Lerp(new Color(0.85f, 0.95f, 1f), new Color(0.2f, 0.45f, 0.95f), d);
                        tex.SetPixel(x, y, c);
                    }
                tex.Apply();
                fallbackOrbSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            }
            return fallbackOrbSprite;
        }
    }

    /// <summary>Recarrega todos os orbes (cafeteira / reaparecer).</summary>
    public static void Refill()
    {
        ProgressData d = GameProgress.Data;
        if (d.orbCharges == d.orbsOwned) return;
        d.orbCharges = d.orbsOwned;
        GameProgress.Save();
    }

    /// <summary>Dá mais um orbe (Gabriela, Laura, Otton), com a cutscene de item; o primeiro ensina a usar.</summary>
    public static void GrantOrb(Vector3 source)
    {
        ProgressData d = GameProgress.Data;
        if (d.orbsOwned >= GameProgress.OrbsMax) return;
        d.orbsOwned++;
        d.orbCharges = Mathf.Min(d.orbsOwned, d.orbCharges + 1);
        GameProgress.Save();

        bool first = d.orbsOwned == 1;
        ItemCutscene.Play(new ItemCutscene.Entry
        {
            sprite = OrbSprite,
            name = $"Orbe Azul ({d.orbsOwned}/{GameProgress.OrbsMax})",
            description = "Uma esfera de energia instável. Os alunos do 1º ano estudam elas nas aulas de física.",
            effect = $"Aperte {GamepadSupport.Prompt("Q", GamepadSupport.LeftStick)} para soltar uma explosão que afasta os inimigos e apaga os tiros deles. Recarrega na cafeteira.",
            mechanic = first ? Mechanic.Orbs : (Mechanic?)null,
        }, source);
    }
}
