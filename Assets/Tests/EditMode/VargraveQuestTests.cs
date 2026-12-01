using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// "A Rose for Vargrave" (Vili 2026-10-27): the quest's steps follow the story flags in act order, the five zones are
    /// in the build with their doors in story order and locked by the right flags, and their letters and items exist.
    /// </summary>
    public class VargraveQuestTests
    {
        [SetUp]
        public void ClearFlags() => StoryFlags.Clear();

        [TearDown]
        public void ClearFlagsAfter() => StoryFlags.Clear();

        [Test]
        public void Steps_CountOnlyInActOrder()
        {
            Assert.AreEqual(0, VargraveQuest.StepsDone);
            StoryFlags.Set(VargraveQuest.SupperFlag); // act 3 without act 2 does not count
            Assert.AreEqual(0, VargraveQuest.StepsDone);
            StoryFlags.Set(VargraveQuest.MetCasimirFlag);
            Assert.AreEqual(2, VargraveQuest.StepsDone);
            foreach (string f in new[] { VargraveQuest.CasimirTakenFlag, VargraveQuest.FamilyKeyFlag, VargraveQuest.LanternBrokenFlag,
                VargraveQuest.HollowDefeatedFlag, VargraveQuest.FateChosenFlag }) StoryFlags.Set(f);
            Assert.AreEqual(VargraveQuest.StepCount, VargraveQuest.StepsDone);
            Assert.AreEqual("Tell Mirabel that Tilda is safe", VargraveQuest.GetObjective(VargraveQuest.StepsDone));
            Assert.AreEqual(VargraveQuest.RewardXP, ExperienceTable.ForQuest(VargraveQuest.QuestId));
        }

        [Test]
        public void Romance_CountsHeartFlags()
        {
            Assert.AreEqual(0, VargraveQuest.Heart);
            StoryFlags.Set(VargraveQuest.HeartPrefix + "1");
            StoryFlags.Set(VargraveQuest.HeartPrefix + "3");
            Assert.AreEqual(2, VargraveQuest.Heart);
        }

        [Test]
        public void NewEnemies_GiveTheScriptsXp()
        {
            Assert.AreEqual(ExperienceTable.GourdXP, ExperienceTable.ForEnemyName("Gourdling"));
            Assert.AreEqual(ExperienceTable.GourdXP, ExperienceTable.ForEnemyName("Bomb Gourd"));
            Assert.AreEqual(ExperienceTable.PumpkinBruteXP, ExperienceTable.ForEnemyName("Pumpkin Brute"));
            Assert.AreEqual(ExperienceTable.AldousXP, ExperienceTable.ForEnemyName(VargraveDialogues.AldousName));
            Assert.AreEqual(ExperienceTable.MotherHollowXP, ExperienceTable.ForEnemyName(VargraveDialogues.HollowName));
            Assert.AreEqual(ExperienceTable.RegularXP, ExperienceTable.ForEnemyName("Hollow Reaper"));
        }

        [Test]
        public void Zones_AreInTheBuildAndNamed()
        {
            var paths = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) paths.Add(s.path);
            foreach (string scene in new[] { VargraveZones.SwampScene, VargraveZones.ManorScene, VargraveZones.TowerScene,
                VargraveZones.SkullScene, VargraveZones.UndercroftScene })
            {
                CollectionAssert.Contains(paths, "Assets/Scenes/" + scene + ".unity", scene + " is in the build");
                Assert.IsTrue(VargraveZones.TryGetLocation(scene, out GameLocation loc));
                Assert.IsTrue(VargraveZones.IsVargraveLocation(loc));
                Assert.IsNotEmpty(VargraveZones.Subtitle(loc));
            }
            Assert.AreEqual("Elowen's Tower", UI.DungeonMapUIController.GetZoneDisplayName(GameLocation.AlchemistTower));
        }

        [Test]
        public void Doors_FollowTheStoryOrder()
        {
            var expected = new Dictionary<string, (string scene, string door, string flag)[]>
            {
                [VargraveZones.SwampScene] = new[]
                {
                    (VargraveZones.SwampScene, "Door_Marsh_Forest", ""),
                    (VargraveZones.SwampScene, "Door_Marsh_Ferry", VargraveQuest.MetCasimirFlag),
                    (VargraveZones.SwampScene, "Door_Marsh_Tower", VargraveQuest.SupperFlag),
                    (VargraveZones.SwampScene, "Door_Marsh_SkullGate", VargraveQuest.CasimirTakenFlag),
                },
                [VargraveZones.SkullScene] = new[] { (VargraveZones.SkullScene, "Door_Skull_Undercroft", VargraveQuest.FamilyKeyFlag) },
                [VargraveZones.UndercroftScene] = new[] { (VargraveZones.UndercroftScene, "Door_Undercroft_Manor", VargraveQuest.HollowDefeatedFlag) },
            };
            foreach (var kv in expected)
            {
                EditorSceneManager.OpenScene("Assets/Scenes/" + kv.Key + ".unity", OpenSceneMode.Single);
                foreach (var (_, doorName, flag) in kv.Value)
                {
                    GameObject go = GameObject.Find(doorName);
                    Assert.IsNotNull(go, doorName + " in " + kv.Key);
                    Assert.AreEqual(flag, go.GetComponent<DoorTeleporter>().RequiredStoryFlag, doorName + " opens with the right step");
                }
                Assert.IsNotNull(GameObject.Find(NewZonesContentRoot), "The story content root is in " + kv.Key);
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private const string NewZonesContentRoot = "Vargrave_Content";

        [Test]
        public void LettersAndItems_Exist()
        {
            foreach (string id in new[] { "swamp_bramble_sign", "swamp_ferryman", "manor_casimir_diary", "manor_elowen_letter",
                "elowen_tower_notes", "skull_epitaph", "undercroft_ledger", "undercroft_sabine_diary" })
                Assert.IsTrue(LoreTexts.Exists(id), id);
            foreach (string id in new[] { VargraveDialogues.GarlicCharmId, VargraveDialogues.RoseBroochId, VargraveDialogues.FamilyKeyId, VargraveDialogues.DawnlightId })
            {
                ItemSO item = Resources.Load<ItemSO>("Items/Item_" + id);
                Assert.IsNotNull(item, id);
                Assert.AreEqual(id, item.ItemID);
                Assert.IsNotNull(item.ItemIcon, id + " has an icon");
            }
        }

        // ---- Guidance (Vili 2026-12-01: he could not find how to go on from Elowen's Tower to the Skull Gate)

        private static void ReachTower()
        {
            foreach (string f in new[] { VargraveQuest.AcceptedFlag, VargraveQuest.MarshFightWonFlag, VargraveQuest.MetCasimirFlag, VargraveQuest.SupperFlag })
                StoryFlags.Set(f);
        }

        [Test]
        public void Objective_WalksThroughTheTowerStepByStep()
        {
            ReachTower();
            StringAssert.Contains("Elowen's Tower", VargraveQuest.CurrentObjective(), "First: get to the tower.");
            StoryFlags.Set(VargraveQuest.FormulaHalfTowerFlag);
            StringAssert.Contains("downstairs", VargraveQuest.CurrentObjective(), "After Elowen: the note downstairs.");
            StringAssert.Contains("note", VargraveQuest.CurrentObjective());
            StoryFlags.Set(VargraveQuest.CasimirTakenFlag);
            StringAssert.Contains("Skull Gate", VargraveQuest.CurrentObjective(), "After the note: the Skull Gate.");
            StoryFlags.Set(VargraveQuest.FamilyKeyFlag);
            StringAssert.Contains("iron door", VargraveQuest.CurrentObjective(), "With the key: the skull's door.");
        }

        [Test]
        public void EveryAct_HasAStepToShow()
        {
            for (int act = 0; act <= VargraveQuest.StepCount; act++)
            {
                VargraveQuest.QuestTask[] tasks = VargraveQuest.TasksOf(act);
                Assert.Greater(tasks.Length, 0, "act " + act);
                foreach (VargraveQuest.QuestTask t in tasks) Assert.IsFalse(string.IsNullOrEmpty(t.Text), "act " + act);
            }
        }

        [Test]
        public void Journal_ListsTheStepsSoFar_WithoutSpoilers()
        {
            ReachTower();
            string text = VargraveQuest.BuildJournalText();
            StringAssert.StartsWith(VargraveQuest.Summary, text);
            StringAssert.Contains("<s>Have supper with Lord Vargrave</s>", text, "Done steps are struck through.");
            StringAssert.Contains("Climb the spiral stairs and talk to Elowen", text, "The tower's steps are listed.");
            StringAssert.Contains("read the note the cult left", text);
            StringAssert.Contains("<b>> Follow the torches", text, "The next step is highlighted.");
            StringAssert.DoesNotContain("Mother Hollow", text, "Later acts stay hidden.");
            StringAssert.DoesNotContain("Skull Gate", text);
        }

        [Test]
        public void SkullGateLock_PointsAtTheTower_NotAtGranny()
        {
            Assert.IsNull(VargraveQuest.LockedHint(VargraveQuest.CasimirTakenFlag), "Before the quest the door keeps its own words.");
            ReachTower();
            string before = VargraveQuest.LockedHint(VargraveQuest.CasimirTakenFlag);
            StringAssert.Contains("Elowen's Tower", before);
            StringAssert.DoesNotContain("Granny", before);
            StoryFlags.Set(VargraveQuest.FormulaHalfTowerFlag);
            StringAssert.Contains("note downstairs", VargraveQuest.LockedHint(VargraveQuest.CasimirTakenFlag));
            StringAssert.Contains("Aldous", VargraveQuest.LockedHint(VargraveQuest.FamilyKeyFlag));
            StringAssert.Contains("Mother Hollow", VargraveQuest.LockedHint(VargraveQuest.HollowDefeatedFlag));

            var go = new GameObject("Door_Test");
            try
            {
                DoorTeleporter door = go.AddComponent<DoorTeleporter>();
                door.RequiredStoryFlag = VargraveQuest.CasimirTakenFlag;
                door.LockedMessage = "old words";
                StringAssert.Contains("note downstairs", door.LockedText, "The door says the story's hint.");
                door.RequiredStoryFlag = "Some_Other_Flag";
                Assert.AreEqual("old words", door.LockedText, "Other doors keep their own message.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SkullGateLock_InTheMarshScene_NoLongerSendsPlayersToGranny()
        {
            string yaml = System.IO.File.ReadAllText("Assets/Scenes/" + VargraveZones.SwampScene + ".unity");
            StringAssert.DoesNotContain("Granny Bramble\n    said it opens only", yaml.Replace("\r\n", "\n"));
            StringAssert.Contains("in Elowen's Tower will tell you where they went", yaml.Replace("\r\n", "\n"));
        }

        [Test]
        public void Glow_FollowsTheStory()
        {
            Assert.IsFalse(VargraveNpc.ShouldGlow(VargraveNpc.Kind.CultNote), "Nothing glows before the quest.");
            ReachTower();
            Assert.IsTrue(VargraveNpc.ShouldGlow(VargraveNpc.Kind.StairsUp), "The way up glows while Elowen waits.");
            Assert.IsFalse(VargraveNpc.ShouldGlow(VargraveNpc.Kind.StairsDown));
            Assert.IsFalse(VargraveNpc.ShouldGlow(VargraveNpc.Kind.CultNote), "No note before Elowen.");
            StoryFlags.Set(VargraveQuest.FormulaHalfTowerFlag);
            Assert.IsFalse(VargraveNpc.ShouldGlow(VargraveNpc.Kind.StairsUp));
            Assert.IsTrue(VargraveNpc.ShouldGlow(VargraveNpc.Kind.StairsDown), "Then the way down glows.");
            Assert.IsTrue(VargraveNpc.ShouldGlow(VargraveNpc.Kind.CultNote), "And the note.");
            StoryFlags.Set(VargraveQuest.CasimirTakenFlag);
            Assert.IsFalse(VargraveNpc.ShouldGlow(VargraveNpc.Kind.CultNote), "A read note stops glowing.");
            Assert.IsFalse(VargraveNpc.ShouldGlow(VargraveNpc.Kind.StairsDown));
            Assert.IsTrue(VargraveNpc.ShouldGlow(VargraveNpc.Kind.LanternShelf), "The lantern shelves glow until Tilda's lantern breaks.");
            StoryFlags.Set(VargraveQuest.LanternBrokenFlag);
            Assert.IsFalse(VargraveNpc.ShouldGlow(VargraveNpc.Kind.LanternShelf));
        }

        [Test]
        public void SceneNames_MatchTheZones()
        {
            Assert.AreEqual(VargraveZones.SwampScene, VargraveQuest.MarshScene);
            Assert.AreEqual(VargraveZones.ManorScene, VargraveQuest.ManorScene);
            Assert.AreEqual(VargraveZones.TowerScene, VargraveQuest.TowerScene);
            Assert.AreEqual(VargraveZones.SkullScene, VargraveQuest.SkullScene);
            Assert.AreEqual(VargraveZones.UndercroftScene, VargraveQuest.UndercroftScene);
        }
    }
}
