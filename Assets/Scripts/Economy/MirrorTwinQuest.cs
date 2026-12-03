using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Economy
{
    /// <summary>
    /// The secret boss quest (Vili, 2026-10-08). The blonde elf in the village tavern warns of her evil twin on top
    /// of the magic tower; that line is the only hint. Nothing shows in the quest tracker or journal until the twin
    /// who steps out of the Tower's great mirror is beaten. She leaves her Black Trident behind, and the quest
    /// appears: take the trident back to the elf. Handing it over plays the secret ending ("You cleansed the
    /// tower"), which also wins the game, so the Gargoyle King need not be fought.
    /// </summary>
    public static class MirrorTwinQuest
    {
        public const string QuestId = "secret_mirror_twin";
        public const string Title = "The Twin in the Mirror";

        /// <summary>Set when the tavern elf has given her warning (only changes the twin's greeting).</summary>
        public const string WarnedFlag = "MirrorTwinWarned";

        /// <summary>Set when the twin is beaten; the mirror stays quiet after that.</summary>
        public const string DefeatedFlag = "MirrorTwinDefeated";

        /// <summary>Set when the hero gives the elf the trident: the secret ending.</summary>
        public const string TridentReturnedFlag = "MirrorTwinTridentReturned";

        /// <summary>Story flag of the secret ending, kept with the finished adventure.</summary>
        public const string SecretEndingFlag = "SecretEnding_TowerCleansed";

        /// <summary>The twin's trident, a quest item (Resources/Items/Item_BlackTrident).</summary>
        public const string TridentItemId = "quest_black_trident";

        /// <summary>No gold: the trident is the reward (Vili 2026-10-08, was 150 gold).</summary>
        public const int RewardGold = 0;

        /// <summary>The tavern elf's warning, word for word.</summary>
        public const string WarningLine = "Beware my evil twin on top of the magic tower, traveler.";

        /// <summary>
        /// The two-part word that opens the Tower's north wall (Vili 2026-10-12). The elf teaches it after her
        /// warning; at the wall the hero picks it from <see cref="WordChoices"/>, with one try each time it is taught.
        /// A wrong word silences the wall until the elf teaches the word again for <see cref="ReteachPrice"/> gold
        /// (Vili 2026-12-03; before that the wall stayed shut for the whole adventure).
        /// </summary>
        public const string MagicWord = "Silvar Nethune";

        /// <summary>The words offered at the wall: the right one between two decoys in the same style.</summary>
        public static readonly string[] WordChoices = { "Moravel Ishtane", MagicWord, "Talith Oraveen" };

        /// <summary>The elf's second line, which teaches the word.</summary>
        public const string WordLine =
            "She hides behind the north wall of the tower, where the gold glitters. Speak these words to the stone: " +
            "\"" + MagicWord + "\". Say them wrong, and the wall goes cold and silent.";

        /// <summary>Set when the hero spoke the right word at the wall: the mirror room opens.</summary>
        public const string WordSpokenFlag = "MirrorWordSpoken";

        /// <summary>
        /// Set when the hero spoke a wrong word: the wall is silent until the elf teaches the word again
        /// (<see cref="TryBuyWordAgain"/> clears it).
        /// </summary>
        public const string WordFailedFlag = "MirrorWordFailed";

        /// <summary>Gold the elf asks to teach the word again after a wrong try (Vili 2026-12-03).</summary>
        public const int ReteachPrice = 500;

        /// <summary>Raised when the elf has taught the word again: the Tower's wall listens once more.</summary>
        public static event System.Action WordRetaught;

        /// <summary>Whether the hero carries enough gold for the elf to teach the word again.</summary>
        public static bool CanAffordReteach
        {
            get
            {
                InventoryManager inventory = InventoryManager.Instance;
                return inventory != null && inventory.CurrentGold >= ReteachPrice;
            }
        }

        /// <summary>
        /// The elf teaches the word again: takes <see cref="ReteachPrice"/> gold and clears the failed try, so the
        /// Tower's north wall asks again (it re-arms at once when loaded, else when the Tower is next entered).
        /// False, and nothing changes, when no try has failed or the hero cannot pay. Can be bought after every failure.
        /// </summary>
        public static bool TryBuyWordAgain()
        {
            if (!IsWordFailed) return false;
            InventoryManager inventory = InventoryManager.Instance;
            if (inventory == null || inventory.CurrentGold < ReteachPrice) return false;
            if (!inventory.RemoveGold(ReteachPrice)) return false;
            StoryFlags.Remove(WordFailedFlag);
            WordRetaught?.Invoke();
            return true;
        }

        /// <summary>Whether the right word has opened the wall (saves where the twin is already beaten count too).</summary>
        public static bool IsWordSpoken => StoryFlags.Has(WordSpokenFlag) || StoryFlags.Has(DefeatedFlag);

        /// <summary>Whether the one try at the wall was spent on a wrong word.</summary>
        public static bool IsWordFailed => !IsWordSpoken && StoryFlags.Has(WordFailedFlag);

        /// <summary>The quest's objective once the twin is beaten.</summary>
        public const string ReturnObjective = "Return the Black Trident to the blonde elf";

        /// <summary>Whether the twin has been beaten in this adventure.</summary>
        public static bool IsDefeated => StoryFlags.Has(DefeatedFlag);

        /// <summary>Whether the trident is back with the elf (the secret ending has played).</summary>
        public static bool IsTridentReturned => StoryFlags.Has(TridentReturnedFlag);

        /// <summary>The trident's item asset, or null when it cannot be found.</summary>
        public static ItemSO FindTrident()
        {
            InventoryManager inventory = InventoryManager.Instance;
            ItemSO item = inventory != null ? inventory.FindItemByID(TridentItemId) : null;
            return item != null ? item : Resources.Load<ItemSO>("Items/Item_BlackTrident");
        }

        /// <summary>Whether the hero carries the twin's trident.</summary>
        public static bool HasTrident
        {
            get
            {
                InventoryManager inventory = InventoryManager.Instance;
                ItemSO trident = FindTrident();
                return inventory != null && trident != null && inventory.HasItem(trident, 1);
            }
        }

        /// <summary>Builds the runtime quest (no asset), registered by the QuestManager like the hero quests.</summary>
        public static QuestSO Create()
        {
            QuestSO quest = ScriptableObject.CreateInstance<QuestSO>();
            quest.name = "Quest_" + QuestId + " (Runtime)";
            quest.hideFlags = HideFlags.DontSave;
            quest.Initialize(QuestId, Title,
                "The blonde elf in the tavern warned of her evil twin on top of the magic tower. The twin stepped out of the great mirror in the Treasure Tower, trident in hand, and you beat her. She left her Black Trident behind: take it to her sister in the Foaming Tankard.",
                QuestState.NotStarted, 1, RewardGold, 0, null);
            quest.ConfigureObjective(QuestObjectiveType.Manual, ReturnObjective, "The Foaming Tankard", "");
            return quest;
        }

        /// <summary>
        /// Records the victory: the twin leaves the Black Trident, and the quest shows for the first time, asking
        /// the hero to take it back to the tavern.
        /// </summary>
        public static void RecordVictory()
        {
            StoryFlags.Set(DefeatedFlag);

            InventoryManager inventory = InventoryManager.Instance;
            ItemSO trident = FindTrident();
            if (inventory != null && trident != null && !inventory.HasItem(trident, 1)) inventory.AddItem(trident, 1);

            QuestManager quests = QuestManager.Instance;
            if (quests == null || quests.GetQuest(QuestId) == null) return;
            if (quests.GetQuestState(QuestId) == QuestState.NotStarted) quests.StartQuest(QuestId);
        }

        /// <summary>The hero gives the elf the trident: the quest is done and the secret ending's flags are set.</summary>
        public static void ReturnTrident()
        {
            InventoryManager inventory = InventoryManager.Instance;
            ItemSO trident = FindTrident();
            if (inventory != null && trident != null) inventory.RemoveItem(trident, 1);

            StoryFlags.Set(TridentReturnedFlag);
            StoryFlags.Set(SecretEndingFlag);

            QuestManager quests = QuestManager.Instance;
            if (quests == null || quests.GetQuest(QuestId) == null) return;
            if (quests.GetQuestState(QuestId) == QuestState.Completed) return;
            if (quests.GetQuestState(QuestId) == QuestState.NotStarted) quests.StartQuest(QuestId);
            quests.SetQuestProgress(QuestId, 1);
            quests.CompleteQuest(QuestId);
        }
    }
}
