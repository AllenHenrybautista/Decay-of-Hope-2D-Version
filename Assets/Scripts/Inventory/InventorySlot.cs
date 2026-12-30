// A read-only snapshot. An empty slot is the default value (null item, zero quantity).
public readonly struct InventorySlot
{
    public SurvivalItemData Item { get; }
    public int Quantity { get; }
    public bool IsEmpty => Item == null;

    internal InventorySlot(SurvivalItemData item, int quantity)
    {
        Item = item;
        Quantity = quantity;
    }
}
