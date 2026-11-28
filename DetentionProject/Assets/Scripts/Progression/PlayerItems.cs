using System.Collections;
using UnityEngine;

/// <summary>
/// Efeitos dos itens no player:
/// - Caneca de Café, no estilo do frasco de Estus (TCC 3.2.4): tomar um gole leva um
///   instante (o player anda devagar e não ataca), depois a vida sobe aos poucos.
///   As cargas são limitadas e só voltam ao descansar numa cafeteira (ou ao morrer).
/// - Pudim: velocidade permanente.
/// Adicionado automaticamente pelo ProgressionManager.
/// </summary>
public class PlayerItems : MonoBehaviour
{
    public const int CoffeeHeal = 5;
    public const float PudimSpeedMultiplier = 1.2f;
    public const float SipDuration = 0.75f;
    public const float HealDuration = 0.5f;

    /// <summary>O player está bebendo café (a espada não ataca nesse momento).</summary>
    public static bool IsDrinking { get; private set; }

    private PlayerLife life;
    private PlayerMovement movement;
    private PlayerInputReader input;
    private SpriteRenderer playerSprite;
    private Coroutine drinkRoutine;

    private void Awake()
    {
        life = GetComponent<PlayerLife>();
        movement = GetComponent<PlayerMovement>();
        playerSprite = GetComponent<SpriteRenderer>();
        input = life != null ? life.input : null;
    }

    private void OnEnable()
    {
        if (input != null) input.UseItemEvent += OnUseItem;
        GameProgress.OnProgressChanged += ApplyPassiveItems;
        ApplyPassiveItems();
    }

    private void OnDisable()
    {
        if (input != null) input.UseItemEvent -= OnUseItem;
        GameProgress.OnProgressChanged -= ApplyPassiveItems;
        StopDrinking();
    }

    private void ApplyPassiveItems()
    {
        if (movement != null)
            movement.speedMultiplier = GameProgress.Data.hasPudim ? PudimSpeedMultiplier : 1f;
    }

    private void OnUseItem()
    {
        ProgressData d = GameProgress.Data;
        if (!d.hasCoffee || life == null || IsDrinking || life.IsDead) return;

        if (d.coffeeCharges <= 0)
        {
            GameUI.Instance.ShowMessage("A caneca está vazia... Descanse numa cafeteira para encher de novo.", 2.5f);
            return;
        }

        drinkRoutine = StartCoroutine(Drink());
    }

    private IEnumerator Drink()
    {
        IsDrinking = true;
        ProgressData d = GameProgress.Data;
        d.coffeeCharges--;
        GameProgress.Save();
        GameUI.Instance.PulseCoffee();
        if (movement != null) movement.itemSpeedFactor = 0.35f;

        ProgressionAssets assets = ProgressionAssets.Instance;
        PlayClip(assets != null ? assets.drinkSound : null);

        // Caneca aparece sobre a cabeça e inclina como se estivesse bebendo
        GameObject cup = new GameObject("CoffeeCup");
        cup.transform.SetParent(transform, false);
        SpriteRenderer sr = cup.AddComponent<SpriteRenderer>();
        sr.sprite = KeyItems.GetSprite(KeyItem.Coffee);
        if (playerSprite != null)
        {
            sr.sortingLayerID = playerSprite.sortingLayerID;
            sr.sortingOrder = playerSprite.sortingOrder + 5;
            sr.sharedMaterial = playerSprite.sharedMaterial;
        }
        Vector3 basePos = new Vector3(0, 1.05f, 0);
        float baseScale = sr.sprite != null ? 0.55f / Mathf.Max(0.01f, sr.sprite.bounds.size.y) : 1f;
        cup.transform.localScale = Vector3.one * baseScale;

        for (float t = 0; t < SipDuration; t += Time.deltaTime)
        {
            float k = t / SipDuration;
            cup.transform.localPosition = basePos + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.12f;
            cup.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, 55f, Mathf.SmoothStep(0, 1, k)));
            yield return null;
        }

        PlayClip(assets != null ? assets.healSound : null);
        // A vida sobe aos poucos, como o Estus
        int healed = 0;
        float step = HealDuration / CoffeeHeal;
        while (healed < CoffeeHeal && life != null && !life.IsDead)
        {
            life.Heal(1);
            healed++;
            StartCoroutine(HealFlash());
            yield return new WaitForSeconds(step);
        }

        Destroy(cup);
        StopDrinking();
    }

    private IEnumerator HealFlash()
    {
        if (playerSprite == null) yield break;
        Color baseColor = Color.white;
        playerSprite.color = new Color(0.75f, 1f, 0.7f);
        yield return new WaitForSeconds(0.06f);
        if (playerSprite != null) playerSprite.color = baseColor;
    }

    private void StopDrinking()
    {
        if (drinkRoutine != null) StopCoroutine(drinkRoutine);
        drinkRoutine = null;
        IsDrinking = false;
        if (movement != null) movement.itemSpeedFactor = 1f;
        Transform cup = transform.Find("CoffeeCup");
        if (cup != null) Destroy(cup.gameObject);
        if (playerSprite != null) playerSprite.color = Color.white;
    }

    private void PlayClip(AudioClip clip)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, Camera.main != null ? Camera.main.transform.position : transform.position, 0.8f);
    }

    /// <summary>Recarrega o café (descanso na cafeteira ou ao reviver).</summary>
    public static void RefillCoffee()
    {
        ProgressData d = GameProgress.Data;
        if (!d.hasCoffee || d.coffeeCharges == GameProgress.CoffeeMaxCharges) return;
        d.coffeeCharges = GameProgress.CoffeeMaxCharges;
        GameProgress.Save();
    }
}
