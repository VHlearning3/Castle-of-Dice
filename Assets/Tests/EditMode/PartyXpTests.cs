#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Party XP (playtest 2026-12-01, Vili): every hero earns the same XP and levels up on their own, each with
    /// their own level-up pick. A pick still to be made waits in the hero's store (and the save) until it is made.
    /// </summary>
    [TestFixture]
    public class PartyXpTests
    {
        private GameObject playerGo;
        private PlayerUnit player;
        private GameObject progGo;
        private PlayerProgressionManager progression;
        private CharacterClassSO warriorClass;
        private CharacterClassSO mageClass;
        private AbilitySO slash;
        private PlayerDataSO previousSession;
        private string previousSaveKey;
        private readonly List<GameObject> spawned = new List<GameObject>();
        private const string TestSaveKey = "CastleOfDice_SaveData_PartyXpTests";

        [SetUp]
        public void SetUp()
        {
            slash = ScriptableObject.CreateInstance<AbilitySO>();
            slash.Initialize("test_slash", "Slash", "", AbilityTargetType.SingleTarget, 1, 0, 6, true, StatusEffectType.None, 0, "Attack");
            warriorClass = ScriptableObject.CreateInstance<CharacterClassSO>();
            warriorClass.Initialize(CharacterClassType.Warrior, "Sir Roland", "", 20, 14, 3, 3, new List<AbilitySO> { slash });
            mageClass = ScriptableObject.CreateInstance<CharacterClassSO>();
            mageClass.Initialize(CharacterClassType.Mage, "Elisa", "", 16, 12, 3, 3, new List<AbilitySO> { slash });

            previousSession = PlayerDataSO.Session;
            PlayerDataSO.Session = ScriptableObject.CreateInstance<PlayerDataSO>();
            PlayerDataSO.ClearCompanionData();
            previousSaveKey = SaveSystem.EditorSaveKeyOverride;
            SaveSystem.EditorSaveKeyOverride = TestSaveKey;

            playerGo = new GameObject("Test_Leader");
            player = playerGo.AddComponent<PlayerUnit>();
            player.SetCharacterClass(warriorClass);
            player.Level = 1;

            progGo = new GameObject("Test_Progression");
            progression = progGo.AddComponent<PlayerProgressionManager>();
            StoryFlags.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            StoryFlags.Clear();
            PlayerPrefs.DeleteKey(TestSaveKey);
            SaveSystem.EditorSaveKeyOverride = previousSaveKey;
            PlayerDataSO.ClearCompanionData();
            foreach (GameObject go in spawned)
            {
                PlayerUnit hero = go != null ? go.GetComponent<PlayerUnit>() : null;
                if (hero != null) Party.Unregister(hero);
            }
            if (player != null) Party.Unregister(player);
            if (PlayerDataSO.Session != null && PlayerDataSO.Session != previousSession) Object.DestroyImmediate(PlayerDataSO.Session);
            PlayerDataSO.Session = previousSession;
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            Object.DestroyImmediate(progGo);
            Object.DestroyImmediate(playerGo);
            Object.DestroyImmediate(warriorClass);
            Object.DestroyImmediate(mageClass);
            Object.DestroyImmediate(slash);
        }

        [Test]
        public void Xp_GoesToEveryHero_AndEachLevelsWithAPickWaiting()
        {
            PlayerDataSO elisa = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            PlayerDataSO sylvaine = PlayerDataSO.CompanionData(CharacterClassType.Rogue);

            Assert.IsTrue(progression.AwardExperience(60, "Test", "Test:party1"));
            Assert.AreEqual(2, player.Level, "the leader levels as before");
            Assert.AreEqual(1, PlayerDataSO.Session.PendingLevelUps, "the leader's pick waits");
            foreach (PlayerDataSO hero in new[] { elisa, sylvaine })
            {
                Assert.AreEqual(60, hero.Experience, "the companion earns the same XP");
                Assert.AreEqual(2, hero.CurrentLevel, "and reaches level 2 too");
                Assert.AreEqual(1, hero.PendingLevelUps, "with their own pick waiting");
                Assert.AreEqual(2, hero.NextPendingLevel);
            }

            Assert.IsTrue(progression.AwardExperience(400 - 60, "Test", "Test:party2"));
            Assert.AreEqual(3, elisa.CurrentLevel);
            Assert.AreEqual(2, elisa.PendingLevelUps, "two picks wait: levels 2 and 3");
            Assert.AreEqual(2, elisa.NextPendingLevel, "the older level is picked first");

            Assert.IsFalse(progression.AwardExperience(10, "Test", "Test:party2"), "a source pays once for the whole party");
            Assert.AreEqual(400, elisa.Experience);
        }

        [Test]
        public void Xp_WithoutWindow_LevelsWithoutAPick()
        {
            PlayerDataSO elisa = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            progression.AwardExperience(60, "Test start", null, showModal: false);
            Assert.AreEqual(2, elisa.CurrentLevel);
            Assert.AreEqual(0, elisa.PendingLevelUps, "debug and test starts give levels without picks");
        }

        [Test]
        public void CompanionBehindTheLeader_CatchesUp()
        {
            // A save from before party XP: the leader is at 400 XP, the companion still at 0
            PlayerDataSO.Session.Experience = 390;
            PlayerDataSO elisa = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            Assert.AreEqual(0, elisa.Experience);

            progression.AwardExperience(10, "Test", "Test:catchup");
            Assert.AreEqual(400, elisa.Experience, "the companion catches up to the leader's total");
            Assert.AreEqual(3, elisa.CurrentLevel);
            Assert.AreEqual(2, elisa.PendingLevelUps, "and gets both picks");
        }

        [Test]
        public void PendingPicks_TravelWithTheSave_AndTheLeaderSwap()
        {
            PlayerDataSO elisa = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            elisa.CurrentLevel = 3;
            elisa.PendingLevelUps = 2;

            HeroSaveData saved = HeroSaveData.From(elisa, (int)CharacterClassType.Mage);
            Assert.AreEqual(2, saved.pendingLevelUps);
            PlayerDataSO loaded = ScriptableObject.CreateInstance<PlayerDataSO>();
            PlayerDataSO copy = ScriptableObject.CreateInstance<PlayerDataSO>();
            try
            {
                saved.ApplyTo(loaded);
                Assert.AreEqual(2, loaded.PendingLevelUps, "a reload keeps the picks still to make");
                copy.CopyHeroFrom(elisa);
                Assert.AreEqual(2, copy.PendingLevelUps, "taking control of the hero keeps them too");
            }
            finally
            {
                Object.DestroyImmediate(loaded);
                Object.DestroyImmediate(copy);
            }

            PlayerDataSO.Session.PendingLevelUps = 1;
            SaveSystem.SaveGame(PlayerDataSO.Session, player);
            PlayerSaveData save = SaveSystem.PeekSave();
            Assert.AreEqual(1, save.pendingLevelUps, "the leader's waiting pick is saved");
            Assert.AreEqual(1, save.Leader.pendingLevelUps);
            HeroSaveData elisaSaved = save.party.Find(h => h.characterClass == (int)CharacterClassType.Mage);
            Assert.IsNotNull(elisaSaved);
            Assert.AreEqual(2, elisaSaved.pendingLevelUps);
        }

        [Test]
        public void CompanionPick_GoesToTheCompanion_NotTheLeader()
        {
            PlayerDataSO store = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            store.SelectedClass = mageClass;
            store.CurrentLevel = 2;
            store.PendingLevelUps = 1;
            PlayerDataSO.Session.PendingLevelUps = 1;

            GameObject companionGo = new GameObject("Test_Companion");
            spawned.Add(companionGo);
            PlayerUnit elisa = companionGo.AddComponent<PlayerUnit>();
            elisa.MakeCompanion(store);
            elisa.InitializeUnit();
            // Edit mode runs no Awake: register both, so Roland is the leader the save is made with
            Party.Register(player);
            Party.Register(elisa);
            Assert.AreEqual(2, elisa.Level);
            int max = elisa.MaxHP;
            int leaderMax = player.MaxHP;

            GameObject canvasGo = new GameObject("Canvas", typeof(Canvas));
            spawned.Add(canvasGo);
            GameObject uiGo = new GameObject("LevelUpUI");
            uiGo.transform.SetParent(canvasGo.transform);
            UI.LevelUpUIController ui = uiGo.AddComponent<UI.LevelUpUIController>();

            Assert.IsTrue(ui.OpenPendingFor(elisa), "the LEVEL UP mark opens Elisa's window");
            Assert.AreSame(elisa, ui.PendingHero);
            Assert.AreEqual(2, ui.PendingLevel);
            Field<UnityEngine.UI.Button>(ui, "resilienceCardButton").onClick.Invoke();

            Assert.AreEqual(max + UI.LevelUpUIController.ResilienceHitPoints, elisa.MaxHP, "Elisa gets the +8 Max HP");
            Assert.AreEqual(leaderMax, player.MaxHP, "Roland does not");
            Assert.AreEqual(0, store.PendingLevelUps, "Elisa's pick is made");
            Assert.AreEqual(1, PlayerDataSO.Session.PendingLevelUps, "Roland's still waits");
            Assert.AreEqual(CharacterClassType.Warrior, PlayerDataSO.Session.HeroClassType, "the save kept Roland as the leader");
            Assert.AreEqual(store.MaxHPBonus, elisa.MaxHPBonus, "the pick is in Elisa's own store");
            Assert.IsFalse(ui.OpenPendingFor(elisa), "nothing more waits for Elisa");
        }

        [Test]
        public void TwoLevels_PickingTheFirst_KeepsTheSecondLevelsHitPoints()
        {
            // The level and its HP arrive with the XP; the window for level 2 must not take level 3 back
            GameObject canvasGo = new GameObject("Canvas", typeof(Canvas));
            spawned.Add(canvasGo);
            GameObject uiGo = new GameObject("LevelUpUI");
            uiGo.transform.SetParent(canvasGo.transform);
            UI.LevelUpUIController ui = uiGo.AddComponent<UI.LevelUpUIController>();

            player.Level = 3;
            int max = player.MaxHP;
            ui.ShowLevelUpModal(2, player);
            Field<UnityEngine.UI.Button>(ui, "resilienceCardButton").onClick.Invoke();
            Assert.AreEqual(3, player.Level);
            Assert.AreEqual(max + UI.LevelUpUIController.ResilienceHitPoints, player.MaxHP);
        }

        private static T Field<T>(object target, string name)
        {
            return (T)target.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(target);
        }
    }
}
#endif
