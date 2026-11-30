using System;
using System.Collections.Generic;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Economy
{
    /// <summary>The four equipment slots every hero has (Vili, 2026-11-30).</summary>
    public enum EquipSlot
    {
        Weapon,
        Armor,
        Ring,
        Special
    }

    /// <summary>
    /// Each hero's equipment, BG3 style (Vili, 2026-11-30): Weapon, Armor, Ring and a Special item slot.
    /// - Weapon and Armor are the hero's own class gear (Roland's greatsword, Kestrel's longbow...) carrying
    ///   Baldur's +DMG / +AC upgrades; they are always worn and cannot be swapped yet.
    /// - Ring holds a ring from the bag (Queen Isolde's signet ring).
    /// - Special holds one worn magic item (Oathkeeper Shield, Shadow Cloak, Boots of Striding), and it works for
    ///   that hero only.
    /// The bag is shared; which hero wears what is kept as story flags "Equip:&lt;item&gt;:&lt;class&gt;", so it is saved
    /// with the adventure without a new save version. An item from an older save that was simply "worn" (no
    /// wearer recorded) counts as worn by the hero you control until it is equipped on someone.
    /// </summary>
    public static class Equipment
    {
        public const string SignetRingId = "item_signet_ring";

        /// <summary>Items that go in the Ring slot.</summary>
        public static readonly string[] RingIds = { SignetRingId };

        /// <summary>Fired when an item is equipped or taken off: (item id).</summary>
        public static event Action<string> OnChanged;

        private static readonly CharacterClassType[] AllClasses = (CharacterClassType[])Enum.GetValues(typeof(CharacterClassType));
        private static readonly Dictionary<string, string[]> FlagCache = new Dictionary<string, string[]>();

        /// <summary>The slot an item goes in, or false when it cannot be equipped.</summary>
        public static bool TryGetSlot(string itemId, out EquipSlot slot)
        {
            slot = EquipSlot.Special;
            if (string.IsNullOrEmpty(itemId)) return false;
            if (MagicItems.IsMagicItem(itemId)) { slot = EquipSlot.Special; return true; }
            if (Array.IndexOf(RingIds, itemId) >= 0) { slot = EquipSlot.Ring; return true; }
            return false;
        }

        /// <summary>Whether the item can go in a slot.</summary>
        public static bool IsEquippable(string itemId) => TryGetSlot(itemId, out _);

        /// <summary>Story flag that records <paramref name="classType"/> wearing <paramref name="itemId"/> (no garbage).</summary>
        public static string Flag(string itemId, CharacterClassType classType)
        {
            if (!FlagCache.TryGetValue(itemId, out string[] flags))
            {
                flags = new string[AllClasses.Length];
                for (int i = 0; i < AllClasses.Length; i++) flags[i] = "Equip:" + itemId + ":" + AllClasses[i];
                FlagCache[itemId] = flags;
            }
            return flags[Array.IndexOf(AllClasses, classType)];
        }

        private static bool Owns(string itemId)
        {
            if (MagicItems.IsMagicItem(itemId)) return MagicItems.Owns(itemId); // cached lookup (read every frame)
            InventoryManager inventory = InventoryManager.Instance;
            if (inventory == null) return false;
            var item = inventory.FindItemByID(itemId);
            return item != null && inventory.HasItem(item, 1);
        }

        private static bool TryGetRecordedWearer(string itemId, out CharacterClassType wearer)
        {
            for (int i = 0; i < AllClasses.Length; i++)
            {
                if (StoryFlags.Has(Flag(itemId, AllClasses[i])))
                {
                    wearer = AllClasses[i];
                    return true;
                }
            }
            wearer = CharacterClassType.Warrior;
            return false;
        }

        /// <summary>
        /// Who wears the item: the hero recorded for it, or (an item from an older save that is worn but has no
        /// wearer) the hero you control. False when it is in the bag, not worn, or not owned.
        /// </summary>
        public static bool TryGetWearer(string itemId, out CharacterClassType wearer)
        {
            wearer = CharacterClassType.Warrior;
            if (!IsEquippable(itemId) || !Owns(itemId)) return false;
            if (TryGetRecordedWearer(itemId, out wearer)) return true;
            if (StoryFlags.Has(MagicItems.TakenOffFlag(itemId))) return false;
            // Rings were never "worn" before 2026-11-30: a ring with no wearer stays in the bag
            if (!MagicItems.IsMagicItem(itemId)) return false;
            PlayerUnit leader = Party.Leader;
            if (leader == null || leader.CharacterClass == null) return false;
            wearer = leader.CharacterClass.ClassType;
            return true;
        }

        /// <summary>Whether anyone wears the item.</summary>
        public static bool IsWorn(string itemId) => TryGetWearer(itemId, out _);

        /// <summary>Whether <paramref name="hero"/> wears the item.</summary>
        public static bool IsWornBy(string itemId, PlayerUnit hero)
        {
            if (hero == null || hero.CharacterClass == null) return false;
            return TryGetWearer(itemId, out CharacterClassType wearer) && wearer == hero.CharacterClass.ClassType;
        }

        /// <summary>The item in <paramref name="classType"/>'s Ring or Special slot, or null.</summary>
        public static string ItemIn(CharacterClassType classType, EquipSlot slot)
        {
            string[] ids = slot == EquipSlot.Ring ? RingIds : slot == EquipSlot.Special ? MagicItems.AllIds : null;
            if (ids == null) return null;
            for (int i = 0; i < ids.Length; i++)
            {
                if (TryGetWearer(ids[i], out CharacterClassType wearer) && wearer == classType) return ids[i];
            }
            return null;
        }

        /// <summary>
        /// Puts the item on <paramref name="classType"/>: off whoever wore it, and whatever that hero had in the same
        /// slot goes back to the bag. Returns false when the item cannot be equipped or is not in the bag.
        /// </summary>
        public static bool Equip(string itemId, CharacterClassType classType)
        {
            if (!TryGetSlot(itemId, out EquipSlot slot) || !Owns(itemId)) return false;
            string previous = ItemIn(classType, slot);
            if (previous == itemId && TryGetRecordedWearer(itemId, out CharacterClassType recorded) && recorded == classType) return true;
            if (previous != null && previous != itemId) Unequip(previous);

            ClearRecorded(itemId);
            StoryFlags.Remove(MagicItems.TakenOffFlag(itemId));
            StoryFlags.Set(Flag(itemId, classType));
            OnChanged?.Invoke(itemId);
            MagicItems.RaiseWornChanged(itemId);
            return true;
        }

        /// <summary>Takes the item off (it stays in the bag).</summary>
        public static void Unequip(string itemId)
        {
            bool was = IsWorn(itemId);
            ClearRecorded(itemId);
            StoryFlags.Set(MagicItems.TakenOffFlag(itemId));
            if (was) OnChanged?.Invoke(itemId);
            MagicItems.RaiseWornChanged(itemId);
        }

        private static void ClearRecorded(string itemId)
        {
            for (int i = 0; i < AllClasses.Length; i++) StoryFlags.Remove(Flag(itemId, AllClasses[i]));
        }

        /// <summary>
        /// A newly found item: on the hero you control if their slot is free, otherwise on the first companion with
        /// that slot free, otherwise it waits in the bag. Returns who got it (false: in the bag).
        /// </summary>
        public static bool EquipFound(string itemId, out CharacterClassType wearer)
        {
            wearer = CharacterClassType.Warrior;
            if (!TryGetSlot(itemId, out EquipSlot slot)) return false;
            // Off everyone first, so the item never counts as filling the slot it is looking for
            ClearRecorded(itemId);
            StoryFlags.Set(MagicItems.TakenOffFlag(itemId));
            var candidates = new List<PlayerUnit>(Party.MaxSize);
            PlayerUnit leader = Party.Leader;
            if (leader != null) candidates.Add(leader);
            IReadOnlyList<PlayerUnit> members = Party.Members;
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] != null && members[i] != leader) candidates.Add(members[i]);
            }
            for (int i = 0; i < candidates.Count; i++)
            {
                PlayerUnit hero = candidates[i];
                if (hero.CharacterClass == null) continue;
                CharacterClassType type = hero.CharacterClass.ClassType;
                if (ItemIn(type, slot) != null) continue;
                Equip(itemId, type);
                wearer = type;
                return true;
            }
            // Nobody free: keep it in the bag, off
            ClearRecorded(itemId);
            StoryFlags.Set(MagicItems.TakenOffFlag(itemId));
            OnChanged?.Invoke(itemId);
            MagicItems.RaiseWornChanged(itemId);
            return false;
        }

        /// <summary>The class gear shown in the Weapon slot.</summary>
        public static string WeaponName(CharacterClassType classType)
        {
            switch (classType)
            {
                case CharacterClassType.Warrior: return "Greatsword";
                case CharacterClassType.Mage: return "Star-Eye Staff";
                case CharacterClassType.Rogue: return "Twin Daggers";
                case CharacterClassType.Pirate: return "Blunderbuss";
                case CharacterClassType.Cleric: return "Mace of Dawn";
                case CharacterClassType.Ranger: return "Longbow";
                case CharacterClassType.Barbarian: return "Greataxe";
                case CharacterClassType.Bard: return "Rapier";
                case CharacterClassType.Druid: return "Thornwood Staff";
                case CharacterClassType.Warlock: return "Arcane Tome";
                default: return "Weapon";
            }
        }

        /// <summary>The class gear shown in the Armor slot.</summary>
        public static string ArmorName(CharacterClassType classType)
        {
            switch (classType)
            {
                case CharacterClassType.Warrior: return "Plate Armour";
                case CharacterClassType.Cleric: return "Chain Mail";
                case CharacterClassType.Barbarian: return "Hide Armour";
                case CharacterClassType.Mage:
                case CharacterClassType.Warlock: return "Robes";
                case CharacterClassType.Druid: return "Leaf Robes";
                case CharacterClassType.Pirate: return "Captain's Coat";
                default: return "Leather Armour";
            }
        }
    }
}
