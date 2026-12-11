using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    public Slider slider;

    public void SetMaxHealth(int newMaxHealth)
    {
        slider.maxValue = newMaxHealth;
    }

    public void SetHealth(int health)
    {
        slider.value = health;
    }

    public void UpdateHealth(Component sender, object data)
    {
        if (data is int health)
        {
            if (sender is PlayerLife life && life.MaxHealth > 0) SetMaxHealth(life.MaxHealth);
            BarTrail.Attach(slider, new Color(1f, 0.92f, 0.75f, 0.9f));
            SetHealth(health);
        }
    }
}
