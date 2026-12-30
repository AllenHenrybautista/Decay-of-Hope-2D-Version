using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SurvivalInventory : MonoBehaviour
{
    private readonly InventorySlot[] slots = new InventorySlot[12];

    public int Capacity => slots.Length;
    public InventorySlot this[int index] => slots[index];
    public event Action Changed;

    // Match the item asset itself. Two assets can have the same display name.
    public bool CanAdd(SurvivalItemData item, int quantity = 1)
    {
        if (item == null || quantity <= 0) return false;

        foreach (var slot in slots)
        {
            if (slot.IsEmpty) quantity -= item.MaxStack;
            else if (slot.Item == item) quantity -= Mathf.Max(0, item.MaxStack - slot.Quantity);
            if (quantity <= 0) return true;
        }
        return false;
    }

    public bool TryAdd(SurvivalItemData item, int quantity = 1)
    {
        // Reject the entire pickup if it cannot fit. Never discard existing supplies.
        if (usingItem || !CanAdd(item, quantity)) return false;

        for (int i = 0; i < slots.Length && quantity > 0; i++)
        {
            var slot = slots[i];
            if (slot.Item != item || slot.Quantity >= item.MaxStack) continue;
            int add = Mathf.Min(quantity, item.MaxStack - slot.Quantity);
            slots[i] = new InventorySlot(item, slot.Quantity + add);
            quantity -= add;
        }
        for (int i = 0; i < slots.Length && quantity > 0; i++)
        {
            if (!slots[i].IsEmpty) continue;
            int add = Mathf.Min(quantity, item.MaxStack);
            slots[i] = new InventorySlot(item, add);
            quantity -= add;
        }

        Changed?.Invoke();
        return true;
    }

    private bool usingItem;

    public bool TryUseAt(int index)
    {
        if (usingItem || index < 0 || index >= slots.Length || !isActiveAndEnabled) return false;
        var item = slots[index].Item;
        if (!item || !item.IsConsumable || !TryGetComponent(out PlayerStats stats) ||
            !stats.isActiveAndEnabled || stats.IsDead) return false;

        // Stat changes raise synchronous events. Block reentrant inventory edits.
        usingItem = true;
        try
        {
            if (item.Category == SurvivalItemData.ItemCategory.Medical)
            {
                if (!stats.TryHeal(item.RestoreAmount)) return false;
            }
            else
            {
                if (stats.currentHunger >= stats.maxHunger) return false;
                stats.RegenerateHunger(item.RestoreAmount);
            }
        }
        finally
        {
            usingItem = false;
        }
        return TryRemoveAt(index);
    }

    public bool TryRemoveAt(int index, int quantity = 1)
    {
        if (usingItem || index < 0 || index >= slots.Length || quantity <= 0) return false;
        var slot = slots[index];
        if (slot.IsEmpty || quantity > slot.Quantity) return false;

        int remaining = slot.Quantity - quantity;
        slots[index] = remaining == 0 ? default : new InventorySlot(slot.Item, remaining);
        Changed?.Invoke();
        return true;
    }
}
