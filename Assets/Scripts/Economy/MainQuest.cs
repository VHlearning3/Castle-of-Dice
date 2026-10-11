using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Economy
{
    /// <summary>
    /// The main story quest "Break the Castle's Curse" (critical review C2). It is active from the start of
    /// every adventure and points at the Gargoyle King in the Throne Room. The Cursed Commander and the Shadow
    /// Witch are optional (Vili, 2026-10-12): the location line lists the ones still standing. Its progress
    /// follows the campaign's defeated bosses, so it can never disagree with them.
    /// </summary>
    public static class MainQuest
    {
        /// <summary>Quest ID used in saves and the tracker.</summary>
        public const string QuestId = "quest_main_curse";

        /// <summary>Number of steps (one per boss).</summary>
        public const int StepCount = 3;

        private const string KingObjective = "Face the Gargoyle King in the Throne Room";
        private const string ThroneLocation = "Throne Room, behind the Castle Hall's great doors";

        /// <summary>Builds the runtime quest definition (no asset needed).</summary>
        public static QuestSO Create()
        {
            QuestSO quest = ScriptableObject.CreateInstance<QuestSO>();
            quest.name = "Quest_BreakTheCurse (Runtime)";
            quest.hideFlags = HideFlags.DontSave;
            quest.Initialize(
                id: QuestId,
                title: "Break the Castle's Curse",
                desc: "The castle above Oakhaven lies under a curse of stone. Defeat the Gargoyle King on his throne to break it. " +
                      "The Cursed Commander and the Shadow Witch serve him: facing them is your choice, and makes you stronger.",
                state: QuestState.InProgress,
                reqAmount: StepCount,
                gold: 0,
                bonusGold: 0,
                reward: null);
            UpdateObjective(quest, 0);
            return quest;
        }

        /// <summary>
        /// How many of the three bosses have fallen; the King alone completes the quest, since the other two
        /// are optional.
        /// </summary>
        public static int CountStepsDone(GameManager gm)
        {
            if (gm == null) return 0;
            if (gm.IsGargoyleKingDefeated) return StepCount;
            int steps = 0;
            if (gm.IsCommanderDefeated) steps++;
            if (gm.IsMalakorDefeated) steps++;
            return steps;
        }

        /// <summary>Objective line: the King until he falls, then the closing line.</summary>
        public static string GetObjective(int stepsDone)
        {
            if (stepsDone >= StepCount) return "The curse is broken. The castle wakes.";
            return KingObjective;
        }

        /// <summary>
        /// Where to go: the Throne Room, and the optional bosses still standing (the Commander in the Courtyard,
        /// the Witch in the Library).
        /// </summary>
        public static string GetLocation(GameManager gm, int stepsDone)
        {
            if (stepsDone >= StepCount) return "The Throne Room";
            bool commander = gm != null && gm.IsCommanderDefeated;
            bool witch = gm != null && gm.IsMalakorDefeated;
            if (commander && witch) return ThroneLocation;
            if (commander) return ThroneLocation + ". Optional: the Shadow Witch in the Library";
            if (witch) return ThroneLocation + ". Optional: the Cursed Commander in the Courtyard";
            return ThroneLocation + ". Optional: the Cursed Commander and the Shadow Witch";
        }

        /// <summary>Rewrites the quest's objective and location for the current step.</summary>
        public static void UpdateObjective(QuestSO quest, int stepsDone)
        {
            if (quest == null) return;
            quest.ConfigureObjective(QuestObjectiveType.Manual, GetObjective(stepsDone), GetLocation(GameManager.Instance, stepsDone), "");
        }
    }
}
