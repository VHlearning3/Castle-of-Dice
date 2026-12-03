using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The reset altar on the test scene's hub (2026-12-03): puts the seven newer heroes' quests back to the start
    /// (quest state, reward and XP flags, every station flag "Cleric…", "Ranger…" and skill-check XP keys "UQ:&lt;Class&gt;:")
    /// and takes the +1 weapon damage back from a hero who had been rewarded. Then reloads the scene so the stations
    /// rebuild their starting state.
    /// </summary>
    public class UniqueQuestsResetStation : Interactable
    {
        private static readonly List<string> buffer = new List<string>(64);

        protected override void Awake()
        {
            base.Awake();
            if (string.IsNullOrEmpty(promptMessage) || promptMessage == "Interact") promptMessage = "Reset the unique quests";
        }

        public override void Interact(PlayerUnit player)
        {
            int cleared = ResetAll();
            LockpickMinigameUI.ShowToast($"The seven unique quests are reset ({cleared} flags cleared).");
            ReloadScene();
        }

        /// <summary>The story-flag prefixes a class's quest uses.</summary>
        public static string[] FlagPrefixes(CharacterClassType cls)
        {
            return new[]
            {
                cls.ToString(),
                "UQ:" + cls + ":",
                PlayerProgressionManager.XpFlagPrefix + "Skill:UQ:" + cls + ":",
                PlayerProgressionManager.XpFlagPrefix + "UQ:" + cls + ":",
            };
        }

        /// <summary>Resets every newer hero's quest. Returns how many story flags were removed.</summary>
        public static int ResetAll()
        {
            int removed = 0;
            for (int i = 0; i < ClassQuests.Extended.Length; i++) removed += Reset(ClassQuests.Extended[i]);
            return removed;
        }

        /// <summary>Resets one quest. Returns how many story flags were removed.</summary>
        public static int Reset(ClassQuests.Definition def)
        {
            if (def == null) return 0;
            bool wasRewarded = ClassQuests.IsRewarded(def);
            int removed = 0;

            if (QuestManager.Instance != null) QuestManager.Instance.ResetQuest(def.QuestId);
            if (StoryFlags.Remove(def.RewardFlag)) removed++;
            if (StoryFlags.Remove(PlayerProgressionManager.XpFlagPrefix + "ClassQuest:" + def.QuestId)) removed++;

            string[] prefixes = FlagPrefixes(def.Class);
            buffer.Clear();
            foreach (string flag in StoryFlags.All)
            {
                for (int p = 0; p < prefixes.Length; p++)
                {
                    if (flag.StartsWith(prefixes[p], System.StringComparison.Ordinal))
                    {
                        buffer.Add(flag);
                        break;
                    }
                }
            }
            for (int i = 0; i < buffer.Count; i++)
            {
                if (StoryFlags.Remove(buffer[i])) removed++;
            }
            buffer.Clear();

            UnclaimChest(def.Class);

            // The reward was +1 weapon damage on the hero of the class: take it back
            if (wasRewarded)
            {
                PlayerUnit hero = Party.Find(def.Class);
                if (hero != null) hero.AddWeaponDamageBonus(-1);
                else Debug.LogWarning($"[UniqueQuestsResetStation] {def.Class} is not in the party; their +1 weapon damage stays.");
            }
            return removed;
        }

        private static readonly List<string> bossBuffer = new List<string>();
        private static readonly List<int> wingBuffer = new List<int>();
        private static readonly List<string> rewardBuffer = new List<string>();

        /// <summary>
        /// Forgets that the class's quest chest was looted (GameManager keeps taken chests by scene/name), so after the
        /// reload it is closed and can be earned again.
        /// </summary>
        private static void UnclaimChest(CharacterClassType cls)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            ClassQuestReward[] chests = FindObjectsByType<ClassQuestReward>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < chests.Length; i++)
            {
                if (chests[i].QuestClass != cls) continue;
                ChestRewardInteraction chest = chests[i].GetComponent<ChestRewardInteraction>();
                if (chest == null) continue;
                string key = GameManager.RewardKey(chest);
                if (!gm.IsRewardClaimed(key)) continue;
                gm.CaptureCampaignProgress(bossBuffer, wingBuffer, rewardBuffer);
                rewardBuffer.Remove(key);
                gm.RestoreCampaignProgress(bossBuffer, wingBuffer, rewardBuffer);
            }
            bossBuffer.Clear();
            wingBuffer.Clear();
            rewardBuffer.Clear();
        }

        private void ReloadScene()
        {
            string scene = gameObject.scene.name;
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadScene(scene, UniqueQuestsTestBootstrap.HubSpawnName);
            else SceneManager.LoadScene(scene);
        }
    }
}
