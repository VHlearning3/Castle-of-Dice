using System;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Economy
{
    /// <summary>
    /// The three worn magic items (Vili, 2026-10-06). Each works while it is in the bag and worn; the bag (I)
    /// can take it off and put it back on. Taking one off is a saved story flag, so a new item is worn at once.
    /// - Oathkeeper Shield (Castle Courtyard, after the Cursed Commander): +1 AC and +1 to every saving throw.
    /// - Shadow Cloak (the mage's secret room in the Library): Advantage on Stealth, and no one notices the
    ///   wearer, so encounters never start, except the Gargoyle King's.
    /// - Boots of Striding (Treasure Tower): +1 movement.
    /// Since 2026-11-30 each item sits in one hero's Special slot (<see cref="Equipment"/>) and works for that hero:
    /// AC, saves and movement for the wearer; the cloak's Stealth and "unseen" when the hero you control wears it.
    /// </summary>
    public static class MagicItems
    {
        public const string OathkeeperShieldId = "wondrous_oathkeeper_shield";
        public const string ShadowCloakId = "wondrous_shadow_cloak";
        public const string BootsOfStridingId = "wondrous_boots_striding";

        /// <summary>Every worn magic item, in the order the character sheet lists them.</summary>
        public static readonly string[] AllIds = { OathkeeperShieldId, ShadowCloakId, BootsOfStridingId };

        // Story flags set while an item is taken off (precomputed: read every frame by the HUD)
        private const string ShieldOffFlag = "MagicItemOff:" + OathkeeperShieldId;
        private const string CloakOffFlag = "MagicItemOff:" + ShadowCloakId;
        private const string BootsOffFlag = "MagicItemOff:" + BootsOfStridingId;

        /// <summary>Fired when an item is put on or taken off: (item id).</summary>
        public static event Action<string> OnWornChanged;

        /// <summary>Story flag that records an item as taken off.</summary>
        public static string TakenOffFlag(string itemId)
        {
            if (itemId == OathkeeperShieldId) return ShieldOffFlag;
            if (itemId == ShadowCloakId) return CloakOffFlag;
            if (itemId == BootsOfStridingId) return BootsOffFlag;
            return "MagicItemOff:" + itemId;
        }

        /// <summary>Whether <paramref name="itemId"/> is one of the worn magic items.</summary>
        public static bool IsMagicItem(string itemId)
        {
            return itemId == OathkeeperShieldId || itemId == ShadowCloakId || itemId == BootsOfStridingId;
        }

        // The item assets, looked up once per inventory (the HUD reads AC and movement every frame)
        private static InventoryManager cachedFor;
        private static ItemSO shieldItem;
        private static ItemSO cloakItem;
        private static ItemSO bootsItem;

        private static ItemSO Lookup(InventoryManager inventory, string itemId)
        {
            if (cachedFor != inventory)
            {
                cachedFor = inventory;
                shieldItem = inventory.FindItemByID(OathkeeperShieldId);
                cloakItem = inventory.FindItemByID(ShadowCloakId);
                bootsItem = inventory.FindItemByID(BootsOfStridingId);
            }
            if (itemId == OathkeeperShieldId) return shieldItem;
            if (itemId == ShadowCloakId) return cloakItem;
            if (itemId == BootsOfStridingId) return bootsItem;
            return inventory.FindItemByID(itemId);
        }

        /// <summary>Whether the bag holds the item.</summary>
        public static bool Owns(string itemId)
        {
            InventoryManager inventory = InventoryManager.Instance;
            if (inventory == null) return false;
            ItemSO item = Lookup(inventory, itemId);
            return item != null && inventory.HasItem(item, 1);
        }

        /// <summary>Whether the item is in the bag and worn by someone.</summary>
        public static bool IsWorn(string itemId) => Equipment.IsWorn(itemId);

        /// <summary>Whether <paramref name="hero"/> wears the item.</summary>
        public static bool IsWornBy(string itemId, PlayerUnit hero) => Equipment.IsWornBy(itemId, hero);

        /// <summary>
        /// Puts the item on (the hero you control, or the first hero with the Special slot free) or takes it off.
        /// </summary>
        public static void SetWorn(string itemId, bool worn)
        {
            bool before = IsWorn(itemId);
            if (worn)
            {
                PlayerUnit leader = Party.Leader;
                if (leader != null && leader.CharacterClass != null) Equipment.Equip(itemId, leader.CharacterClass.ClassType);
                else StoryFlags.Remove(TakenOffFlag(itemId));
            }
            else
            {
                Equipment.Unequip(itemId);
            }
            // Equipment raises the event itself; only the no-hero path needs it here
            if (before != IsWorn(itemId) && Party.Leader == null) OnWornChanged?.Invoke(itemId);
        }

        /// <summary>Lets <see cref="Equipment"/> tell the heroes their gear changed.</summary>
        internal static void RaiseWornChanged(string itemId) => OnWornChanged?.Invoke(itemId);

        /// <summary>Toggles the item and returns whether it is now worn.</summary>
        public static bool ToggleWorn(string itemId)
        {
            bool wear = !IsWorn(itemId);
            SetWorn(itemId, wear);
            return wear;
        }

        /// <summary>AC from the Oathkeeper Shield, for its wearer.</summary>
        public static int ArmorBonusFor(PlayerUnit hero) => IsWornBy(OathkeeperShieldId, hero) ? 1 : 0;

        /// <summary>Bonus to every saving throw from the Oathkeeper Shield, for its wearer.</summary>
        public static int SavingThrowBonusFor(PlayerUnit hero) => IsWornBy(OathkeeperShieldId, hero) ? 1 : 0;

        /// <summary>Movement from the Boots of Striding, for its wearer.</summary>
        public static int MovementBonusFor(PlayerUnit hero) => IsWornBy(BootsOfStridingId, hero) ? 1 : 0;

        /// <summary>The hero you control's AC from the shield (HUD badges).</summary>
        public static int ArmorBonus => ArmorBonusFor(Party.Leader);

        /// <summary>The hero you control's save bonus from the shield.</summary>
        public static int SavingThrowBonus => SavingThrowBonusFor(Party.Leader);

        /// <summary>The hero you control's movement from the boots.</summary>
        public static int MovementBonus => MovementBonusFor(Party.Leader);

        /// <summary>The Shadow Cloak's Advantage on Stealth checks (the hero you control wears it).</summary>
        public static bool HasStealthAdvantage => IsWornBy(ShadowCloakId, Party.Leader);

        /// <summary>While the hero you control wears the Shadow Cloak no one notices them except the Gargoyle King.</summary>
        public static bool IsUnseen => IsWornBy(ShadowCloakId, Party.Leader);

        /// <summary>What the item does, for the bag and the character sheet.</summary>
        public static string EffectText(string itemId)
        {
            switch (itemId)
            {
                case OathkeeperShieldId: return "+1 AC, +1 to saving throws";
                case ShadowCloakId: return "Advantage on Stealth; unseen by everyone but the Gargoyle King";
                case BootsOfStridingId: return "+1 movement";
                default: return string.Empty;
            }
        }
    }
}
