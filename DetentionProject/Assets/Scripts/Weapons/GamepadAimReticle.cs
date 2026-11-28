using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Mira do controle (criada pela espada):
/// - usa a mesma arte do cursor do mouse (Resources/General Assets/cursor);
/// - ao mexer o analógico direito, aparece no mundo ao redor do player e segue o analógico;
/// - ao soltar o analógico, volta suavemente para o centro do player e some;
/// - com mouse/teclado em uso ela fica escondida (o cursor do sistema já aparece);
/// - usa tempo não escalado, então o hit stop não deixa a mira lenta.
/// </summary>
public class GamepadAimReticle : MonoBehaviour
{
    private const float Deadzone = 0.2f;
    private const float MinRadius = 0.9f;      // analógico pouco inclinado: mira logo à frente do player
    private const float MaxRadius = 2.5f;      // analógico todo inclinado
    private const float FollowSpeed = 20f;     // suavização seguindo o analógico
    private const float ReturnSpeed = 12f;     // suavização voltando ao centro
    private const float FadeInTime = 0.08f;
    private const float FadeOutTime = 0.22f;
    private const float AimGrace = 0.12f;      // soltou o analógico e apertou o ataque logo em seguida
    private const float WeaponGrace = 1f;      // a esquiva desativa a arma por meio segundo
    private const float ScreenHeightFraction = 0.045f; // tamanho na tela (~48 px em 1080p)

    private static Sprite cachedSprite;

    private Transform player;
    private Rigidbody2D playerBody;
    private Vector3 bodyOffset;
    private SpriteRenderer sr;

    private Vector2 offset;
    private float alpha;
    private Vector2 lastAim = Vector2.right;
    private float lastAimTime = float.NegativeInfinity;

    private bool weaponEnabled;
    private float weaponDisabledAt = float.NegativeInfinity;

    /// <summary>Cria a mira (objeto solto na cena, fora do player, para não espelhar com o flip).</summary>
    public static GamepadAimReticle Create(Transform player, Vector3 bodyOffset)
    {
        GameObject go = new GameObject("[MiraControle]");
        GamepadAimReticle r = go.AddComponent<GamepadAimReticle>();
        r.player = player;
        r.playerBody = player.GetComponent<Rigidbody2D>();
        r.bodyOffset = bodyOffset;
        go.transform.position = player.position + bodyOffset;
        return r;
    }

    /// <summary>Avisada pela espada: a mira só aparece com a espada equipada.</summary>
    public void SetWeaponEnabled(bool value)
    {
        weaponEnabled = value;
        if (!value) weaponDisabledAt = Time.unscaledTime;
    }

    /// <summary>
    /// Direção de mira pelo analógico direito (com uma pequena tolerância logo depois de soltar).
    /// Falso quando o analógico direito não está sendo usado.
    /// </summary>
    public bool TryGetAim(out Vector2 direction)
    {
        direction = Vector2.zero;
        Gamepad g = Gamepad.current;
        if (!GamepadSupport.UsingGamepad || g == null) return false;

        Vector2 stick = g.rightStick.ReadValue();
        if (stick.magnitude > Deadzone)
        {
            direction = stick.normalized;
            return true;
        }
        if (Time.unscaledTime - lastAimTime <= AimGrace)
        {
            direction = lastAim;
            return true;
        }
        return false;
    }

    private void Awake()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = GetSprite();
        sr.enabled = false;
        SetTopSorting();
    }

    private void LateUpdate()
    {
        if (player == null) { Destroy(gameObject); return; }

        float dt = Time.unscaledDeltaTime;
        Gamepad g = Gamepad.current;

        if (!CanShow(g))
        {
            // Mouse em uso, jogo pausado, sem espada ou player morto: some na hora
            offset = Vector2.zero;
            alpha = 0f;
            Apply();
            return;
        }

        Vector2 stick = g.rightStick.ReadValue();
        float mag = stick.magnitude;
        if (mag > Deadzone)
        {
            Vector2 dir = stick / mag;
            float t = Mathf.InverseLerp(Deadzone, 1f, Mathf.Min(mag, 1f));
            Vector2 target = dir * Mathf.Lerp(MinRadius, MaxRadius, t);
            offset = Vector2.Lerp(offset, target, 1f - Mathf.Exp(-FollowSpeed * dt));
            alpha = Mathf.MoveTowards(alpha, 1f, dt / FadeInTime);
            lastAim = dir;
            lastAimTime = Time.unscaledTime;
        }
        else
        {
            // Soltou: volta para o centro do player enquanto desaparece
            offset = Vector2.Lerp(offset, Vector2.zero, 1f - Mathf.Exp(-ReturnSpeed * dt));
            alpha = Mathf.MoveTowards(alpha, 0f, dt / FadeOutTime);
            if (alpha <= 0f) offset = Vector2.zero;
        }
        Apply();
    }

    private bool CanShow(Gamepad g)
    {
        if (!GamepadSupport.UsingGamepad || g == null) return false;
        if (Time.timeScale == 0f) return false; // pausado (o hit stop usa 0,05, não 0)
        if (GameUI.IsAnyModalOpen) return false; // diálogo, tutorial, cutscene ou carteira
        if (!player.gameObject.activeInHierarchy) return false;
        if (playerBody != null && playerBody.bodyType != RigidbodyType2D.Dynamic) return false; // morto
        return weaponEnabled || Time.unscaledTime - weaponDisabledAt < WeaponGrace;
    }

    private void Apply()
    {
        bool visible = alpha > 0.001f;
        if (sr.enabled != visible) sr.enabled = visible;
        if (!visible) return;

        Vector3 p = player.position + bodyOffset + (Vector3)offset;
        transform.position = new Vector3(p.x, p.y, player.position.z);
        sr.color = new Color(1f, 1f, 1f, alpha);

        // Mesmo tamanho na tela, qualquer que seja o zoom da câmera
        Camera cam = Camera.main;
        float size = cam != null && cam.orthographic ? 2f * cam.orthographicSize * ScreenHeightFraction : 0.45f;
        transform.localScale = Vector3.one * size;
    }

    /// <summary>Camada de ordenação mais alta do projeto: a mira fica por cima de tudo no mundo.</summary>
    private void SetTopSorting()
    {
        int bestId = 0;
        int bestValue = int.MinValue;
        foreach (SortingLayer layer in SortingLayer.layers)
        {
            if (layer.value > bestValue) { bestValue = layer.value; bestId = layer.id; }
        }
        sr.sortingLayerID = bestId;
        sr.sortingOrder = 30000;
    }

    /// <summary>Sprite de 1 unidade feito da textura do cursor do mouse (ou uma mira simples, se faltar).</summary>
    private static Sprite GetSprite()
    {
        if (cachedSprite != null) return cachedSprite;

        Texture2D tex = Resources.Load<Texture2D>("General Assets/cursor");
        if (tex == null) tex = BuildFallbackTexture(); // a textura do cursor já é importada em "Point"
        cachedSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        cachedSprite.name = "MiraControle";
        return cachedSprite;
    }

    private static Texture2D BuildFallbackTexture()
    {
        const int n = 16;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                bool vertical = (x == 7 || x == 8) && (y < 6 || y > 9) && y > 1 && y < 14;
                bool horizontal = (y == 7 || y == 8) && (x < 6 || x > 9) && x > 1 && x < 14;
                tex.SetPixel(x, y, vertical || horizontal ? Color.white : clear);
            }
        }
        tex.Apply();
        return tex;
    }
}
