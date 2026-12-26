using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The inventory window (key I): every item the player carries with its icon and quantity, a description of the
/// selected one, and a button to drink potions. The items themselves are stored in PlayerInventory.
/// </summary>
public class InventoryPanel : MonoBehaviour
{
    [SerializeField] InventorySlot[] slots;
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text descriptionText;
    [SerializeField] Button useButton;
    [SerializeField] TMP_Text statusText;

    [Header("Item icons")]
    [SerializeField] Sprite healthPotionIcon;
    [SerializeField] Sprite manaPotionIcon;
    [SerializeField] Sprite crystalIcon;
    [SerializeField] Sprite goldIcon;

    class Item
    {
        public Sprite Icon;
        public string Name, Description;
        public int Quantity;
        /// <summary>Set for items that can be drunk.</summary>
        public PotionType? Potion;
    }

    readonly List<Item> items = new(); // items[i] is shown in slots[i]
    int selected;

    public bool IsOpen => gameObject.activeSelf;

    void Awake()
    {
        foreach (var slot in slots)
        {
            slot.Selected += s => Select(System.Array.IndexOf(slots, s));
            slot.Submitted += _ => OnUseClicked();
        }
    }

    public void Open()
    {
        gameObject.SetActive(true);
        selected = 0;
        Refresh();
        FocusSelectedSlot();
    }

    /// <summary>Drinks the selected potion. Also wired to the button.</summary>
    public void OnUseClicked()
    {
        if (selected >= items.Count || items[selected].Potion is not { } potion) return;
        PlayerController.Instance.Inventory.UsePotion(potion);
        Refresh();
        FocusSelectedSlot();
    }

    void Refresh()
    {
        CollectItems(PlayerController.Instance.Inventory);
        for (int i = 0; i < slots.Length; i++)
        {
            if (i < items.Count) slots[i].Show(items[i].Icon, items[i].Quantity);
            else slots[i].ShowEmpty();
        }
        Select(Mathf.Clamp(selected, 0, Mathf.Max(0, items.Count - 1)));
    }

    /// <summary>Only what the player actually has; a used-up item disappears from the bag.</summary>
    void CollectItems(PlayerInventory inventory)
    {
        items.Clear();
        Add(healthPotionIcon, "Potion Darah", $"Memulihkan {inventory.PotionAmount(PotionType.Health):0} HP.\nTombol cepat: 1",
            inventory.HealthPotions, PotionType.Health);
        Add(manaPotionIcon, "Potion Mana", $"Memulihkan {inventory.PotionAmount(PotionType.Mana):0} MP untuk skill panah.\nTombol cepat: 2",
            inventory.ManaPotions, PotionType.Mana);
        Add(crystalIcon, "Kristal", $"Kumpulkan {GameManager.Instance.RequiredCrystals} untuk menyalakan portal kuno di utara pulau.", inventory.Crystals);
        Add(goldIcon, "Emas", "Persembahkan di Kuil Peningkatan dekat pantai untuk menjadi lebih kuat.", inventory.Gold);

        void Add(Sprite icon, string name, string description, int quantity, PotionType? potion = null)
        {
            if (quantity > 0) items.Add(new Item { Icon = icon, Name = name, Description = description, Quantity = quantity, Potion = potion });
        }
    }

    void Select(int index)
    {
        selected = index;
        for (int i = 0; i < slots.Length; i++) slots[i].SetSelected(i == index && i < items.Count);

        var player = PlayerController.Instance;
        statusText.text = $"HP {Mathf.CeilToInt(player.Health.Current)}/{player.Health.Max:0}     MP {Mathf.FloorToInt(player.Mana.Current)}/{player.Mana.Max:0}";

        var item = index < items.Count ? items[index] : null;
        nameText.text = item != null ? item.Name : "Kosong";
        descriptionText.text = item != null ? item.Description : "Kamu belum membawa apa-apa.";
        useButton.gameObject.SetActive(item?.Potion != null);
        if (item?.Potion is not { } potion) return;

        bool full = player.Inventory.IsFull(potion);
        useButton.interactable = !full;
        if (full) descriptionText.text += potion == PotionType.Health
            ? "\n\n<color=#8FE388>Darahmu sudah penuh.</color>"
            : "\n\n<color=#8FE388>Manamu sudah penuh.</color>";
    }

    void FocusSelectedSlot()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(items.Count > 0 ? slots[selected].gameObject : null);
    }
}
