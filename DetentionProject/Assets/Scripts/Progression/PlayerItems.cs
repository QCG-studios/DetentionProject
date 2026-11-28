using UnityEngine;

/// <summary>
/// Efeitos dos itens no player: Café (cura com cargas, tecla F / botão Norte)
/// e Pudim (velocidade). Adicionado automaticamente pelo ProgressionManager.
/// </summary>
public class PlayerItems : MonoBehaviour
{
    public const int CoffeeHeal = 5;
    public const float PudimSpeedMultiplier = 1.2f;

    private PlayerLife life;
    private PlayerMovement movement;
    private PlayerInputReader input;

    private void Awake()
    {
        life = GetComponent<PlayerLife>();
        movement = GetComponent<PlayerMovement>();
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
    }

    private void ApplyPassiveItems()
    {
        if (movement != null)
            movement.speedMultiplier = GameProgress.Data.hasPudim ? PudimSpeedMultiplier : 1f;
    }

    private void OnUseItem()
    {
        ProgressData d = GameProgress.Data;
        if (!d.hasCoffee || life == null) return;

        if (d.coffeeCharges <= 0)
        {
            GameUI.Instance.ShowMessage("O café acabou. Volte à escola para encher a caneca.", 2.5f);
            return;
        }

        if (!life.Heal(CoffeeHeal))
        {
            GameUI.Instance.ShowMessage("Sua vida já está cheia.", 1.5f);
            return;
        }

        d.coffeeCharges--;
        GameProgress.Save();
    }

    /// <summary>Recarrega o café (ao entrar na escola ou ao reviver).</summary>
    public static void RefillCoffee()
    {
        ProgressData d = GameProgress.Data;
        if (!d.hasCoffee || d.coffeeCharges == GameProgress.CoffeeMaxCharges) return;
        d.coffeeCharges = GameProgress.CoffeeMaxCharges;
        GameProgress.Save();
    }
}
