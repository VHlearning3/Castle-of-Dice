using System;
using UnityEngine;
using CastleOfTheD20.UI;
using CastleOfTheD20.Combat;
using CastleOfTheD20.World;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Core
{
    /// <summary>
    /// Hero levels 1..5 from experience points (Vili, 2026-10-12; replaced the four milestones). XP comes from
    /// won fights (each encounter room once, <see cref="BattleWonFlag"/>), side quests, the hero's own quest, the
    /// Tower challenge and passed skill checks; <see cref="ExperienceTable"/> holds the amounts and the level
    /// totals 50 / 400 / 800 / 1300. Every source pays once (story flags), so the XP is saved with the adventure.
    /// A village fist fight, or a fight the hero sneaks past, gives nothing.
    /// </summary>
    public class PlayerProgressionManager : MonoBehaviour
    {
        #region Singleton

        public static PlayerProgressionManager Instance { get; private set; }

        #endregion

        #region Serialized Fields

        [Header("Progression Data Asset")]
        [Tooltip("Optional ScriptableObject asset holding hero progression.")]
        [SerializeField] private PlayerDataSO playerData;

        [Header("Current Milestone")]
        [Tooltip("Current milestone level (1..3).")]
        [Range(1, 5)]
        [SerializeField] private int currentLevel = 1;

        #endregion

        #region Public Properties

        /// <summary>Current hero milestone level (1, 2, or 3).</summary>
        public int CurrentLevel => currentLevel;

        /// <summary>Progression store shared across scenes (the assigned asset, or the session instance).</summary>
        public PlayerDataSO PlayerData => PlayerDataSO.Session;

        #endregion

        #region Events

        /// <summary>Fired when milestone level increases (oldLevel, newLevel).</summary>
        public static event Action<int, int> OnMilestoneReached;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                ManagerDuplicates.Discard(this);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (playerData != null)
            {
                PlayerDataSO.Session = playerData;
            }

            // The save is loaded only when the player picks Continue in the main menu (critical review A9),
            // so New Adventure never starts with the previous run's progress applied.
        }

        private void Start()
        {
            SubscribeToGameEvents();
            ApplyProgressionToCurrentPlayer();
        }

        private void OnDestroy()
        {
            UnsubscribeFromGameEvents();
        }

        #endregion

        #region Event Subscriptions

        private void SubscribeToGameEvents()
        {
            DungeonRoomController.OnRoomCleared += HandleRoomCleared;
            Economy.QuestManager.OnQuestCompleted += HandleQuestCompleted;
        }

        private void UnsubscribeFromGameEvents()
        {
            DungeonRoomController.OnRoomCleared -= HandleRoomCleared;
            Economy.QuestManager.OnQuestCompleted -= HandleQuestCompleted;
        }

        #endregion

        #region Experience

        /// <summary>Prefix of the story flags that record each battle won (one per encounter room).</summary>
        public const string BattleWonPrefix = "BattleWon:";

        /// <summary>Prefix of the story flags that record every other XP source already paid out.</summary>
        public const string XpFlagPrefix = "XP:";

        /// <summary>Fired when the hero earns XP: (amount, new total).</summary>
        public static event Action<int, int> OnExperienceGained;

        /// <summary>Experience points earned this adventure.</summary>
        public int Experience => PlayerData.Experience;

        /// <summary>
        /// Gives <paramref name="amount"/> XP and opens a level-up for every level total it passes. With a
        /// <paramref name="onceKey"/> the source pays only the first time. Returns false when nothing was given.
        /// </summary>
        public bool AwardExperience(int amount, string reason, string onceKey = null, bool showModal = true)
        {
            if (amount <= 0) return false;
            if (!string.IsNullOrEmpty(onceKey))
            {
                string flag = XpFlagPrefix + onceKey;
                if (StoryFlags.Has(flag)) return false;
                StoryFlags.Set(flag);
            }

            PlayerData.Experience += amount;
            Debug.Log($"[PlayerProgressionManager] +{amount} XP ({reason}); total {PlayerData.Experience}.");
            OnExperienceGained?.Invoke(amount, PlayerData.Experience);
            ShowExperienceGain(amount);
            ApplyLevelsFromExperience(reason, showModal);
            return true;
        }

        /// <summary>A passed investigation, lockpick or dialogue skill check: 10 XP, once per check.</summary>
        public static void AwardSkillCheck(string checkKey)
        {
            if (Instance == null || string.IsNullOrEmpty(checkKey)) return;
            Instance.AwardExperience(ExperienceTable.SkillCheckXP, "Skill check", "Skill:" + checkKey);
        }

        /// <summary>Levels the hero up to what the XP total reaches, one level-up window at a time.</summary>
        private void ApplyLevelsFromExperience(string reason, bool showModal)
        {
            int target = ExperienceTable.LevelForXp(PlayerData.Experience);
            while (currentLevel < target && currentLevel < PlayerUnit.MaxLevel)
            {
                AdvanceToMilestone(currentLevel + 1, reason, showModal);
            }
        }

        private static void ShowExperienceGain(int amount)
        {
            if (!Application.isPlaying) return;
            CombatUIController.Instance?.LogCombatMessage($"+{amount} XP");
            PlayerUnit hero = Party.Leader;
            if (hero != null && FloatingCombatText.Instance != null)
            {
                FloatingCombatText.Instance.ShowText(hero.transform.position + Vector3.up * 2.6f, $"+{amount} XP", new Color(0.55f, 0.85f, 1f));
            }
        }

        /// <summary>A finished side quest pays its XP once.</summary>
        public void HandleQuestCompleted(Economy.QuestSO quest, int goldAwarded)
        {
            if (quest == null) return;
            int xp = ExperienceTable.ForQuest(quest.QuestID);
            if (xp > 0) AwardExperience(xp, quest.QuestTitle + " completed", "Quest:" + quest.QuestID);
        }

        /// <summary>Battles won so far in this adventure (each encounter counts once).</summary>
        public static int BattlesWon
        {
            get
            {
                int count = 0;
                foreach (string flag in StoryFlags.All)
                {
                    if (flag.StartsWith(BattleWonPrefix, StringComparison.OrdinalIgnoreCase)) count++;
                }
                return count;
            }
        }

        /// <summary>The flag a won encounter leaves: its scene and object name, so every room counts once.</summary>
        public static string BattleWonFlag(DungeonRoomController room)
        {
            return BattleWonPrefix + room.gameObject.scene.name + "/" + room.name;
        }

        /// <summary>
        /// A cleared encounter room is a battle won: the first time, the hero gets the XP of the enemies that
        /// fought there (an enemy that surrenders counts as beaten).
        /// </summary>
        public void HandleRoomCleared(DungeonRoomController room)
        {
            if (room == null) return;
            string flag = BattleWonFlag(room);
            if (StoryFlags.Has(flag)) return;
            StoryFlags.Set(flag);

            AwardExperience(room.ExperienceReward, "Battle won");
        }

        /// <summary>
        /// One more level (up to 5), with the XP total raised to that level's (tests and debug starts).
        /// Level 4 brings the class's fifth ability.
        /// </summary>
        public void GrantBonusLevel(string reason, bool showModal = true)
        {
            if (currentLevel >= PlayerUnit.MaxLevel) return;
            PlayerData.Experience = Mathf.Max(PlayerData.Experience, ExperienceTable.XpForLevel(currentLevel + 1));
            AdvanceToMilestone(currentLevel + 1, reason, showModal);
        }

        /// <summary>
        /// Advances player to target milestone level, triggering the modal window.
        /// </summary>
        public void AdvanceToMilestone(int targetLevel, string reason = "", bool showModal = true)
        {
            if (targetLevel <= currentLevel)
            {
                Debug.Log($"[PlayerProgressionManager] Player already at level {currentLevel}, ignoring milestone {targetLevel}.");
                return;
            }

            int oldLevel = currentLevel;
            currentLevel = Mathf.Clamp(targetLevel, 1, PlayerUnit.MaxLevel);

            Debug.Log($"[PlayerProgressionManager] MILESTONE REACHED! Level {oldLevel} -> {currentLevel} ({reason}).");

            PlayerUnit player = Party.Leader;
            if (player != null)
            {
                player.Level = currentLevel;
            }

            PlayerData.CurrentLevel = currentLevel;

            OnMilestoneReached?.Invoke(oldLevel, currentLevel);

            if (!showModal)
            {
                PlayerData.SyncFromPlayer(player);
                return;
            }

            // Open Level-Up UI Modal
            if (LevelUpUIController.Instance != null)
            {
                LevelUpUIController.Instance.ShowLevelUpModal(currentLevel, player);
            }
            else
            {
                LevelUpUIController controller = FindAnyObjectByType<LevelUpUIController>(FindObjectsInactive.Include);
                if (controller != null)
                {
                    controller.ShowLevelUpModal(currentLevel, player);
                }
                else
                {
                    Debug.LogWarning("[PlayerProgressionManager] No LevelUpUIController found in scene to display modal.");
                }
            }
        }

        #endregion

        #region Save & Load

        /// <summary>
        /// Re-reads the level from the session store after the player took control of another hero (party switch).
        /// </summary>
        public void RefreshLevelFromSession()
        {
            currentLevel = PlayerData != null ? PlayerData.CurrentLevel : 1;
        }

        /// <summary>
        /// Loads the saved adventure into the session (Continue). Returns the save, or null when there is none.
        /// </summary>
        public PlayerSaveData LoadProgression()
        {
            PlayerUnit player = Party.Leader;
            PlayerSaveData save = SaveSystem.LoadGame(PlayerData, player);
            currentLevel = save != null ? save.currentLevel : PlayerData.CurrentLevel;
            return save;
        }

        /// <summary>
        /// Starts a fresh adventure: clears session progression and deletes the old save, so Continue can
        /// never bring the previous run back.
        /// </summary>
        public void ResetForNewGame()
        {
            CharacterClassSO keepClass = PlayerData.SelectedClass;
            PlayerData.ResetData();
            PlayerData.SelectedClass = keepClass;
            currentLevel = 1;
            PlayerDataSO.ClearCompanionData();

            SaveSystem.ClearSave();
            StoryFlags.Clear();

            if (Economy.InventoryManager.Instance != null)
            {
                Economy.InventoryManager.Instance.ResetToStartingValues();
            }

            if (Economy.QuestManager.Instance != null)
            {
                Economy.QuestManager.Instance.ResetAllQuests();
            }

            AdventureStats.Reset();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.RestoreCampaignProgress(null, null);
            }
        }

        public void ApplyProgressionToCurrentPlayer()
        {
            PlayerUnit player = Party.Leader;
            if (player != null)
            {
                PlayerData.ApplyToPlayer(player);
            }
        }

        #endregion
    }
}
