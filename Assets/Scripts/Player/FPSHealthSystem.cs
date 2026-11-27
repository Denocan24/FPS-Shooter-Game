using UnityEngine;
using System;

/// <summary>
/// FPS Can Sistemi — Hasar alma, iyileşme, ölüm yönetimi.
/// Event-driven mimari ile HUD'a veri sağlar.
/// </summary>
public class FPSHealthSystem : MonoBehaviour
{
    [Header("=== Can Ayarları ===")]
    [Tooltip("Maksimum can değeri")]
    [SerializeField] private float maxHealth = 100f;

    // ---- Public Properties ----
    public float CurrentHealth { get; private set; }
    public float MaxHealth => maxHealth;
    public float HealthPercent => maxHealth > 0f ? CurrentHealth / maxHealth : 0f;
    public bool IsAlive => CurrentHealth > 0f;

    // ---- Events ----
    /// <summary>Can değiştiğinde tetiklenir. (mevcut, maksimum, delta — negatif=hasar, pozitif=iyileşme)</summary>
    public event Action<float, float, float> OnHealthChanged;
    /// <summary>Oyuncu öldüğünde tetiklenir.</summary>
    public event Action OnDeath;

    private void Start()
    {
        CurrentHealth = maxHealth;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth, 0f);
    }

    /// <summary>Oyuncuya hasar verir.</summary>
    public void TakeDamage(float amount)
    {
        if (!IsAlive || amount <= 0f) return;

        float prev = CurrentHealth;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth, CurrentHealth - prev);

        if (CurrentHealth <= 0f)
            OnDeath?.Invoke();
    }

    /// <summary>Oyuncuyu iyileştirir.</summary>
    public void Heal(float amount)
    {
        if (!IsAlive || amount <= 0f) return;

        float prev = CurrentHealth;
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);

        if (CurrentHealth > prev)
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth, CurrentHealth - prev);
    }

    // ---- Editor Test Komutları ----
    [ContextMenu("Test: 25 Hasar Al")]
    private void TestDamage() => TakeDamage(25f);

    [ContextMenu("Test: 20 İyileş")]
    private void TestHeal() => Heal(20f);
}