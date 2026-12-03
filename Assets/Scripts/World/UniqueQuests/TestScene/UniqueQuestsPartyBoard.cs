using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The party board on the test scene's hub (2026-12-03): pick which hero leads (each newer hero's quest is
    /// offered only to the leading hero of that class). A hero already in the party takes control as with F1-F3;
    /// anyone else becomes the leader with the previous leader and one more hero as companions.
    /// </summary>
    public class UniqueQuestsPartyBoard : Interactable
    {
        /// <summary>Order the board lists the heroes in: the seven newer heroes, then the original three.</summary>
        public static readonly CharacterClassType[] BoardOrder =
        {
            CharacterClassType.Cleric, CharacterClassType.Ranger, CharacterClassType.Barbarian, CharacterClassType.Bard,
            CharacterClassType.Druid, CharacterClassType.Warlock, CharacterClassType.Pirate,
            CharacterClassType.Warrior, CharacterClassType.Mage, CharacterClassType.Rogue
        };

        protected override void Awake()
        {
            base.Awake();
            if (string.IsNullOrEmpty(promptMessage) || promptMessage == "Interact") promptMessage = "Choose who leads";
        }

        public override void Interact(PlayerUnit player)
        {
            UniqueQuestsPartyPanel.Open(cls => MakeLeader(cls));
        }

        /// <summary>The hero's display name ("Sister Maren"), or the class name.</summary>
        public static string HeroName(CharacterClassType cls)
        {
            CharacterClassSO so = HeroRosterSO.Find(cls);
            return so != null && !string.IsNullOrEmpty(so.CharacterName) ? so.CharacterName : cls.ToString();
        }

        /// <summary>
        /// Puts <paramref name="cls"/> in control. Returns false (with a toast) when it cannot happen now.
        /// </summary>
        public static bool MakeLeader(CharacterClassType cls)
        {
            PlayerUnit leader = Party.Leader;
            if (leader == null || leader.CharacterClass == null)
            {
                LockpickMinigameUI.ShowToast("No hero to hand the lead from.");
                return false;
            }
            CharacterClassType current = leader.CharacterClass.ClassType;
            if (current == cls)
            {
                LockpickMinigameUI.ShowToast(HeroName(cls) + " already leads.");
                return true;
            }

            // Already travelling with us: the normal party switch keeps everyone's own progress
            PlayerUnit companion = PartySpawner.Instance != null ? PartySpawner.Instance.FindCompanion(cls) : null;
            if (companion != null && companion.gameObject.activeInHierarchy)
            {
                return PartySwitch.SwitchTo(cls, true);
            }

            CharacterClassSO newClass = HeroRosterSO.Find(cls);
            if (newClass == null)
            {
                LockpickMinigameUI.ShowToast("That hero is not in the roster.");
                return false;
            }

            // The old leader stays on as a companion with their own progress, plus one more of the current party
            var companions = new List<CharacterClassType> { current };
            CharacterClassType[] members = PartySwitch.CurrentMembers();
            for (int i = 0; i < members.Length && companions.Count < PartySpawner.PartySize - 1; i++)
            {
                if (members[i] != cls && members[i] != current) companions.Add(members[i]);
            }
            PlayerDataSO.CompanionData(current).SyncFromPlayer(leader);
            PartySpawner.SetChosenCrew(cls, companions);

            leader.SetCharacterClass(newClass);
            if (PlayerProgressionManager.Instance != null) PlayerProgressionManager.Instance.RefreshLevelFromSession();
            if (CombatUIController.Instance != null) CombatUIController.Instance.RefreshAbilityBar();
            if (PartySpawner.Instance != null) PartySpawner.Instance.Reconcile();

            Debug.Log($"[UniqueQuestsPartyBoard] {current} -> {cls} leads.");
            LockpickMinigameUI.ShowToast("You now lead as " + newClass.CharacterName + ".");
            return true;
        }
    }
}
