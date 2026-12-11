using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Chegada ao Diretor. Na primeira vez: barras de cinema, o player caminha sozinho pelo corredor, a
/// câmera abre o zoom no caminho e fecha ao chegar na arena; o Diretor (humano) fala e vira dragão.
/// Nas tentativas seguintes: controle normal no corredor e só a transformação, mais rápida.
/// A transformação é feita pixel a pixel (a mesma grade de 1/16 dos sprites), com o fogo do PixelFireTrail.
/// </summary>
public class DirectorIntro : MonoBehaviour
{
    /// <summary>Teste automático: começa direto como dragão.</summary>
    public static bool Skip;

    private const float WalkSpeed = 4.6f;
    private const float StopInside = 3.4f;     // quanto o player entra na arena
    private const float CorridorZoom = 9.2f;
    private const float TalkZoom = 4.4f;
    private const float DragonZoom = 7.8f;

    private static DirectorIntro current;
    /// <summary>A cena está tocando? (bloqueia pausa, carteira e itens)</summary>
    public static bool IsPlaying => current != null && current.playing;

    private BossController boss;
    private float gateY;
    private bool playing, walking;
    private Transform player;
    private PlayerMovement movement;
    private PlayerInputReader input;

    private readonly List<CinemachineVirtualCamera> cams = new List<CinemachineVirtualCamera>();
    private Transform focus;
    private float baseZoom = 6f, zoom;

    private readonly List<Light2D> dragonLights = new List<Light2D>();
    private Light2D globalLight;
    private float globalIntensity;

    public static void Place(Scene scene, BossController boss, float gateY)
    {
        GameObject go = new GameObject("ChegadaDoDiretor");
        SceneManager.MoveGameObjectToScene(go, scene);
        DirectorIntro intro = go.AddComponent<DirectorIntro>();
        intro.boss = boss;
        intro.gateY = gateY;
        current = intro;
    }

    private void Start()
    {
        if (boss == null || !boss.gameObject.activeInHierarchy) { enabled = false; return; } // já derrotado

        foreach (Light2D l in FindObjectsOfType<Light2D>())
            if (l.lightType == Light2D.LightType.Global && l.gameObject.scene == gameObject.scene)
            {
                globalLight = l;
                globalIntensity = l.intensity;
                break;
            }
        foreach (Light2D l in boss.GetComponentsInChildren<Light2D>())
        {
            if (!l.enabled) continue;
            dragonLights.Add(l);
            l.enabled = false;
        }

        if (Skip) { BecomeDragon(); return; }
        PlayState("HumanIdle");
        if (!GameProgress.Data.directorIntroSeen) StartCoroutine(Walk());
    }

    private void Update()
    {
        // Diálogos e menus religam os controles ao fechar: durante a cena eles ficam desligados
        if (playing && input != null && Time.timeScale > 0f && input.IsPlayerActionEnabled) input.DisablePlayerAction();
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
        if (!playing) return;
        playing = false;
        if (GameUI.Instance != null)
        {
            GameUI.Instance.CancelDialogue();
            GameUI.Instance.SetLetterbox(false);
        }
        if (input != null) input.EnablePlayerAction();
    }

    // ------------------------------------------------------------------ player e câmera

    private bool FindPlayer()
    {
        if (player != null) return true;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        PlayerLife life = p != null ? p.GetComponent<PlayerLife>() : null;
        if (life == null) return false;
        player = p.transform;
        movement = p.GetComponent<PlayerMovement>();
        input = life.input;
        return true;
    }

    private void Begin()
    {
        playing = true;
        if (input != null) input.DisablePlayerAction();
        if (focus != null) return;
        cams.AddRange(FindObjectsOfType<CinemachineVirtualCamera>());
        if (cams.Count > 0) baseZoom = cams[0].m_Lens.OrthographicSize;
        zoom = baseZoom;
        focus = new GameObject("FocoDaCena").transform;
        focus.position = player.position;
        foreach (CinemachineVirtualCamera cam in cams) cam.Follow = focus;
    }

