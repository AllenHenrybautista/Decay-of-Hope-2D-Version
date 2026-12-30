using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class HealthBar : MonoBehaviour
{
    [SerializeField] private Image _healthBarForegroundImage;
    [SerializeField] private Image _staminaBarForeGroundImage;
    [SerializeField] private RectTransform _healthBarTransform;
    
    private Sprite normalStaminaSprite;
    private Color normalStaminaColor;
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
            normalStaminaSprite = _staminaBarForeGroundImage.sprite;
            normalStaminaColor = _staminaBarForeGroundImage.color;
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
            float fraction = (float)playerStats.currentStamina / playerStats.maxStamina;
            bool warning = playerStats.IsExhausted || fraction <= 0.25f;
            // The two fills use pre-colored sprites of the same size.
            _staminaBarForeGroundImage.sprite = warning ? _healthBarForegroundImage.sprite : normalStaminaSprite;
            _staminaBarForeGroundImage.color = playerStats.IsExhausted
                ? new Color(1f, 0.28f, 0.28f, normalStaminaColor.a)
                : warning ? new Color(1f, 0.85f, 0.12f, normalStaminaColor.a) : normalStaminaColor;
            _staminaBarForeGroundImage.fillAmount = fraction;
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
