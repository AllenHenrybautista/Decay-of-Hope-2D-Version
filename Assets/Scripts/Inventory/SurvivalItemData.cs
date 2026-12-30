using UnityEngine;

[CreateAssetMenu(menuName = "Inventory/Survival Item", fileName = "SurvivalItem")]
public sealed class SurvivalItemData : ScriptableObject
{
    public enum ItemCategory { Food, Medical, CraftingMaterial, Utility, Quest, Sanity }

    [SerializeField] private string displayName;
    [SerializeField, TextArea] private string description;
    [SerializeField] private Sprite icon;
    [SerializeField] private ItemCategory category;
    [SerializeField, Min(1)] private int maxStack = 1;

    [SerializeField, Min(0)] private int restoreAmount;

    public int RestoreAmount => Mathf.Max(0, restoreAmount);
    public bool IsConsumable => RestoreAmount > 0 &&
        (category == ItemCategory.Medical || category == ItemCategory.Food);

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public string Description => description;
    public Sprite Icon => icon;
    public ItemCategory Category => category;
    public int MaxStack => Mathf.Max(1, maxStack);
}
