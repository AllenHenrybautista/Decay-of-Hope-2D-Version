using UnityEngine;

[DisallowMultipleComponent]
public sealed class WorldPickup : MonoBehaviour
{
    [SerializeField] private SurvivalItemData item;
    [SerializeField, Min(1)] private int quantity = 1;

    public event System.Action Collected;

    public SurvivalItemData Item => item;
    public int Quantity => quantity;

    public void Initialize(SurvivalItemData data, int amount)
    {
        item = data;
        quantity = amount;
    }

    public bool TryCollect(SurvivalInventory inventory)
    {
        if (!isActiveAndEnabled || !inventory) return false;

        // Reserve this pickup before inventory listeners run.
        enabled = false;
        if (!inventory.TryAdd(item, quantity))
        {
            enabled = true;
            return false;
        }

        gameObject.SetActive(false);
        Destroy(gameObject);
        Collected?.Invoke();
        return true;
    }
}
