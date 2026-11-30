using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.Economy
{
    /// <summary>
    /// Persistent singleton managing the player's wealth, scrap metal reserves, and item inventory.
    /// Handles item acquisition, consumable usage, and equipment upgrade application.
    /// </summary>
    public class InventoryManager : MonoBehaviour
    {
        #region Singleton

        private static InventoryManager instance;

        public static InventoryManager Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<InventoryManager>();
                    if (instance == null)
                    {
                        GameObject go = new GameObject("InventoryManager");
                        instance = go.AddComponent<InventoryManager>();
                        Debug.Log("[InventoryManager] Auto-created InventoryManager GameObject in scene.");
                    }
                }
                return instance;
            }
            private set => instance = value;
        }

        #endregion

        #region Serialized Fields

        [Header("Starting Economy")]
        [Tooltip("Gold in the player's pouch. A new adventure starts with StartingGold, whatever the scene stored.")]
        [SerializeField] private int currentGold = StartingGold;

        [Tooltip("Initial quantity of raw scrap metal/ore collected from castle ruins.")]
        [SerializeField] private int scrapMetalCount = 5;

        [Tooltip("Initial count of Rune of Reroll scrolls / stones owned by the player.")]
        [SerializeField] private int rerollScrollCount = 1;

        [Header("Persistence")]
        [Tooltip("If true, retains instance across Unity scene transitions.")]
        [SerializeField] private bool persistAcrossScenes = true;

        [Tooltip("Every ItemSO the player can own, used to resolve saved item IDs (filled by ZoneSceneBuilder).")]
        [SerializeField] private List<ItemSO> itemCatalog = new List<ItemSO>();

        #endregion

        #region Private State

        private readonly Dictionary<ItemSO, int> items = new Dictionary<ItemSO, int>();

        #endregion

        #region Save Support

        /// <summary>
        /// Writes the owned items as parallel ID/count lists for the save file.
        /// </summary>
        public void CaptureItems(List<string> itemIds, List<int> itemCounts)
        {
            itemIds.Clear();
            itemCounts.Clear();
            foreach (KeyValuePair<ItemSO, int> entry in items)
            {
                if (entry.Key == null || entry.Value <= 0 || string.IsNullOrEmpty(entry.Key.ItemID)) continue;
                itemIds.Add(entry.Key.ItemID);
                itemCounts.Add(entry.Value);
            }
        }

        /// <summary>
        /// Replaces the owned items with the saved ID/count lists. Unknown IDs are skipped with a warning.
        /// </summary>
        public void RestoreItems(IReadOnlyList<string> itemIds, IReadOnlyList<int> itemCounts)
        {
            items.Clear();
            if (itemIds != null && itemCounts != null)
            {
                int count = Mathf.Min(itemIds.Count, itemCounts.Count);
                for (int i = 0; i < count; i++)
                {
                    ItemSO item = FindItemByID(itemIds[i]);
                    if (item == null)
                    {
                        Debug.LogWarning($"[InventoryManager] Saved item '{itemIds[i]}' is not in the item catalog and was skipped.");
                        continue;
                    }
                    if (itemCounts[i] <= 0) continue;

                    if (ShopManager.IsUpgrade(item))
                    {
                        // Older saves kept a quest's Sharpened Blade in the bag, where it could never be used:
                        // apply it now instead (audit 2026-10-06)
                        ShopManager.ApplyUpgrade(item, Party.Leader, Mathf.Max(1, item.StatBonusValue) * itemCounts[i]);
                        continue;
                    }

                    items[item] = itemCounts[i];
                }
            }

            OnInventoryChanged?.Invoke();
        }

        /// <summary>
        /// Resolves an item by its ItemID from the serialized catalog.
        /// </summary>
        public ItemSO FindItemByID(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;

            for (int i = 0; i < itemCatalog.Count; i++)
            {
                ItemSO candidate = itemCatalog[i];
                if (candidate != null && string.Equals(candidate.ItemID, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }

            // Items added after the scenes' catalogs were made (Pip's scrolls) live in Resources/Items
            if (s_resourceItems == null)
            {
                s_resourceItems = Resources.LoadAll<ItemSO>("Items");
            }
            for (int i = 0; i < s_resourceItems.Length; i++)
            {
                ItemSO candidate = s_resourceItems[i];
                if (candidate != null && string.Equals(candidate.ItemID, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }
            return null;
        }

        private static ItemSO[] s_resourceItems;

        #endregion

        #region Public Properties

        /// <summary>Current available gold coins.</summary>
        public int CurrentGold => currentGold;

        /// <summary>Current quantity of scrap metal pieces.</summary>
        public int ScrapMetalCount => scrapMetalCount;

        /// <summary>Current count of Rune of Reroll scrolls.</summary>
        public int RerollScrollCount => rerollScrollCount;

        /// <summary>Whether the player currently possesses at least one reroll scroll.</summary>
        public bool HasRerollScroll => rerollScrollCount > 0;

        /// <summary>Read-only dictionary of current inventory items and quantities.</summary>
        public IReadOnlyDictionary<ItemSO, int> Items => items;

        #endregion

        #region Events

        /// <summary>Fired when gold balance changes: (newGoldAmount).</summary>
        public static event Action<int> OnGoldChanged;

        /// <summary>Fired when scrap metal count changes: (newScrapCount).</summary>
        public static event Action<int> OnScrapMetalChanged;

        /// <summary>Fired when reroll scroll count changes: (newRerollCount).</summary>
        public static event Action<int> OnRerollScrollsChanged;

        /// <summary>Fired when items are added, removed, or consumed.</summary>
        public static event Action OnInventoryChanged;

        #endregion

        /// <summary>Gold a new adventure starts with (Vili 2026-10-08: 50, was 100). Scenes still store 100, so Awake applies it.</summary>
        public const int StartingGold = 50;

        // Serialized starting purse, captured in Awake for New Adventure resets
        private int startingGold;
        private int startingScrap;
        private int startingRerollScrolls;

        #region Unity Lifecycle

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                ManagerDuplicates.Discard(this);
                return;
            }

            instance = this;
            currentGold = StartingGold;
            startingGold = currentGold;
            startingScrap = scrapMetalCount;
            startingRerollScrolls = rerollScrollCount;

            if (persistAcrossScenes)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        #endregion

        #region Gold & Scrap Operations

        /// <summary>
        /// Adds gold coins to the player's total.
        /// </summary>
        public void AddGold(int amount)
        {
            if (amount <= 0) return;

            currentGold += amount;
            Debug.Log($"[InventoryManager] Gained {amount} Gold. Total Gold: {currentGold}");
            OnGoldChanged?.Invoke(currentGold);
        }

        /// <summary>
        /// Attempts to deduct gold coins from the player's total.
        /// Returns true if successful, false if insufficient funds.
        /// </summary>
        public bool RemoveGold(int amount)
        {
            if (amount <= 0) return true;

            if (currentGold >= amount)
            {
                currentGold -= amount;
                Debug.Log($"[InventoryManager] Spent {amount} Gold. Remaining Gold: {currentGold}");
                OnGoldChanged?.Invoke(currentGold);
                return true;
            }

            Debug.Log($"[InventoryManager] Insufficient Gold! Required: {amount}, Current: {currentGold}");
            return false;
        }

        /// <summary>
        /// Adds scrap metal pieces to the inventory.
        /// </summary>
        public void AddScrapMetal(int amount)
        {
            if (amount <= 0) return;

            scrapMetalCount += amount;
            Debug.Log($"[InventoryManager] Gained {amount} Scrap Metal. Total: {scrapMetalCount}");
            OnScrapMetalChanged?.Invoke(scrapMetalCount);
        }

        /// <summary>
        /// Attempts to deduct scrap metal pieces from the inventory.
        /// </summary>
        public bool RemoveScrapMetal(int amount)
        {
            if (amount <= 0) return true;

            if (scrapMetalCount >= amount)
            {
                scrapMetalCount -= amount;
                Debug.Log($"[InventoryManager] Deducted {amount} Scrap Metal. Remaining: {scrapMetalCount}");
                OnScrapMetalChanged?.Invoke(scrapMetalCount);
                return true;
            }

            return false;
        }

        #endregion

        #region Reroll Scroll Operations

        /// <summary>
        /// Sets currencies to absolute values when a save is loaded. Unlike AddGold/AddScrapMetal this
        /// can also lower the totals (e.g. a save with less gold than the starting purse).
        /// </summary>
        public void RestoreFromSave(int gold, int scrapMetal, int rerollScrolls)
        {
            currentGold = Mathf.Max(0, gold);
            scrapMetalCount = Mathf.Max(0, scrapMetal);
            rerollScrollCount = Mathf.Max(0, rerollScrolls);

            OnGoldChanged?.Invoke(currentGold);
            OnScrapMetalChanged?.Invoke(scrapMetalCount);
            OnRerollScrollsChanged?.Invoke(rerollScrollCount);
            OnInventoryChanged?.Invoke();
        }

        /// <summary>
        /// Resets currencies and items to the values this manager started with (New Adventure).
        /// </summary>
        public void ResetToStartingValues()
        {
            items.Clear();
            RestoreFromSave(startingGold, startingScrap, startingRerollScrolls);
            // BG3 rests (2026-11-30): a new adventure carries enough food for two long rests
            World.PartyRest.GiveStartingRations(this);
        }

        /// <summary>
        /// Adds Rune of Reroll scrolls to the player's inventory.
        /// </summary>
        public void AddRerollScroll(int amount = 1)
        {
            if (amount <= 0) return;

            rerollScrollCount += amount;
            Debug.Log($"[InventoryManager] Gained {amount} Reroll Scroll(s). Total: {rerollScrollCount}");
            OnRerollScrollsChanged?.Invoke(rerollScrollCount);
            OnInventoryChanged?.Invoke();
        }

        /// <summary>
        /// Consumes one Rune of Reroll scroll if available. Returns true on success.
        /// </summary>
        public bool ConsumeRerollScroll()
        {
            if (rerollScrollCount > 0)
            {
                rerollScrollCount--;
                Debug.Log($"[InventoryManager] Consumed 1 Reroll Scroll. Remaining: {rerollScrollCount}");
                OnRerollScrollsChanged?.Invoke(rerollScrollCount);
                OnInventoryChanged?.Invoke();
                return true;
            }

            Debug.Log("[InventoryManager] Cannot consume Reroll Scroll: Count is zero.");
            return false;
        }

        #endregion

        #region Item Management

        /// <summary>
        /// Adds an item to the inventory.
        /// </summary>
        public void AddItem(ItemSO item, int quantity = 1)
        {
            if (item == null || quantity <= 0) return;

            if (item.ItemType == ItemType.ScrapMetal)
            {
                AddScrapMetal(quantity);
                return;
            }

            if (!string.IsNullOrEmpty(item.ItemID) && (item.ItemID.IndexOf("reroll", StringComparison.OrdinalIgnoreCase) >= 0 || item.ItemName.IndexOf("reroll", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                AddRerollScroll(quantity);
                return;
            }

            if (items.ContainsKey(item))
            {
                items[item] += quantity;
            }
            else
            {
                items[item] = quantity;
            }

            Debug.Log($"[InventoryManager] Added {quantity}x {item.ItemName} to inventory. Total: {items[item]}");
            OnInventoryChanged?.Invoke();
        }

        /// <summary>
        /// Removes an item quantity from the inventory.
        /// </summary>
        public bool RemoveItem(ItemSO item, int quantity = 1)
        {
            if (item == null || quantity <= 0) return false;

            if (item.ItemType == ItemType.ScrapMetal)
            {
                return RemoveScrapMetal(quantity);
            }

            if (!string.IsNullOrEmpty(item.ItemID) && (item.ItemID.IndexOf("reroll", StringComparison.OrdinalIgnoreCase) >= 0 || item.ItemName.IndexOf("reroll", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                if (rerollScrollCount >= quantity)
                {
                    for (int i = 0; i < quantity; i++) ConsumeRerollScroll();
                    return true;
                }
                return false;
            }

            if (items.TryGetValue(item, out int currentCount) && currentCount >= quantity)
            {
                items[item] -= quantity;
                if (items[item] <= 0)
                {
                    items.Remove(item);
                }

                Debug.Log($"[InventoryManager] Removed {quantity}x {item.ItemName} from inventory.");
                OnInventoryChanged?.Invoke();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Checks whether the player possesses at least the specified quantity of an item.
        /// </summary>
        public bool HasItem(ItemSO item, int quantity = 1)
        {
            if (item == null) return false;

            if (item.ItemType == ItemType.ScrapMetal)
            {
                return scrapMetalCount >= quantity;
            }

            if (!string.IsNullOrEmpty(item.ItemID) && (item.ItemID.IndexOf("reroll", StringComparison.OrdinalIgnoreCase) >= 0 || item.ItemName.IndexOf("reroll", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return rerollScrollCount >= quantity;
            }

            return items.TryGetValue(item, out int count) && count >= quantity;
        }

        /// <summary>
        /// Returns the owned quantity of a given item.
        /// </summary>
        public int GetItemCount(ItemSO item)
        {
            if (item == null) return 0;

            if (item.ItemType == ItemType.ScrapMetal)
            {
                return scrapMetalCount;
            }

            if (!string.IsNullOrEmpty(item.ItemID) && (item.ItemID.IndexOf("reroll", StringComparison.OrdinalIgnoreCase) >= 0 || item.ItemName.IndexOf("reroll", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return rerollScrollCount;
            }

            return items.TryGetValue(item, out int count) ? count : 0;
        }

        /// <summary>
        /// Uses up one Poison Vial, if owned, to coat the hero's weapon: the first hit of this fight
        /// deals the vial's bonus damage. Does nothing when the blade is already coated.
        /// </summary>
        public bool TryCoatWithPoisonVial(PlayerUnit player)
        {
            if (player == null || player.PoisonCoatingBonus > 0) return false;

            ItemSO vial = FindItemByID(ShopManager.POISON_VIAL_ID);
            if (vial == null || !HasItem(vial, 1)) return false;

            RemoveItem(vial, 1);
            player.ApplyPoisonCoating(vial.StatBonusValue);
            Debug.Log($"[InventoryManager] {player.UnitName} coats their weapon with poison (+{vial.StatBonusValue} DMG on the first hit).");
            return true;
        }

        /// <summary>
        /// Uses an item from the inventory onto a target hero.
        /// Consumes potions to heal, applies permanent weapon/armor upgrades, and removes consumed item.
        /// </summary>
        public bool UseItem(ItemSO item, PlayerUnit target)
        {
            if (item == null || !HasItem(item, 1))
            {
                Debug.LogWarning("[InventoryManager] Cannot use item: Item not available in inventory.");
                return false;
            }

            if (target == null)
            {
                target = Party.Leader;
            }

            if (target == null)
            {
                Debug.LogWarning("[InventoryManager] Cannot use item: No valid PlayerUnit target.");
                return false;
            }

            bool effectApplied = false;

            // A Poison Vial coats the weapon instead of healing
            if (string.Equals(item.ItemID, ShopManager.POISON_VIAL_ID, StringComparison.OrdinalIgnoreCase))
            {
                return TryCoatWithPoisonVial(target);
            }

            switch (item.ItemType)
            {
                case ItemType.Consumable:
                    // Standard potion: heals fixed amount or percentage of max HP
                    int healAmount = item.StatBonusValue > 1 ? item.StatBonusValue : Mathf.RoundToInt(target.MaxHP * 0.50f);
                    target.Heal(healAmount);
                    effectApplied = true;
                    break;

                case ItemType.WeaponUpgrade:
                    target.AddWeaponDamageBonus(item.StatBonusValue);
                    effectApplied = true;
                    break;

                case ItemType.ArmorUpgrade:
                    target.AddArmorClassBonus(item.StatBonusValue);
                    effectApplied = true;
                    break;

                case ItemType.QuestItem:
                case ItemType.ScrapMetal:
                default:
                    Debug.Log($"[InventoryManager] Item {item.ItemName} cannot be directly consumed.");
                    return false;
            }

            if (effectApplied)
            {
                if (item.IsConsumable)
                {
                    RemoveItem(item, 1);
                }
                return true;
            }

            return false;
        }

        #endregion
    }
}
