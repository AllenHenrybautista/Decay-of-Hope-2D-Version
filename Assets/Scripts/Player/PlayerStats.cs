using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PlayerStats : MonoBehaviour
{
    [Header("Health Stats")]
    public int maxHealth = 100;
    public int currentHealth = 100;

    [Header("Stamina Stats")]
    public int maxStamina = 100;
    public int currentStamina = 100;
    public float staminaDrainRate = 10f;
    public float staminaRegenRate = 5f;

    [Header("Hunger Stats")]
    public int maxHunger = 100;
    public int currentHunger = 100;
    public float hungerDrainRate = 0.5f;

    // Unity Events to notify changes
    public UnityEvent OnHealthChanged = new UnityEvent();
    public UnityEvent OnStaminaChanged = new UnityEvent();
    public UnityEvent OnHungerChanged = new UnityEvent();

    private double staminaRemainder;
    private double hungerRemainder;
    private double starvationSeconds;

    public bool CanSprint => !IsDead && currentStamina > 0;

    public bool IsDead => currentHealth <= 0;

    private void Update()
    {
        if (IsDead) return;

        DrainHunger(Time.deltaTime);
    }

    public void TakeDamage(int damage)
    {
        if (IsDead || damage <= 0) return;

        currentHealth = Mathf.Max(0, currentHealth - damage);
        if (IsDead) Die();
        OnHealthChanged.Invoke();
    }

    public bool TryHeal(int amount)
    {
        if (IsDead || amount <= 0 || currentHealth >= maxHealth) return false;

        currentHealth += Mathf.Min(amount, maxHealth - currentHealth);
        OnHealthChanged.Invoke();
        return true;
    }

    private void Die()
    {
        if (TryGetComponent(out PlayerControls controls))
        {
            controls.enabled = false;
            PlayerControls.Movement = Vector2.zero;
        }
        if (TryGetComponent(out PlayerCombat combat)) combat.enabled = false;
        if (TryGetComponent(out Rigidbody2D body))
        {
            body.velocity = Vector2.zero;
            body.simulated = false;
        }
        Debug.Log("Player died");
    }

    public void UpdateStamina(bool sprinting, float seconds)
    {
        if (IsDead || seconds <= 0) return;

        // Keep fractional changes across frames and sprint/walk transitions.
        staminaRemainder += (sprinting ? -staminaDrainRate : staminaRegenRate) * (double)seconds;
        int previous = currentStamina;
        // Avoid delaying a whole point by one frame due to float delta-time error.
        int change = WholePoints(staminaRemainder);
        staminaRemainder -= change;
        currentStamina = Mathf.Clamp(currentStamina + change, 0, maxStamina);
        if ((currentStamina == 0 && staminaRemainder < 0) ||
            (currentStamina == maxStamina && staminaRemainder > 0))
            staminaRemainder = 0;

        if (currentStamina != previous) OnStaminaChanged.Invoke();
    }

    private static int WholePoints(double value)
    {
        const double tolerance = 0.00001;
        return (int)(value < 0 ? value - tolerance : value + tolerance);
    }

    private void DrainHunger(float seconds)
    {
        if (currentHunger > 0)
        {
            starvationSeconds = 0;
            if (hungerDrainRate <= 0) return;

            hungerRemainder += hungerDrainRate * (double)seconds;
            int lost = Mathf.Min(currentHunger, WholePoints(hungerRemainder));
            if (lost == 0) return;

            hungerRemainder -= lost;
            currentHunger -= lost;
            OnHungerChanged.Invoke();
            if (currentHunger > 0) return;

            // Only count the part of this frame spent at zero hunger.
            starvationSeconds = hungerRemainder / hungerDrainRate;
            hungerRemainder = 0;
        }
        else
        {
            starvationSeconds += seconds;
        }

        int damage = WholePoints(starvationSeconds);
        if (damage == 0) return;
        starvationSeconds -= damage;
        TakeDamage(damage);
    }

    public void RegenerateHunger(int amount)
    {
        if (IsDead || amount <= 0 || currentHunger >= maxHunger) return;

        currentHunger += Mathf.Min(amount, maxHunger - currentHunger);
        starvationSeconds = 0;
        if (currentHunger == maxHunger) hungerRemainder = 0;
        OnHungerChanged.Invoke();
    }
}