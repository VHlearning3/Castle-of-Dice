using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Resting, Baldur's Gate 3 style (Vili, 2026-11-30). Two short rests between long rests, each giving every
    /// hero back half their health (a downed hero gets up). A long rest at camp costs 40 camp supplies (four Camp
    /// Rations) and restores everyone fully, gets the downed up, resets the short rests and wakes the villagers
    /// knocked out in brawls. The dead stay dead: a Scroll of Revivify or the shrine's offering brings them back.
    /// Shrines no longer heal; they save, carry the party between each other and take the offering.
    /// </summary>
    public static class PartyRest
    {
        /// <summary>Short rests between two long rests.</summary>
        public const int MaxShortRests = 2;

        /// <summary>Share of Max HP a short rest gives back.</summary>
        public const float ShortRestHealShare = 0.5f;

        /// <summary>Camp supplies a long rest uses up.</summary>
        public const int LongRestSupplyCost = 40;

        /// <summary>Camp supplies one ration is worth (its item's bonus value overrides this).</summary>
        public const int SuppliesPerRation = 10;

        /// <summary>Item id of the Camp Rations.</summary>
        public const string RationsId = "camp_rations";

        /// <summary>Item id of the Scroll of Revivify.</summary>
        public const string RevivifyId = "scroll_revivify";

        /// <summary>Gold the shrine's offering takes to bring a dead hero back (BG3's Withers).</summary>
        public const int OfferingGold = 200;

        /// <summary>Camp Rations a new adventure starts with (two long rests).</summary>
        public const int StartingRations = 8;

        private const string ShortRestFlagPrefix = "Rest:ShortRestUsed";

        /// <summary>Raised after a short rest.</summary>
        public static event Action OnShortRest;

        /// <summary>Raised after a long rest.</summary>
        public static event Action OnLongRest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnShortRest = null;
            OnLongRest = null;
        }

        private static readonly List<PlayerUnit> heroBuffer = new List<PlayerUnit>(6);

        /// <summary>Short rests left before the next long rest.</summary>
        public static int ShortRestsLeft
        {
            get
            {
                int used = 0;
                for (int i = 1; i <= MaxShortRests; i++)
                {
                    if (StoryFlags.Has(ShortRestFlagPrefix + i)) used++;
                }
                return Mathf.Max(0, MaxShortRests - used);
            }
        }

        /// <summary>Camp supplies the party carries (rations times their worth).</summary>
        public static int CampSupplies
        {
            get
            {
                ItemSO rations = FindItem(RationsId);
                InventoryManager inventory = InventoryManager.Instance;
                if (rations == null || inventory == null) return 0;
                return inventory.GetItemCount(rations) * RationWorth(rations);
            }
        }

        private static int RationWorth(ItemSO rations)
        {
            return rations != null && rations.StatBonusValue > 0 ? rations.StatBonusValue : SuppliesPerRation;
        }

        /// <summary>Whether the party has the supplies for a long rest.</summary>
        public static bool HasSuppliesForLongRest => CampSupplies >= LongRestSupplyCost;

        /// <summary>
        /// Whether the party can rest now: exploring, out of a fight, not travelling, not in a conversation.
        /// <paramref name="reason"/> says why not.
        /// </summary>
        public static bool CanRestNow(out string reason)
        {
            reason = null;
            if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) { reason = "You cannot rest during a fight."; return false; }
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode == GamePlayMode.Combat) { reason = "You cannot rest during a fight."; return false; }
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) { reason = "Not while travelling."; return false; }
            if (Party.Leader == null) { reason = "No hero to rest."; return false; }
            return true;
        }

        /// <summary>
        /// A short rest: every hero who is not dead gets back half their Max HP, and a downed hero gets up.
        /// Returns false (and says why) when no short rest is left or the party cannot rest now.
        /// </summary>
        public static bool ShortRest(out string message)
        {
            if (!CanRestNow(out message)) return false;
            int left = ShortRestsLeft;
            if (left <= 0)
            {
                message = "No short rests left. Take a long rest at camp.";
                return false;
            }

            Party.GetRegistered(heroBuffer);
            for (int i = 0; i < heroBuffer.Count; i++)
            {
                PlayerUnit hero = heroBuffer[i];
                if (hero == null || hero.IsDead) continue;
                int heal = Mathf.CeilToInt(hero.MaxHP * ShortRestHealShare);
                if (hero.IsDowned) hero.GetUpFromDowned(heal);
                else hero.Heal(heal);
            }

            StoryFlags.Set(ShortRestFlagPrefix + (MaxShortRests - left + 1));
            message = $"The party takes a short rest. ({ShortRestsLeft} short rest{(ShortRestsLeft == 1 ? "" : "s")} left)";
            OnShortRest?.Invoke();
            return true;
        }

        /// <summary>
        /// A long rest at camp: uses up 40 camp supplies (none when <paramref name="free"/>), restores every hero who
        /// is not dead to full health, gets the downed up, clears lingering effects, gives the short rests back, wakes
        /// the villagers knocked out in brawls and writes the automatic save.
        /// </summary>
        public static bool LongRest(out string message, bool free = false)
        {
            if (!CanRestNow(out message)) return false;
            if (!free)
            {
                if (!HasSuppliesForLongRest)
                {
                    message = $"Not enough camp supplies ({CampSupplies}/{LongRestSupplyCost}). Buy Camp Rations from a merchant.";
                    return false;
                }
                ItemSO rations = FindItem(RationsId);
                int needed = Mathf.CeilToInt(LongRestSupplyCost / (float)RationWorth(rations));
                InventoryManager.Instance.RemoveItem(rations, needed);
            }

            Party.GetRegistered(heroBuffer);
            for (int i = 0; i < heroBuffer.Count; i++)
            {
                PlayerUnit hero = heroBuffer[i];
                if (hero == null || hero.IsDead) continue;
                if (hero.IsDowned) hero.GetUpFromDowned(hero.MaxHP);
                else hero.SetCurrentHP(hero.MaxHP);
                hero.StatusEffects?.ClearAllEffects();
                hero.ResetCooldowns();
                hero.ResetForNewFight();
            }

            for (int i = 1; i <= MaxShortRests; i++) StoryFlags.Remove(ShortRestFlagPrefix + i);
            NpcBrawlerUnit.WakeAllKnockedOut();

            bool anyDead = Party.AnyDead();
            message = anyDead
                ? "The party rests through the night. The fallen do not wake: a Scroll of Revivify or a shrine's offering can bring them back."
                : "The party rests through the night and wakes refreshed.";
            OnLongRest?.Invoke();
            if (Application.isPlaying) SaveSystem.Autosave("long rest");
            return true;
        }

        /// <summary>The first hero of the party who is dead for good, or null.</summary>
        public static PlayerUnit FirstDead()
        {
            Party.GetRegistered(heroBuffer);
            for (int i = 0; i < heroBuffer.Count; i++)
            {
                if (heroBuffer[i] != null && heroBuffer[i].IsDead) return heroBuffer[i];
            }
            return null;
        }

        /// <summary>Scrolls of Revivify the party carries.</summary>
        public static int RevivifyScrolls
        {
            get
            {
                ItemSO scroll = FindItem(RevivifyId);
                InventoryManager inventory = InventoryManager.Instance;
                return scroll != null && inventory != null ? inventory.GetItemCount(scroll) : 0;
            }
        }

        /// <summary>Reads a Scroll of Revivify over <paramref name="dead"/>: they come back with 1 HP.</summary>
        public static bool ReadRevivify(PlayerUnit dead, out string message)
        {
            message = null;
            if (dead == null || !dead.IsDead) { message = "Nobody needs reviving."; return false; }
            ItemSO scroll = FindItem(RevivifyId);
            InventoryManager inventory = InventoryManager.Instance;
            if (scroll == null || inventory == null || !inventory.RemoveItem(scroll, 1)) { message = "You have no Scroll of Revivify."; return false; }
            dead.ReviveFromDeath(PlayerUnit.HelpUpHP);
            PlaceBesideLeader(dead);
            message = dead.UnitName + " gasps back to life.";
            return true;
        }

        /// <summary>The shrine's offering: 200 gold brings <paramref name="dead"/> back at full health.</summary>
        public static bool MakeOffering(PlayerUnit dead, out string message)
        {
            message = null;
            if (dead == null || !dead.IsDead) { message = "Nobody needs reviving."; return false; }
            InventoryManager inventory = InventoryManager.Instance;
            if (inventory == null || !inventory.RemoveGold(OfferingGold)) { message = $"The offering needs {OfferingGold} gold."; return false; }
            dead.ReviveFromDeath(dead.MaxHP);
            PlaceBesideLeader(dead);
            message = "The runestone flares. " + dead.UnitName + " stands among you again.";
            return true;
        }

        private static void PlaceBesideLeader(PlayerUnit hero)
        {
            PlayerUnit leader = Party.Leader;
            if (hero == null || leader == null || hero == leader) return;
            CompanionFollower follower = hero.GetComponent<CompanionFollower>();
            if (follower != null) follower.PlaceBeside(leader);
        }

        /// <summary>
        /// A new adventure's camp supplies: <see cref="StartingRations"/> Camp Rations. Called by the inventory reset.
        /// </summary>
        public static void GiveStartingRations(InventoryManager inventory)
        {
            if (inventory == null) return;
            ItemSO rations = inventory.FindItemByID(RationsId);
            if (rations != null) inventory.AddItem(rations, StartingRations);
        }

        private static ItemSO FindItem(string id)
        {
            InventoryManager inventory = InventoryManager.Instance;
            return inventory != null ? inventory.FindItemByID(id) : null;
        }
    }
}
