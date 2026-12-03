using System;
using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Economy
{
    /// <summary>
    /// The vampire subplot "A Rose for Vargrave" (script Castle_of_Dice_vampyyrijuoni_v2, Vili 2026-10-27). One quest
    /// whose steps are the script's acts: Mirabel's sleeping apprentice, the fight in Blackfen Marsh where Lord Casimir
    /// Vargrave steps out of the fog, supper at his manor, Elowen's tower, the Skull Gate and the mummy, the cult's
    /// Undercroft with Mother Hollow, and the last dance. Every step is a story flag, so the quest can never disagree
    /// with the save; <see cref="Refresh"/> rewrites progress and objective from them.
    /// </summary>
    public static class VargraveQuest
    {
        public const string QuestId = "quest_rose_for_vargrave";
        public const string Title = "A Rose for Vargrave";
        public const string Giver = "Mirabel";
        public const int RewardGold = 100;
        public const int RewardXP = 250;

        // Acts in order; the quest's progress is the number of these that are set
        public const string AcceptedFlag = "Vargrave_Accepted";          // Act 1: Mirabel asks
        public const string MetCasimirFlag = "Vargrave_MetCasimir";      // Act 2: the marsh, Casimir steps out of the fog
        public const string SupperFlag = "Vargrave_SupperDone";          // Act 3: supper at the manor
        public const string CasimirTakenFlag = "Vargrave_CasimirTaken";  // Act 4: Elowen's tower, the cult's note
        public const string FamilyKeyFlag = "Vargrave_FamilyKey";        // Act 5: the mummy gives (or drops) the key
        public const string LanternBrokenFlag = "Vargrave_TildaLantern"; // Act 6: Tilda's lantern broken, Casimir freed
        public const string HollowDefeatedFlag = "Vargrave_HollowDefeated"; // Act 6: Mother Hollow beaten
        public const string FateChosenFlag = "Vargrave_FateChosen";      // Act 7: the dance and the choice

        private static readonly string[] Steps =
        {
            MetCasimirFlag, SupperFlag, CasimirTakenFlag, FamilyKeyFlag, LanternBrokenFlag, HollowDefeatedFlag, FateChosenFlag
        };

        /// <summary>Steps to finish before Mirabel takes the quest back.</summary>
        public static int StepCount => Steps.Length;

        // Side facts the conversations remember
        public const string BurnClueFlag = "Vampire_BurnClue";
        public const string TrustFlag = "Vampire_Trust";
        public const string HuntedFlag = "Vargrave_HunterPath";
        /// <summary>Hunter's path: the hero killed Casimir in his hall, and the cult took his heart (script 7.4).</summary>
        public const string CasimirSlainFlag = "Vargrave_CasimirSlain";
        /// <summary>The marsh fight ended with Casimir's bats sweeping the cult away (round 4, or a hero below half health).</summary>
        public const string MarshInterruptedFlag = "Vargrave_MarshInterrupted";
        public const string BroochFlag = "Vargrave_RoseBrooch";
        public const string FormulaHalfTowerFlag = "Vargrave_DawnlightHalf1";
        public const string FormulaHalfLabFlag = "Vargrave_DawnlightHalf2";
        public const string AldousCalmedFlag = "Aldous_Calmed";
        public const string AldousDefeatedFlag = "Aldous_Defeated";
        public const string PrisonersFreedFlag = "Vargrave_PrisonersFreed";
        public const string CasimirFreedFlag = "Vargrave_CasimirFreed";
        public const string MarshFightWonFlag = "Vargrave_MarshFightWon";
        public const string AllSleepersFlag = "Vargrave_AllSleepersWoken";
        public const string HollowShieldBrokenFlag = "Vargrave_HollowNoShield";
        public const string HollowNoHealFlag = "Vargrave_HollowNoHeal";
        public const string HollowNoWaveFlag = "Vargrave_HollowNoWave";

        // Encounter keys (DungeonRoomController.roomKey) of the subplot's fights
        public const string MarshRoomKey = "MarshPumpkinField";
        public const string TowerRoomKey = "ElowenTowerCultists";
        public const string SkullMouthRoomKey = "SkullGateCult";
        public const string AldousRoomKey = "SkullGateAldous";
        public const string BarracksRoomKey = "UndercroftBarracks";
        public const string KitchenRoomKey = "UndercroftKitchen";
        public const string HollowRoomKey = "UndercroftMotherHollow";
        // Fights built at runtime by World.VargraveEncounters (no scene objects)
        public const string WispRoomKey = "MarshWispPath";            // optional second marsh fight: 2 Bog Wisps + a Gourdling in the fog
        public const string MarshDuelRoomKey = "MarshCasimirDuel";    // hunter's path: Casimir flies off at half health
        public const string ManorCasimirRoomKey = "ManorCasimirBoss"; // hunter's path: Casimir falls in his own hall
        public const string ElowenMessageFlag = "Elowen_Message";
        public const string RomanceLockedFlag = "Casimir_Romance";
        public const string FriendFlag = "Casimir_Friend";
        public const string HeartPrefix = "Casimir_Heart_";

        // How Casimir's story ends (one of these, set with FateChosenFlag)
        public const string FateCuredFlag = "Casimir_Cured";
        public const string FateNightWatchFlag = "Casimir_NightWatch";
        public const string FateDarkGiftFlag = "DarkGift_Taken";
        public const string FateStakedFlag = "Casimir_Staked";

        /// <summary>Romance points (Casimir_Heart_1..4) the hero has earned.</summary>
        public static int Heart
        {
            get
            {
                int n = 0;
                for (int i = 1; i <= 4; i++) if (StoryFlags.Has(HeartPrefix + i)) n++;
                return n;
            }
        }

        public static bool IsAccepted => StoryFlags.Has(AcceptedFlag);

        public static bool HasBothFormulaHalves => StoryFlags.Has(FormulaHalfTowerFlag) && StoryFlags.Has(FormulaHalfLabFlag);

        /// <summary>Steps done so far (0..StepCount), counted in order so a skipped step stops the count.</summary>
        public static int StepsDone
        {
            get
            {
                int n = 0;
                while (n < Steps.Length && StoryFlags.Has(Steps[n])) n++;
                return n;
            }
        }

        public const string Summary =
            "Mirabel's apprentice Tilda will not wake, and a black rose lay on her pillow. The village blames the vampire " +
            "of the fen, Lord Casimir Vargrave. Find out who really put her to sleep.";

        /// <summary>One thing to do inside an act, shown in the journal and as the tracker's objective while it is next.</summary>
        public readonly struct QuestTask
        {
            public readonly string Text;
            public readonly bool Done;
            public readonly bool Optional;

            public QuestTask(string text, bool done, bool optional = false)
            {
                Text = text;
                Done = done;
                Optional = optional;
            }
        }

        /// <summary>
        /// The small steps of an act (Vili 2026-12-01: "I couldn't find how to go on"). Each is done by a story flag, a won
        /// fight (<see cref="IsRoomWon"/>) or by standing in the zone it leads to, so the list never needs its own save.
        /// </summary>
        public static QuestTask[] TasksOf(int act)
        {
            switch (act)
            {
                case 0:
                    return new[]
                    {
                        new QuestTask("Go through the gate in the Whispering Woods' west wall to Blackfen Marsh", StoryFlags.Has(MarshFightWonFlag) || InScene(MarshScene)),
                        new QuestTask("Win the fight in the marsh's pumpkin field", StoryFlags.Has(MarshFightWonFlag)),
                        new QuestTask("Talk to the man in the red cloak who steps out of the fog", StoryFlags.Has(MetCasimirFlag)),
                    };
                case 1:
                    return new[]
                    {
                        new QuestTask("Take the ferry by the bridge to Vargrave Manor", StoryFlags.Has(SupperFlag) || InScene(ManorScene)),
                        new QuestTask(StoryFlags.Has(HuntedFlag) ? "Face Lord Vargrave in his own hall" : "Have supper with Lord Vargrave", StoryFlags.Has(SupperFlag)),
                    };
                case 2:
                {
                    bool formula = StoryFlags.Has(FormulaHalfTowerFlag);
                    return new[]
                    {
                        new QuestTask("Follow the torches on the marsh's east path to Elowen's Tower", formula || InScene(TowerScene)),
                        new QuestTask("Drive the cultists out of the tower's ground floor", formula || IsRoomWon(TowerRoomKey)),
                        new QuestTask("Climb the spiral stairs and talk to Elowen", formula),
                        new QuestTask("Go back downstairs and read the note the cult left on the table", StoryFlags.Has(CasimirTakenFlag)),
                    };
                }
                case 3:
                {
                    bool key = StoryFlags.Has(FamilyKeyFlag);
                    return new[]
                    {
                        new QuestTask("Take the north path through Blackfen Marsh to the Skull Gate", key || InScene(SkullScene)),
                        new QuestTask("Get the Vargrave family key from Lord Aldous in the tomb (talk or fight)", key),
                    };
                }
                case 4:
                {
                    bool lantern = StoryFlags.Has(LanternBrokenFlag);
                    return new[]
                    {
                        new QuestTask("Unlock the iron door in the skull's throat with the family key", lantern || InScene(UndercroftScene)),
                        new QuestTask("Find Tilda's lantern on the Undercroft's lantern shelves", lantern),
                        StoryFlags.Has(CasimirSlainFlag)
                            ? new QuestTask("Free the villagers from the cult's cells", StoryFlags.Has(PrisonersFreedFlag) || StoryFlags.Has(HollowDefeatedFlag), true)
                            : new QuestTask("Free Lord Vargrave from the cult's cage", StoryFlags.Has(CasimirFreedFlag) || StoryFlags.Has(HollowDefeatedFlag), true),
                    };
                }
                case 5:
                    return new[] { new QuestTask("Defeat Mother Hollow on the Undercroft throne", StoryFlags.Has(HollowDefeatedFlag)) };
                case 6:
                    return new[] { new QuestTask("Take the stair behind the throne up to Vargrave Manor and talk to Casimir", StoryFlags.Has(FateChosenFlag)) };
                default:
                    return new[] { new QuestTask("Tell Mirabel in Oakhaven that Tilda is safe", false) };
            }
        }

        /// <summary>What to do next: the first unfinished, required step of the current act.</summary>
        public static string CurrentObjective()
        {
            int act = StepsDone;
            foreach (QuestTask t in TasksOf(act))
            {
                if (!t.Done && !t.Optional) return t.Text;
            }
            return GetObjective(act);
        }

        /// <summary>
        /// The journal text: the summary, then every step of the acts reached so far (done ones greyed and struck, the
        /// next one highlighted). Acts not reached yet stay hidden, so the list never spoils what comes.
        /// </summary>
        public static string BuildJournalText()
        {
            var sb = new System.Text.StringBuilder(Summary);
            sb.Append('\n');
            int current = Mathf.Min(StepsDone, StepCount);
            bool highlighted = false;
            for (int act = 0; act <= current; act++)
            {
                foreach (QuestTask t in TasksOf(act))
                {
                    sb.Append('\n');
                    if (t.Done) sb.Append("<color=#7F8C8D>   <s>").Append(t.Text).Append("</s></color>");
                    else if (!highlighted && !t.Optional)
                    {
                        highlighted = true;
                        sb.Append("<color=#F1C40F><b>> ").Append(t.Text).Append("</b></color>");
                    }
                    else sb.Append("<color=#C8D0DA>   ").Append(t.Text).Append(t.Optional ? " (optional)" : "").Append("</color>");
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// What a door of the subplot says while its story flag is missing, pointing at the place that opens it (null: the
        /// door's own message). The Skull Gate used to name only Granny Bramble's warning, so players looked for her.
        /// </summary>
        public static string LockedHint(string requiredFlag)
        {
            if (string.IsNullOrEmpty(requiredFlag) || !IsAccepted) return null;
            switch (requiredFlag)
            {
                case CasimirTakenFlag:
                    if (!StoryFlags.Has(SupperFlag))
                        return "Black candle wax seals the path into the deep fen.\nLord Vargrave may know who sealed it: take the ferry to his manor.";
                    if (!StoryFlags.Has(FormulaHalfTowerFlag))
                        return "Black candle wax seals the path into the deep fen.\nThe cult's trail leads to Elowen's Tower, along the torches on the east path.";
                    return "Black candle wax seals the path into the deep fen.\nThe cult left a note downstairs in Elowen's Tower. Read it first.";
                case FamilyKeyFlag:
                    return "An iron door bars the skull's throat. It bears the grey wolf of House Vargrave, and a keyhole.\n" +
                           "Lord Aldous Vargrave rests in the tomb here. The family key is with him.";
                case HollowDefeatedFlag:
                    return "A narrow stair behind the throne is sealed with the cult's black wax.\nIt will melt when Mother Hollow falls.";
                default:
                    return null;
            }
        }

        // Scene names (VargraveZones lives in the World namespace; same values, checked by VargraveQuestTests)
        public const string MarshScene = "Zone_8_BlackfenMarsh";
        public const string ManorScene = "Zone_9_VargraveManor";
        public const string TowerScene = "Zone_10_ElowensTower";
        public const string SkullScene = "Skull_Cave_Entrance_area";
        public const string UndercroftScene = "Zone_11_VargraveUndercroft";

        private static bool InScene(string scene)
        {
            return Application.isPlaying && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == scene;
        }

        /// <summary>Whether a fight of the subplot (its roomKey) has been won in this save.</summary>
        public static bool IsRoomWon(string roomKey)
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.IsRewardClaimed("room:" + roomKey);
        }

        public static string GetObjective(int steps)
        {
            switch (steps)
            {
                case 0: return "Find Lord Vargrave in Blackfen Marsh";
                case 1: return "Take the ferry to Vargrave Manor for supper";
                case 2: return "Search Elowen's Tower for the Dawnlight formula";
                case 3: return "Rescue Casimir: enter the Skull Gate";
                case 4: return "Find Tilda's lantern in the Vargrave Undercroft";
                case 5: return "Defeat Mother Hollow on the Undercroft throne";
                case 6: return "Meet Casimir at Vargrave Manor";
                default: return "Tell Mirabel that Tilda is safe";
            }
        }

        public static string GetLocation(int steps)
        {
            switch (steps)
            {
                case 0: return "Blackfen Marsh, through the west gate of the Whispering Woods";
                case 1: return "Vargrave Manor, by the ferry in Blackfen Marsh";
                case 2: return "Elowen's Tower, east path of Blackfen Marsh";
                case 3: return "The Skull Gate, deep in Blackfen Marsh";
                case 4: case 5: return "Vargrave Undercroft, below the Skull Gate";
                case 6: return "Vargrave Manor";
                default: return "Oakhaven Village";
            }
        }

        /// <summary>Builds the runtime quest (no asset), registered by the QuestManager like the hero quests.</summary>
        public static QuestSO Create()
        {
            QuestSO quest = ScriptableObject.CreateInstance<QuestSO>();
            quest.name = "Quest_" + QuestId + " (Runtime)";
            quest.hideFlags = HideFlags.DontSave;
            quest.Initialize(QuestId, Title, Summary,
                QuestState.NotStarted, StepCount, RewardGold, 0, null);
            quest.ConfigureObjective(QuestObjectiveType.Manual, GetObjective(0), GetLocation(0), string.Empty); // no giver name: Mirabel already gives the herb quest by name
            return quest;
        }

        /// <summary>Accepts the quest (Mirabel) and writes the current step.</summary>
        public static void Accept()
        {
            StoryFlags.Set(AcceptedFlag);
            QuestManager quests = QuestManager.Instance;
            if (quests != null && quests.GetQuestState(QuestId) == QuestState.NotStarted) quests.StartQuest(QuestId);
            Refresh();
        }

        /// <summary>Sets a step's flag, pays the step's XP once and updates the journal.</summary>
        public static void CompleteStep(string flag, int xp = 50)
        {
            if (string.IsNullOrEmpty(flag)) return;
            bool first = !StoryFlags.Has(flag);
            StoryFlags.Set(flag);
            if (first && xp > 0) PlayerProgressionManager.Instance?.AwardExperience(xp, Title, "Vargrave:" + flag);
            Refresh();
        }

        /// <summary>Rewrites the quest's progress, objective and location from the story flags.</summary>
        public static void Refresh()
        {
            QuestManager quests = QuestManager.Instance;
            if (quests == null) return;
            QuestSO quest = quests.GetQuest(QuestId);
            if (quest == null) return;
            if (StoryFlags.Has(AcceptedFlag) && quests.GetQuestState(QuestId) == QuestState.NotStarted) quests.StartQuest(QuestId);
            int steps = StepsDone;
            quest.ConfigureObjective(QuestObjectiveType.Manual, CurrentObjective(), GetLocation(steps), string.Empty);
            if (StoryFlags.Has(AcceptedFlag)) quest.SetDescription(BuildJournalText());
            if (quests.GetQuestState(QuestId) == QuestState.InProgress && quests.GetQuestProgress(QuestId) != steps)
            {
                quests.SetQuestProgress(QuestId, steps);
            }
            quests.RefreshTrackedObjectives();
        }

        /// <summary>Whether a story flag belongs to this quest (refreshes the journal when one is set).</summary>
        public static bool IsQuestFlag(string flag)
        {
            return !string.IsNullOrEmpty(flag)
                && (flag.StartsWith("Vargrave_", StringComparison.OrdinalIgnoreCase) || Array.IndexOf(Steps, flag) >= 0);
        }
    }
}
