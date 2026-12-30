using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class SurvivalInventoryUI : MonoBehaviour
{
    [System.Serializable]
    private class SlotView
    {
        public Button button;
        public Image icon;
        public TMP_Text quantity;
    }

    [SerializeField] private SurvivalInventory inventory;
    [SerializeField] private GameObject panel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private SlotView[] slots;
    [SerializeField] private TMP_Text itemName;
    [SerializeField] private TMP_Text description;

    [SerializeField] private TMP_Text quickLabel;
    private SurvivalItemData quickItem;
    private int quickIndex = -1;

    public GameManager Session { get; set; }
    private PlayerInput player;
    private PlayerStats stats;
    private InputActionMap suspendedMap;
    private int selected;
    private bool open;
    private bool previousCursor;
    private CursorLockMode previousLock;
    private float previousScale;

    private bool OtherMenu => pausePanel.activeInHierarchy || shopPanel.activeInHierarchy;

    private void Awake()
    {
        player = inventory.GetComponent<PlayerInput>();
        stats = inventory.GetComponent<PlayerStats>();
        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            slots[i].button.onClick.AddListener(() => SelectSlot(index));
        }
    }

    private void OnEnable()
    {
        inventory.Changed += InventoryChanged;
        InventoryChanged();
    }

    private void InventoryChanged()
    {
        if (open) Refresh();
        UpdateQuickSlot();
    }

    private void UpdateQuickSlot()
    {
        if (!quickLabel) return;
        if (quickIndex < 0 || inventory[quickIndex].Item != quickItem)
        {
            quickIndex = -1;
            for (int i = 0; i < inventory.Capacity; i++)
            {
                var item = inventory[i].Item;
                if (!item || !item.IsConsumable || (quickItem && item != quickItem)) continue;
                quickIndex = i;
                quickItem = item;
                break;
            }
        }
        quickLabel.text = quickIndex < 0 ? "Q\n-" :
            "Q\n" + ShortLabel(quickItem.DisplayName) + " x" + inventory[quickIndex].Quantity;
    }

    // SettingsManager processes P in Update. Give its pause panel priority.
    private void LateUpdate()
    {
        if (quickLabel)
        {
            var quickSlot = quickLabel.transform.parent.gameObject;
            bool visible = (!Session || Session.Playing) && !open && !OtherMenu && !stats.IsDead;
            if (quickSlot.activeSelf != visible) quickSlot.SetActive(visible);
        }
        if (OtherMenu || stats.IsDead || (Session && !Session.Playing && Session.State != GameManager.Mode.Inventory))
        {
            if (open) Close();
            return;
        }

        if (open && UnityEngine.EventSystems.EventSystem.current)
        {
            var focus = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
            if (focus && focus != slots[selected].button.gameObject)
                for (int i = 0; i < slots.Length; i++)
                    if (focus == slots[i].button.gameObject) { SelectSlot(i); break; }
        }

        var keys = Keyboard.current;
        if (keys == null || keys.pKey.wasPressedThisFrame) return;
        if (keys.iKey.wasPressedThisFrame)
        {
            if (open) Close();
            else if (Time.timeScale > 0) Open();
        }
        else if (open && keys.escapeKey.wasPressedThisFrame) Close();
        else if (open && keys.eKey.wasPressedThisFrame) inventory.TryUseAt(selected);
        else if (!open && keys.qKey.wasPressedThisFrame && Time.timeScale > 0 &&
                 player.inputIsActive && quickIndex >= 0)
            inventory.TryUseAt(quickIndex);
    }

    private void Open()
    {
        if (Session && !Session.Enter(GameManager.Mode.Inventory)) return;
        open = true;
        if (!Session)
        {
            previousScale = Time.timeScale;
            previousCursor = Cursor.visible;
            previousLock = Cursor.lockState;
            var map = player.currentActionMap;
            if (map != null && map.enabled)
            {
                suspendedMap = map;
                map.Disable();
            }
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        panel.SetActive(true);
        Refresh();
        slots[selected].button.Select();
    }

    private void Close()
    {
        open = false;
        panel.SetActive(false);
        if (Session)
        {
            Session.Leave(GameManager.Mode.Inventory);
            return;
        }
        if (suspendedMap != null && player && player.isActiveAndEnabled &&
            player.currentActionMap == suspendedMap) suspendedMap.Enable();
        suspendedMap = null;
        if (OtherMenu) return;
        Time.timeScale = previousScale;
        Cursor.lockState = previousLock;
        Cursor.visible = previousCursor;
    }

    private void OnDisable()
    {
        if (inventory) inventory.Changed -= InventoryChanged;
        if (open) Close();
    }

    private void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = inventory[i];
            var view = slots[i];
            var icon = slot.IsEmpty ? null : slot.Item.Icon;
            view.icon.sprite = icon;
            view.icon.enabled = icon != null;
            view.quantity.text = slot.IsEmpty ? "" :
                (icon ? "" : ShortLabel(slot.Item.DisplayName) + "\n") + "x" + slot.Quantity;
        }
        SelectSlot(selected);
    }

    private static string ShortLabel(string name)
    {
        int space = name.IndexOf(' ');
        if (space > 0 && space <= 4) return name.Substring(0, space);
        return name.Length <= 4 ? name : name.Substring(0, 3);
    }

    private void SelectSlot(int index)
    {
        selected = index;
        var slot = inventory[index];
        itemName.text = slot.IsEmpty ? "Empty slot" : slot.Item.DisplayName;
        description.text = slot.IsEmpty ? "" :
            string.IsNullOrWhiteSpace(slot.Item.Description)
                ? slot.Item.Category + "   " + slot.Quantity + " / " + slot.Item.MaxStack
                : slot.Item.Description;
        if (slot.IsEmpty || !slot.Item.IsConsumable) return;
        quickIndex = index;
        quickItem = slot.Item;
        UpdateQuickSlot();
        bool medical = slot.Item.Category == SurvivalItemData.ItemCategory.Medical;
        bool full = medical ? stats.currentHealth >= stats.maxHealth : stats.currentHunger >= stats.maxHunger;
        description.text += "\n" + (full ? (medical ? "Health full" : "Hunger full") :
            "E  Use +" + slot.Item.RestoreAmount + (medical ? " HP" : " hunger")) + "    Q  Quick slot";
    }
}
