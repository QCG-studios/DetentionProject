using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerStamina : MonoBehaviour
{
    [Header("Events")]
    public GameEvent onStaminaChanged;

    [Header("Stamina")]
    [SerializeField] private int maxStamina;
    [SerializeField] private float staminaRegenRate;
    [SerializeField] private float staminaUseRate;

    private float currentStamina;
    private Coroutine regenCoroutine;
    /// <summary>Pausa depois de gastar (esquiva/corrida) antes de regenerar.</summary>
    private const float RegenDelay = 0.8f;
    private float regenBlockedUntil;

    /// <summary>Stamina máxima: a do prefab mais a que veio dos baús.</summary>
    public int MaxStamina => maxStamina + GameProgress.Data.bonusStamina;

    private void Awake()
    {
        currentStamina = MaxStamina;
    }

    public void Refill()
    {
        currentStamina = MaxStamina;
        onStaminaChanged.Raise(this, currentStamina);
    }

    public float GetCurrentStamina()
    {
        return currentStamina;
    }

    public void UseStamina()
    {
        regenBlockedUntil = Time.time + RegenDelay * 0.5f;
        currentStamina -= staminaUseRate * Time.deltaTime;
        currentStamina = Mathf.Clamp(currentStamina, 0, MaxStamina);
        onStaminaChanged.Raise(this, currentStamina);

        StopRegen();
    }

    public void UpdateStamina(float value)
    {
        currentStamina += value;
        currentStamina = Mathf.Clamp(currentStamina, 0, MaxStamina);
        onStaminaChanged.Raise(this, currentStamina);

        StopRegen();
        if (value < 0f) regenBlockedUntil = Time.time + RegenDelay;
    }

    private void StopRegen()
    {
        if (regenCoroutine != null)
        {
            StopCoroutine(regenCoroutine);
            regenCoroutine = null;
        }
    }

    public void StartRegen()
    {
        if (regenCoroutine == null && Time.time >= regenBlockedUntil)
        {
            regenCoroutine = StartCoroutine(RegenStamina());
        }
    }

    private IEnumerator RegenStamina()
    {
        while (currentStamina < MaxStamina)
        {
            currentStamina += staminaRegenRate * Time.deltaTime;
            currentStamina = Mathf.Clamp(currentStamina, 0, MaxStamina);
            onStaminaChanged.Raise(this, currentStamina);
            yield return null;
        }
        regenCoroutine = null;
    }
}
