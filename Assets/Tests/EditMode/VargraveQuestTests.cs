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
    }
}
