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
    [Min(0f)] public float staminaDrainRate = 12f;
    [Min(0f), Tooltip("Stamina restored per second while standing still.")]
    public float staminaRegenRate = 12f;
    [SerializeField, Min(0f)] private float walkingRegenRate = 8f;
    [SerializeField, Min(0f)] private float recoveryDelay = 1.25f;
    [SerializeField, Range(1, 100)] private int exhaustionRecoveryPercent = 20;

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

    private float recoveryRemaining;
    public bool IsExhausted { get; private set; }
    public bool CanSprint => !IsDead && !IsExhausted && currentStamina > 0;

    private void Awake()
    {
        maxStamina = Mathf.Max(1, maxStamina);
        currentStamina = Mathf.Clamp(currentStamina, 0, maxStamina);
        IsExhausted = currentStamina == 0;
    }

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

    public bool TrySpendStamina(int amount)
    {
        if (!isActiveAndEnabled || IsDead || IsExhausted || Time.timeScale <= 0f ||
            amount <= 0 || amount > currentStamina) return false;

        recoveryRemaining = recoveryDelay;
        SetStamina(currentStamina - amount);
        return true;
    }

    public void UpdateStamina(bool sprinting, bool moving, bool attacking, float seconds)
    {
        if (IsDead || seconds <= 0f || Time.timeScale <= 0f) return;

        if (sprinting && CanSprint && !attacking)
        {
            recoveryRemaining = recoveryDelay;
            staminaRemainder -= staminaDrainRate * (double)seconds;
        }
        else
        {
            // The delay starts at expenditure. Swing recovery and the delay can overlap.
            float waiting = Mathf.Min(seconds, recoveryRemaining);
            recoveryRemaining -= waiting;
            if (attacking || seconds <= waiting || (currentStamina >= maxStamina && staminaRemainder >= 0)) return;
            float rate = moving ? walkingRegenRate : staminaRegenRate;
            staminaRemainder += rate * HungerRecoveryFactor() * (double)(seconds - waiting);
        }

        int change = WholePoints(staminaRemainder);
        staminaRemainder -= change;
        SetStamina(currentStamina + change);
    }

    private float HungerRecoveryFactor()
    {
        float hunger = (float)currentHunger / Mathf.Max(1, maxHunger);
        if (hunger <= 0f) return 0.4f;
        if (hunger <= 0.25f) return 0.6f;
        if (hunger <= 0.5f) return 0.85f;
        return 1f;
    }

    private void SetStamina(int value)
    {
        int previous = currentStamina;
        currentStamina = Mathf.Clamp(value, 0, maxStamina);
        if (currentStamina == 0)
        {
            IsExhausted = true;
            if (previous > 0 || staminaRemainder < 0) staminaRemainder = 0;
        }
        else if (currentStamina * 100 >= maxStamina * exhaustionRecoveryPercent)
            IsExhausted = false;

        if (currentStamina == maxStamina && staminaRemainder > 0) staminaRemainder = 0;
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