    private void End()
    {
        SetZoom(baseZoom);
        foreach (CinemachineVirtualCamera cam in cams)
            if (cam != null && player != null) cam.Follow = player;
        cams.Clear();
        if (focus != null) Destroy(focus.gameObject);
        focus = null;
        GameUI.Instance.SetLetterbox(false);
        playing = false;
        if (input != null) input.EnablePlayerAction();
    }

    private void SetZoom(float size)
    {
        zoom = size;
        foreach (CinemachineVirtualCamera cam in cams)
            if (cam != null) cam.m_Lens.OrthographicSize = size;
    }

    private IEnumerator MoveCamera(Vector3 target, float size, float time)
    {
        Vector3 from = focus.position;
        float fromZoom = zoom;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / time);
            focus.position = Vector3.Lerp(from, target, k);
            SetZoom(Mathf.Lerp(fromZoom, size, k));
            yield return null;
        }
        focus.position = target;
        SetZoom(size);
    }

    private static void Shake(float intensity, float time)
    {
        if (CinemachineShake.Instance != null) CinemachineShake.Instance.shakeCamera(intensity, time);
    }

    private void PlayState(string state)
    {
        Animator anim = boss.GetComponent<Animator>();
        if (anim != null) anim.Play(state, 0, 0f);
    }

    // ------------------------------------------------------------------ corredor

    private IEnumerator Walk()
    {
        playing = walking = true;
        for (float t = 0f; t < 5f && !FindPlayer(); t += Time.deltaTime) yield return null;
        if (player == null || player.position.y > gateY)
        {
            playing = walking = false;
            yield break;
        }
        yield return null; // deixa a cena posicionar o player

        Begin();
        GameUI.Instance.SetLetterbox(true);
        movement.FaceDirection(Vector2.up);
        yield return new WaitForSeconds(0.8f);

        float startY = player.position.y, stopY = gateY + StopInside, stuck = 0f, bestY = startY;
        while (player != null && player.position.y < stopY)
        {
            Vector2 dir = new Vector2(Mathf.Clamp((boss.transform.position.x - player.position.x) * 1.5f, -0.35f, 0.35f), 1f).normalized;
            movement.StartScriptedWalk(dir * WalkSpeed);

            // 0 no começo do corredor, 1 na entrada da arena
            float p = Mathf.InverseLerp(startY, gateY, player.position.y);
            float wide = Mathf.SmoothStep(0f, 1f, p / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (p - 0.72f) / 0.28f));
            SetZoom(Mathf.Lerp(baseZoom, CorridorZoom, wide));
            focus.position = player.position + Vector3.up * (2.2f * wide); // mostra mais do que vem pela frente

            if (player.position.y > bestY + 0.05f) { bestY = player.position.y; stuck = 0f; }
            else stuck += Time.deltaTime;
            if (stuck > 1.5f) break; // algo no caminho: devolve o controle
            yield return null;
        }

        if (movement != null) movement.StopScriptedWalk(Vector2.up);
        walking = false;
        if (player == null || player.position.y < gateY) End();
    }

    // ------------------------------------------------------------------ revelação

    /// <summary>Chamado pelo BossController quando o player entra na arena, antes da luta.</summary>
    public IEnumerator Reveal()
    {
        while (walking) yield return null;
        if (Skip || !FindPlayer()) { BecomeDragon(); yield break; }

        bool full = !GameProgress.Data.directorIntroSeen;
        Begin();
        Vector3 human = boss.transform.position;

        if (full)
        {
            GameUI.Instance.SetLetterbox(true);
            yield return new WaitForSeconds(0.5f);
            yield return MoveCamera(human, TalkZoom, 1.3f);
            yield return new WaitForSeconds(0.3f);

            bool done = false;
            GameUI.Instance.ShowDialogue("Diretor", new List<string>
            {
                $"Você não deveria estar aqui, {QuestGiver.G("aluno", "aluna")}.",
                "Derrotou a Rainha, derrotou o Golem... e ainda acha que vai sair impune?",
                "A sua detenção começa agora!",
            }, () => done = true);
            while (!done) yield return null;
            yield return new WaitForSeconds(0.3f);
            yield return TurnIntoDragon(1f, human + new Vector3(0f, 0.6f, 0f), human + new Vector3(0f, 0.9f, 0f));
            GameProgress.Data.directorIntroSeen = true;
            GameProgress.Save();
            yield return new WaitForSeconds(0.4f);
            yield return MoveCamera(player.position, baseZoom, 1f);
        }
        else
        {
            Vector3 middle = Vector3.Lerp(player.position, human, 0.55f);
            yield return MoveCamera(middle, DragonZoom, 0.45f);
            yield return TurnIntoDragon(2.3f, middle, middle);
            yield return MoveCamera(player.position, baseZoom, 0.45f);
        }
        End();
    }

    private void BecomeDragon()
    {
        Animator anim = boss.GetComponent<Animator>();
        if (anim != null)
        {
            anim.speed = 1f;
            anim.Play("DirectorDragonIdle", 0, 0f);
            anim.Update(0f);
        }
        foreach (Light2D l in dragonLights) if (l != null) l.enabled = true;
        BossLife life = boss.GetComponent<BossLife>();
        if (life != null) life.RefitColliderToSprite();
    }

    // ------------------------------------------------------------------ transformação

    private static readonly Color32 Hot = new Color32(255, 250, 222, 255);
    private static readonly Color32 Yellow = new Color32(255, 214, 84, 255);
    private static readonly Color32 Orange = new Color32(255, 148, 38, 255);
    private static readonly Color32 Red = new Color32(226, 78, 26, 255);
    private static readonly Color32 Dark = new Color32(120, 30, 28, 255);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    // Tela da transformação, em pixels do sprite: 80x80 do dragão com uma folga embaixo (pés do humano)
    private const int W = 80, Pad = 8, H = 80 + Pad, PivotY = 16;
    private readonly bool[] humanMask = new bool[W * H], dragonMask = new bool[W * H];
    private readonly float[] growAt = new float[W * H], coolAt = new float[W * H];
    private readonly List<int> dragonPixels = new List<int>();
    private readonly Color32[] canvas = new Color32[W * H];
    private Texture2D canvasTexture;

    /// <summary>Lê o contorno dos dois sprites (a textura não é legível, então passa pela placa de vídeo).</summary>
    private bool BuildMasks()
    {
        if (canvasTexture != null) return true;
        Sprite human = null, dragon = null;
        foreach (Sprite s in Resources.LoadAll<Sprite>("Sprites/Enemies/BossSprites/Director"))
        {
            if (s.name == "Director_0") human = s;
            if (s.name == "Director_4") dragon = s;
        }
        if (human == null || dragon == null) return false;

        Texture2D sheet = human.texture;
        RenderTexture rt = RenderTexture.GetTemporary(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32);
        RenderTexture before = RenderTexture.active;
        Graphics.Blit(sheet, rt);
        RenderTexture.active = rt;
        Texture2D copy = new Texture2D(sheet.width, sheet.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, sheet.width, sheet.height), 0, 0);
        copy.Apply();
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] px = copy.GetPixels32();
        Destroy(copy);

        float farthest = 1f;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                humanMask[i] = Opaque(px, sheet.width, human, x, y - PivotY + Mathf.RoundToInt(human.pivot.y));
                dragonMask[i] = Opaque(px, sheet.width, dragon, x, y - PivotY + Mathf.RoundToInt(dragon.pivot.y));
                if (!dragonMask[i]) continue;
                dragonPixels.Add(i);
                farthest = Mathf.Max(farthest, Vector2.Distance(new Vector2(x, y), new Vector2(W * 0.5f, PivotY)));
            }
        foreach (int i in dragonPixels)
        {
            int x = i % W, y = i / W;
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(W * 0.5f, PivotY)) / farthest;
            float n = Mathf.Clamp01(Mathf.PerlinNoise(x * 0.13f + 7.3f, y * 0.13f + 2.1f));
            growAt[i] = Mathf.Clamp01(d * 0.72f + n * 0.28f);
            float m = Mathf.Clamp01(Mathf.PerlinNoise(x * 0.17f + 31.7f, y * 0.17f + 11.9f));
            coolAt[i] = Mathf.Clamp01(m * 0.6f + (1f - d) * 0.2f + Hash(i) * 0.2f);
        }

        canvasTexture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        return dragonPixels.Count > 0;
    }

    private static bool Opaque(Color32[] px, int width, Sprite s, int x, int y)
    {
        Rect r = s.rect;
        if (x < 0 || y < 0 || x >= r.width || y >= r.height) return false;
        return px[((int)r.y + y) * width + (int)r.x + x].a > 40;
    }

    private static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);

    private void Paint()
    {
        canvasTexture.SetPixels32(canvas);
        canvasTexture.Apply();
    }

    private void PaintHuman(bool on)
    {
        for (int i = 0; i < canvas.Length; i++) canvas[i] = on && humanMask[i] ? Hot : Clear;
        Paint();
    }

    /// <summary>O corpo incandescente cresce do humano até a forma do dragão, com a borda em brasa.</summary>
    private void PaintGrow(float g)
    {
        for (int i = 0; i < canvas.Length; i++)
        {
            Color32 c = humanMask[i] && g < 0.35f ? Hot : Clear;
            float age = g - growAt[i];
            if (dragonMask[i] && age >= 0f) c = age < 0.03f ? Red : age < 0.07f ? Orange : age < 0.13f ? Yellow : Hot;
            canvas[i] = c;
        }
        Paint();
    }

    /// <summary>A brasa esfria pixel a pixel e revela o dragão que está embaixo.</summary>
    private void PaintCool(float c)
    {
        foreach (int i in dragonPixels)
        {
            float age = c - coolAt[i];
            canvas[i] = age < 0f ? Hot : age < 0.08f ? Yellow : age < 0.16f ? Orange : age < 0.24f ? Red : age < 0.3f ? Dark : Clear;
        }
        Paint();
    }

    private Vector3 PixelToWorld(int i, Vector3 origin) =>
        origin + new Vector3((i % W + 0.5f - W * 0.5f) / 16f, (i / W + 0.5f - PivotY) / 16f, 0f);

    /// <param name="rate">1 = cena completa; maior = mais rápida.</param>
    private IEnumerator TurnIntoDragon(float rate, Vector3 chargeView, Vector3 dragonView)
    {
        if (!BuildMasks()) { BecomeDragon(); yield break; }

        SpriteRenderer sr = boss.GetComponent<SpriteRenderer>();
        Animator anim = boss.GetComponent<Animator>();
        ProgressionAssets sfx = ProgressionAssets.Instance;
        Vector3 origin = boss.transform.position;
        string layer = sr.sortingLayerName;

        SpriteRenderer glow = BossFx.MakeSprite("DiretorIncandescente", Sprite.Create(canvasTexture, new Rect(0, 0, W, H), new Vector2(0.5f, (float)PivotY / H), 16f),
                                                origin, Color.white, layer, sr.sortingOrder + 2);
        PixelFireTrail fireBack = PixelFireTrail.Create("FogoAtras", glow.sharedMaterial, sr.sortingLayerID, sr.sortingOrder - 1, gameObject.scene);
        PixelFireTrail fireFront = PixelFireTrail.Create("FogoFrente", glow.sharedMaterial, sr.sortingLayerID, sr.sortingOrder + 4, gameObject.scene);
        GameObject lamp = new GameObject("LuzDaTransformacao");
        lamp.transform.position = origin;
        Light2D light = BossFx.AddLight(lamp, new Color(1f, 0.5f, 0.2f), 0f, 9f);

        // 1) Carga: treme, pisca incandescente e puxa o fogo em volta num redemoinho; a sala escurece
        if (sfx != null) GameSfx.Play(sfx.transformChargeSound, 0.7f, rate > 1f ? 1.3f : 0.9f, rate > 1f ? 1.3f : 0.9f);
        float chargeTime = 2.4f / rate, emit = 0f, blink = 0f, rumble = 0f;
        Vector3 view = focus.position;
        for (float t = 0f; t < chargeTime; t += Time.deltaTime)
        {
            float k = t / chargeTime;
            focus.position = Vector3.Lerp(view, chargeView, Mathf.SmoothStep(0f, 1f, k * 2f));
            boss.transform.position = origin + new Vector3(Mathf.Round(Mathf.Sin(t * 55f) * (k * 2f)) / 16f, 0f, 0f);
            blink += Time.deltaTime * Mathf.Lerp(2f, 7f, k);
            PaintHuman(Mathf.Repeat(blink, 1f) > 0.55f || k > 0.93f);
            glow.transform.position = boss.transform.position;
            light.intensity = Mathf.Lerp(0f, 1.8f, k) + Mathf.Sin(t * 30f) * 0.15f * k;
            if (globalLight != null) globalLight.intensity = Mathf.Lerp(globalIntensity, globalIntensity * 0.4f, Mathf.Clamp01(k * 2f));

            for (emit += Time.deltaTime * Mathf.Lerp(60f, 260f, k); emit >= 1f; emit -= 1f)
            {
                float a = Random.value * Mathf.PI * 2f, r = Random.Range(1.4f, 3f);
                Vector2 from = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.75f);
                Vector2 side = new Vector2(-from.y, from.x) * 2.4f;
                (from.y > 0f ? fireBack : fireFront).Spray((Vector2)origin + from, -from * 2.6f + side, Random.Range(0.5f, 0.85f), Random.Range(1f, 4f), 0.35f);
            }
            if ((rumble -= Time.deltaTime) <= 0f) { Shake(0.6f + 2f * k, 0.3f); rumble = 0.2f; }
            yield return null;
        }
        boss.transform.position = origin;
        glow.transform.position = origin;

        // 2) O corpo incandescente cresce até a forma do dragão; a câmera abre
        sr.enabled = false;
        float growTime = 1.5f / rate, fromZoom = zoom;
        view = focus.position;
        for (float t = 0f; t < growTime; t += Time.deltaTime)
        {
            float k = t / growTime;
            float g = Mathf.Lerp(0f, 1.13f, k * k * (3f - 2f * k));
            PaintGrow(g);
            focus.position = Vector3.Lerp(view, dragonView + Vector3.up, Mathf.SmoothStep(0f, 1f, k));
            SetZoom(Mathf.Lerp(fromZoom, DragonZoom, Mathf.SmoothStep(0f, 1f, k)));
            light.intensity = Mathf.Lerp(1.8f, 2.8f, k);
            lamp.transform.position = origin + Vector3.up * (2f * k);
            for (emit += Time.deltaTime * 420f; emit >= 1f; emit -= 1f)
            {
                // faíscas saindo da borda que está crescendo
                int i = dragonPixels[Random.Range(0, dragonPixels.Count)];
                if (Mathf.Abs(g - growAt[i]) > 0.12f) continue;
                Vector3 p = PixelToWorld(i, origin);
                Vector2 outward = ((Vector2)(p - origin)).normalized;
                (Random.value < 0.5f ? fireBack : fireFront).Spray(p, outward * Random.Range(1f, 5f) + Vector2.up, Random.Range(0.4f, 0.9f), Random.Range(1f, 4f), 0.9f);
            }
            if ((rumble -= Time.deltaTime) <= 0f) { Shake(2.5f + 2f * k, 0.3f); rumble = 0.2f; }
            yield return null;
        }

        // 3) Explosão: clarão, ondas e fogo para todo lado
        Vector3 chest = origin + Vector3.up * 2f;
        if (sfx != null)
        {
            GameSfx.Play(sfx.transformBurstSound, 0.9f, 0.7f, 0.7f);
            GameSfx.Play(sfx.slamSound, 0.8f, 0.7f, 0.7f);
        }
        Shake(9f, 0.9f);
        BossFx.Shockwave(origin, 5f, new Color(1f, 0.75f, 0.35f, 0.9f), 0.5f);
        BossFx.Shockwave(origin, 8f, new Color(1f, 0.35f, 0.2f, 0.8f), 0.8f);
        BossFx.Scorch(origin, 3.2f, 8f);
        BossFx.Dust(origin, 14, 2.4f, 4f);
        fireBack.Burst(chest, 120, 15f);
        fireFront.Burst(chest, 90, 11f);
        SpriteRenderer flash = BossFx.MakeSprite("Clarao", BossFx.Pixel, focus.position, new Color(1f, 0.93f, 0.8f, 0.85f), BossFx.AirLayer, 900);
        flash.transform.localScale = new Vector3(80f, 50f, 1f);

        // 4) A brasa esfria pixel a pixel e o dragão aparece
        sr.enabled = true;
        BecomeDragon();
        if (anim != null) anim.speed = 0f; // parado no quadro que a brasa cobre
        float coolTime = 1.5f / rate;
        for (float t = 0f; t < coolTime; t += Time.deltaTime)
        {
            float k = t / coolTime;
            PaintCool(Mathf.Lerp(-0.05f, 1.32f, k));
            flash.color = new Color(1f, 0.93f, 0.8f, 0.85f * Mathf.Clamp01(1f - t / 0.35f));
            light.intensity = Mathf.Lerp(3f, 1.2f, k);
            if (globalLight != null) globalLight.intensity = Mathf.Lerp(globalIntensity * 0.4f, globalIntensity, k);
            for (emit += Time.deltaTime * 110f * (1f - k); emit >= 1f; emit -= 1f)
                fireFront.Spray(PixelToWorld(dragonPixels[Random.Range(0, dragonPixels.Count)], origin), Vector2.up * Random.Range(0.5f, 2.5f),
                                Random.Range(0.5f, 1f), Random.Range(1f, 3f), 1f);
            yield return null;
        }
        Destroy(flash.gameObject);
        Destroy(glow.sprite);
        Destroy(glow.gameObject);
        if (anim != null) anim.speed = 1f;
        if (globalLight != null) globalLight.intensity = globalIntensity;

        // 5) Rugido: estufa o corpo, ondas na altura da cabeça e a tela treme
        Vector3 mouth = origin + new Vector3(0f, 3.4f, 0f), scale = boss.transform.localScale;
        if (sfx != null)
        {
            GameSfx.Play(sfx.transformBurstSound, 1f, 0.5f, 0.5f);
            GameSfx.Play(sfx.fireballSound, 0.8f, 0.5f, 0.5f);
        }
        Shake(6f, 0.9f / rate);
        float roarTime = 1.1f / rate, wave = 0f;
        for (float t = 0f; t < roarTime; t += Time.deltaTime)
        {
            float k = t / roarTime;
            boss.transform.localScale = scale * (1f + 0.1f * Mathf.Sin(Mathf.Clamp01(k * 1.15f) * Mathf.PI) + 0.012f * Mathf.Sin(t * 60f) * (1f - k));
            light.intensity = Mathf.Lerp(2f, 0f, k);
            if ((wave -= Time.deltaTime) <= 0f && k < 0.7f)
            {
                SpriteRenderer ring = BossFx.MakeSprite("Rugido", BossFx.Ring, mouth, new Color(1f, 0.6f, 0.3f, 0.7f), BossFx.AirLayer, 30);
                StartCoroutine(Expand(ring, 6f, 0.5f));
                wave = 0.18f;
            }
            for (emit += Time.deltaTime * 160f * (1f - k); emit >= 1f; emit -= 1f)
            {
                Vector2 dir = Quaternion.Euler(0f, 0f, Random.Range(-70f, 70f)) * Vector2.down;
                fireFront.Spray(mouth, dir * Random.Range(4f, 10f), Random.Range(0.4f, 0.8f), Random.Range(2f, 5f), 0.9f);
            }
            yield return null;
        }
        boss.transform.localScale = scale;
        Destroy(lamp);
        fireBack.StopEmitting();
        fireFront.StopEmitting();
    }

    private static IEnumerator Expand(SpriteRenderer ring, float diameter, float time)
    {
        Color c = ring.color;
        for (float t = 0f; t < time && ring != null; t += Time.deltaTime)
        {
            float k = t / time;
            ring.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, diameter, 1f - (1f - k) * (1f - k));
            ring.color = new Color(c.r, c.g, c.b, c.a * (1f - k));
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
    }
}
