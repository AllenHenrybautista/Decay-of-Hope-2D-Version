using UnityEngine;

public class HealthPickup : MonoBehaviour
{
    public int healthAmount = 20;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isActiveAndEnabled || !other.TryGetComponent(out PlayerStats player)) return;
        if (!player.TryHeal(healthAmount)) return;

        enabled = false;
        Destroy(gameObject);
    }
}