using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class HealthBar : MonoBehaviour
{
    [SerializeField] private Image _healthBarForegroundImage;
    [SerializeField] private Image _staminaBarForeGroundImage;
    [SerializeField] private RectTransform _healthBarTransform;
    
    private int previousHealth;
    private Coroutine shake;
    private Vector2 restingPosition;
    private PlayerStats playerStats;

    private void Start()
    {
       SetupHealthbar();
    }

    private void SetupHealthbar()
    {
        playerStats = FindAnyObjectByType<PlayerStats>();
        if (playerStats != null)
        {
            previousHealth = playerStats.currentHealth;
            playerStats.OnHealthChanged.AddListener(UpdateHealthBar);
            playerStats.OnStaminaChanged.AddListener(UpdateStaminaBar);
            UpdateHealthBar();
            UpdateStaminaBar();
        }
        else
        {
            Debug.LogError("PlayerStats not found! Check if the script is attached.");
        }
    }

    public void UpdateHealthBar()
    {
        if (playerStats != null)
        {
            int health = playerStats.currentHealth;
            _healthBarForegroundImage.fillAmount = (float)health / Mathf.Max(1, playerStats.maxHealth);
            if (health < previousHealth && isActiveAndEnabled)
            {
                if (shake != null) StopCoroutine(shake);
                else restingPosition = _healthBarTransform.anchoredPosition;
                shake = StartCoroutine(ShakeHealthBar());
            }
            previousHealth = health;
        }
        else
        {
            Debug.LogError("PlayerStats reference is missing! Health bar won't update.");
        }
    }

    public void UpdateStaminaBar()
    {
        if (playerStats != null)
        {
            float normalizedStamina = (float)playerStats.currentStamina / playerStats.maxStamina;
            _staminaBarForeGroundImage.fillAmount = normalizedStamina;
            Debug.Log("Stamina bar adjusting: " + normalizedStamina);
        }
        else
        {
            Debug.LogError("PlayerStats reference is missing! Stamina bar won't update.");
        }
    }

    private IEnumerator ShakeHealthBar()
    {
        Vector2 originalPos = restingPosition;
        float duration = 0.2f;
        float magnitude = 5f; 

        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            _healthBarTransform.anchoredPosition = originalPos + Random.insideUnitCircle * magnitude;
            yield return null;
        }

        _healthBarTransform.anchoredPosition = originalPos;
        shake = null;
    }

    private void OnDisable()
    {
        if (shake == null) return;
        StopCoroutine(shake);
        _healthBarTransform.anchoredPosition = restingPosition;
        shake = null;
    }

    private void OnDestroy()
    {
        if (playerStats == null) return;
        playerStats.OnHealthChanged.RemoveListener(UpdateHealthBar);
        playerStats.OnStaminaChanged.RemoveListener(UpdateStaminaBar);
    }
}
