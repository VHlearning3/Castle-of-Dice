using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Sits on the chest at the end of a hero's own quest (the knight's crates, the mage's secret room, the
    /// rogue's strongbox, and the newer heroes' quests). Opening the chest gives that hero +1 weapon damage and
    /// 150 XP (ClassQuests). The chest waits for that hero: it stays shut (with a toast) when nobody of the quest's
    /// class is in the party, so the reward can't be lost to the wrong hero (2026-12-03).
    /// </summary>
    [RequireComponent(typeof(ChestRewardInteraction))]
    public class ClassQuestReward : MonoBehaviour
    {
        [Tooltip("Whose quest this chest ends.")]
        [SerializeField] private CharacterClassType questClass = CharacterClassType.Warrior;

        private ChestRewardInteraction chest;

        /// <summary>Whose quest this chest ends.</summary>
        public CharacterClassType QuestClass
        {
            get => questClass;
            set => questClass = value;
        }

        private void Awake()
        {
            chest = GetComponent<ChestRewardInteraction>();
            if (chest != null)
            {
                chest.OnInteracted += HandleOpened;
                chest.OpenGuard = Refusal;
            }
        }

        private void OnDestroy()
        {
            if (chest != null)
            {
                chest.OnInteracted -= HandleOpened;
                if (chest.OpenGuard == Refusal) chest.OpenGuard = null;
            }
        }

        /// <summary>Why <paramref name="player"/>'s party can't open the chest yet, or null.</summary>
        public string Refusal(PlayerUnit player)
        {
            ClassQuests.Definition def = ClassQuests.For(questClass);
            if (def == null || ClassQuests.IsRewarded(def)) return null;
            return ClassQuestActor.Find(player, questClass) != null ? null : RefusalMessage(questClass);
        }

        /// <summary>"This is the cleric's to claim."</summary>
        public static string RefusalMessage(CharacterClassType cls)
        {
            return "A seal holds the lid fast.\nThis is the " + cls.ToString().ToLowerInvariant() + "'s to claim.";
        }

        private void HandleOpened(PlayerUnit hero)
        {
            PlayerUnit recipient = ClassQuestActor.Find(hero, questClass);
            if (ClassQuests.GrantReward(ClassQuests.For(questClass), recipient))
            {
                string who = recipient != hero && recipient != null ? recipient.UnitName + "'s weapon" : "Weapon";
                UI.LockpickMinigameUI.ShowToast(who + " upgraded: +1 damage!");
                Audio.SFXManager.Instance?.PlaySFX(Audio.SFXClipType.CriticalSuccess, transform.position);
            }
        }
    }
}
