#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Party phase 1 (Vili, 2026-11-29): save version 6 keeps every hero's own progression, version 5 saves turn
    /// into a three-hero party, and each companion has its own session store.
    /// </summary>
    [TestFixture]
    public class PartySaveTests
    {
        private const string TestKey = "CastleOfDice_SaveData_PartySaveTests";

        /// <summary>Vili's real version 5 editor save of 2026-11-29 (level 2 warrior in the Forest).</summary>
        private const string RealV5Save = @"{
    ""saveVersion"": 5,
    ""currentLevel"": 2,
    ""maxHPBonus"": 0,
    ""attributeBonusModifier"": 0,
    ""permanentWeaponDamageBonus"": 0,
    ""permanentArmorClassBonus"": 0,
    ""upgradedAbilityIndices"": [ 0 ],
    ""gold"": 55,
    ""scrapMetal"": 11,
    ""rerollScrolls"": 0,
    ""characterClass"": 0,
    ""itemIds"": [ ""vargrave_garlic_charm"", ""item_greater_potion"" ],
    ""itemCounts"": [ 1, 1 ],
    ""questIds"": [ ""quest_main_curse"", ""quest_rose_for_vargrave"" ],
    ""questStates"": [ 1, 1 ],
    ""questProgress"": [ 0, 0 ],
    ""defeatedBosses"": [],
    ""clearedWings"": [ 4 ],
    ""sceneName"": ""Zone_2_ForestPath"",
    ""claimedRewards"": [],
    ""questBonuses"": [],
    ""statTurnsTaken"": 4,
    ""statNaturalTwenties"": 0,
    ""statDeaths"": 0,
    ""currentHP"": 28,
    ""hasPosition"": true,
    ""posX"": -6.133193016052246,
    ""posY"": -1.8998980522155763e-7,
    ""posZ"": -73.80000305175781,
    ""rotY"": 315.0000915527344,
    ""storyFlags"": [ ""TutorialIntroSeen"", ""Vargrave_Accepted"", ""HeroFind:tavern_warrior_potion"", ""MirrorTwinWarned"", ""note_read_forest_patrol"", ""BattleWon:Zone_2_ForestPath/Forest_Zombie_Trigger"" ],
    ""difficulty"": 1,
    ""experience"": 50,
    ""hasTough"": false
}";

        private string previousKey;
        private PlayerDataSO previousSession;
        private PlayerDataSO sessionData;
        private readonly List<Object> created = new List<Object>();
        private List<string> previousFlags;
        private DifficultyLevel previousDifficulty;
        private int previousTurns, previousTwenties, previousDeaths;
        private object previousInventory, previousQuests, previousGame;

        [SetUp]
        public void SetUp()
        {
            previousKey = SaveSystem.EditorSaveKeyOverride;
            SaveSystem.EditorSaveKeyOverride = TestKey;
            PlayerPrefs.DeleteKey(TestKey);

            previousFlags = new List<string>();
            StoryFlags.CaptureTo(previousFlags);
            previousDifficulty = DifficultySettings.Current;
            previousTurns = AdventureStats.TurnsTaken;
            previousTwenties = AdventureStats.NaturalTwenties;
            previousDeaths = AdventureStats.Deaths;

            // Saving and loading always reach these singletons (their getters create one); pin fresh test instances
            // so no other fixture's managers are read or changed
            previousInventory = SwapInstance(typeof(InventoryManager), "instance", MakeManager<InventoryManager>());
            previousQuests = SwapInstance(typeof(QuestManager), "instance", MakeManager<QuestManager>());
            previousGame = SwapInstance(typeof(GameManager), "_instance", MakeManager<GameManager>());

            previousSession = PlayerDataSO.Session;
            sessionData = ScriptableObject.CreateInstance<PlayerDataSO>();
            created.Add(sessionData);
            PlayerDataSO.Session = sessionData;
            PlayerDataSO.ClearCompanionData();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey(TestKey);
            SaveSystem.EditorSaveKeyOverride = previousKey;
            SaveSystem.ClearPendingPosition();
            PlayerDataSO.ClearCompanionData();
            PlayerDataSO.Session = previousSession;
            StoryFlags.Restore(previousFlags);
            DifficultySettings.Restore((int)previousDifficulty);
            AdventureStats.Restore(previousTurns, previousTwenties, previousDeaths);
            SwapInstance(typeof(InventoryManager), "instance", previousInventory);
            SwapInstance(typeof(QuestManager), "instance", previousQuests);
            SwapInstance(typeof(GameManager), "_instance", previousGame);
            foreach (Object o in created)
            {
                if (o != null) Object.DestroyImmediate(o);
            }
            created.Clear();
        }

        /// <summary>Sets a manager's static instance field (not its self-creating getter); returns the old value.</summary>
        private static object SwapInstance(System.Type type, string fieldName, object value)
        {
            FieldInfo field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(field, type.Name + "." + fieldName);
            object previous = field.GetValue(null);
            field.SetValue(null, value);
            return previous;
        }

        private T MakeManager<T>() where T : Component
        {
            GameObject go = new GameObject("PartySaveTests_" + typeof(T).Name);
            created.Add(go);
            return go.AddComponent<T>();
        }

        private CharacterClassSO MakeClass(CharacterClassType type)
        {
            CharacterClassSO cls = ScriptableObject.CreateInstance<CharacterClassSO>();
            cls.Initialize(type, type.ToString(), "Test", 20, 12, 4, 3, new List<AbilitySO>());
            created.Add(cls);
            return cls;
        }

        [Test]
        public void RealVersion5Save_BecomesAThreeHeroParty_LedByTheSavedHero()
        {
            PlayerPrefs.SetString(TestKey, RealV5Save);

            PlayerSaveData save = SaveSystem.PeekSave();

            Assert.IsNotNull(save);
            Assert.AreEqual(3, save.party.Count);
            Assert.AreEqual(0, save.leaderIndex);

            HeroSaveData leader = save.Leader;
            Assert.AreEqual((int)CharacterClassType.Warrior, leader.characterClass);
            Assert.AreEqual(2, leader.currentLevel);
            Assert.AreEqual(50, leader.experience);
            Assert.AreEqual(new List<int> { 0 }, leader.upgradedAbilityIndices);
            Assert.AreEqual(28, leader.currentHP);
            Assert.IsTrue(leader.recruited);
            Assert.IsTrue(leader.inParty);
            Assert.IsFalse(leader.downed);

            Assert.AreEqual((int)CharacterClassType.Mage, save.party[1].characterClass);
            Assert.AreEqual((int)CharacterClassType.Rogue, save.party[2].characterClass);
            for (int i = 1; i < 3; i++)
            {
                HeroSaveData companion = save.party[i];
                Assert.AreEqual(2, companion.currentLevel, "companions join at the leader's level");
                Assert.AreEqual(50, companion.experience);
                Assert.AreEqual(0, companion.permanentWeaponDamageBonus, "Baldur's upgrades stay with the original hero");
                Assert.AreEqual(0, companion.maxHPBonus);
                Assert.IsEmpty(companion.upgradedAbilityIndices, "level-up picks stay with the original hero");
                Assert.AreEqual(-1, companion.currentHP, "companions start at full health");
                Assert.IsTrue(companion.recruited);
                Assert.IsTrue(companion.inParty);
            }

            // Everything the version 5 save held is untouched
            Assert.AreEqual(5, save.saveVersion);
            Assert.AreEqual(0, save.characterClass);
            Assert.AreEqual(2, save.currentLevel);
            Assert.AreEqual(55, save.gold);
            Assert.AreEqual(11, save.scrapMetal);
            Assert.AreEqual(new List<string> { "vargrave_garlic_charm", "item_greater_potion" }, save.itemIds);
            Assert.AreEqual(new List<string> { "quest_main_curse", "quest_rose_for_vargrave" }, save.questIds);
            Assert.AreEqual(new List<int> { 4 }, save.clearedWings);
            Assert.AreEqual("Zone_2_ForestPath", save.sceneName);
            Assert.AreEqual(28, save.currentHP);
            Assert.IsTrue(save.hasPosition);
            Assert.AreEqual(-73.8f, save.posZ, 0.001f);
            Assert.AreEqual(6, save.storyFlags.Count);
            Assert.AreEqual(1, save.difficulty);
            Assert.AreEqual(4, save.statTurnsTaken);
        }

        [Test]
        public void LoadingAVersion5Save_FillsTheCompanionStores()
        {
            PlayerPrefs.SetString(TestKey, RealV5Save);

            PlayerSaveData save = SaveSystem.LoadGame(sessionData, null);

            Assert.IsNotNull(save);
            Assert.AreEqual(2, sessionData.CurrentLevel);
            Assert.AreEqual(28, sessionData.CurrentHP);
            Assert.IsTrue(PlayerDataSO.HasCompanionData(CharacterClassType.Mage));
            Assert.IsTrue(PlayerDataSO.HasCompanionData(CharacterClassType.Rogue));
            Assert.IsFalse(PlayerDataSO.HasCompanionData(CharacterClassType.Warrior), "the leader uses the session store");

            PlayerDataSO mage = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            Assert.AreEqual(2, mage.CurrentLevel);
            Assert.AreEqual(50, mage.Experience);
            Assert.AreEqual(0, mage.WeaponDamageBonus);
            Assert.AreEqual(CharacterClassType.Mage, mage.HeroClassType);
        }

        [Test]
        public void Version1Save_WithoutAClass_KeepsOneHero()
        {
            PlayerPrefs.SetString(TestKey, "{\"currentLevel\":3,\"gold\":10}");

            PlayerSaveData save = SaveSystem.PeekSave();

            Assert.AreEqual(1, save.saveVersion);
            Assert.AreEqual(1, save.party.Count);
            Assert.AreEqual(-1, save.party[0].characterClass);
            Assert.AreEqual(3, save.party[0].currentLevel);
            Assert.AreEqual(ExperienceTable.XpForLevel(3), save.party[0].experience);
        }

        [Test]
        public void Version6_SaveThenLoad_KeepsEachHerosOwnProgression()
        {
            sessionData.SelectedClass = MakeClass(CharacterClassType.Rogue);
            sessionData.CurrentLevel = 3;
            sessionData.Experience = 450;
            sessionData.WeaponDamageBonus = 2;
            sessionData.RegisterUpgradedAbility(1);
            InventoryManager.Instance.RestoreFromSave(gold: 120, scrapMetal: 3, rerollScrolls: 0);

            PlayerDataSO warrior = PlayerDataSO.CompanionData(CharacterClassType.Warrior);
            warrior.CurrentLevel = 4;
            warrior.Experience = 900;
            warrior.HasTough = true;
            warrior.MaxHPBonus = 8;
            warrior.CurrentHP = 17;
            warrior.RegisterUpgradedAbility(0);
            warrior.RegisterUpgradedAbility(2);

            PlayerDataSO mage = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            mage.CurrentLevel = 2;
            mage.Experience = 60;
            mage.AttributeBonusModifier = 1;

            SaveSystem.SaveGame(sessionData, null);

            string json = PlayerPrefs.GetString(TestKey);
            StringAssert.Contains("\"saveVersion\": 7", json);
            StringAssert.Contains("\"party\"", json);

            // Forget everything, then load
            PlayerDataSO.ClearCompanionData();
            sessionData.ResetData();
            InventoryManager.Instance.RestoreFromSave(gold: 0, scrapMetal: 0, rerollScrolls: 0);

            PlayerSaveData save = SaveSystem.LoadGame(sessionData, null);

            Assert.AreEqual(PlayerSaveData.CurrentVersion, save.saveVersion);
            Assert.AreEqual((int)CharacterClassType.Rogue, save.characterClass, "without a hero in the scene the session's class is saved");
            Assert.AreEqual(3, save.party.Count);
            Assert.AreEqual((int)CharacterClassType.Rogue, save.Leader.characterClass);

            Assert.AreEqual(3, sessionData.CurrentLevel);
            Assert.AreEqual(450, sessionData.Experience);
            Assert.AreEqual(2, sessionData.WeaponDamageBonus);
            Assert.AreEqual(120, InventoryManager.Instance.CurrentGold, "the party's gold is shared");
            Assert.AreEqual(3, InventoryManager.Instance.ScrapMetalCount);

            PlayerDataSO warriorLoaded = PlayerDataSO.CompanionData(CharacterClassType.Warrior);
            Assert.AreEqual(4, warriorLoaded.CurrentLevel);
            Assert.AreEqual(900, warriorLoaded.Experience);
            Assert.IsTrue(warriorLoaded.HasTough);
            Assert.AreEqual(8, warriorLoaded.MaxHPBonus);
            Assert.AreEqual(17, warriorLoaded.CurrentHP);
            Assert.AreEqual(new[] { 0, 2 }, warriorLoaded.UpgradedAbilityIndices);
            Assert.AreEqual(0, warriorLoaded.Gold, "gold belongs to the party, never to a companion's store");

            PlayerDataSO mageLoaded = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            Assert.AreEqual(2, mageLoaded.CurrentLevel);
            Assert.AreEqual(60, mageLoaded.Experience);
            Assert.AreEqual(1, mageLoaded.AttributeBonusModifier);
        }

        [Test]
        public void ForClass_ReturnsTheSessionForTheLeadersClass_AndACompanionStoreOtherwise()
        {
            sessionData.SelectedClass = MakeClass(CharacterClassType.Mage);

            Assert.AreSame(sessionData, PlayerDataSO.ForClass(CharacterClassType.Mage));
            PlayerDataSO warrior = PlayerDataSO.ForClass(CharacterClassType.Warrior);
            Assert.AreNotSame(sessionData, warrior);
            Assert.AreSame(warrior, PlayerDataSO.ForClass(CharacterClassType.Warrior), "one store per class");
            Assert.AreEqual(CharacterClassType.Warrior, warrior.HeroClassType);

            var buffer = new List<PlayerDataSO>();
            PlayerDataSO.GetCompanionData(buffer);
            Assert.AreEqual(new[] { warrior }, buffer);

            // A store of the leader's own class is not a companion
            PlayerDataSO.CompanionData(CharacterClassType.Mage);
            PlayerDataSO.GetCompanionData(buffer);
            Assert.AreEqual(new[] { warrior }, buffer);
        }

        [Test]
        public void DamagedPartyList_IsRepaired()
        {
            var save = new PlayerSaveData
            {
                characterClass = 1,
                currentLevel = 9,
                party = new List<HeroSaveData> { null, new HeroSaveData { characterClass = 1, currentLevel = 9, upgradedAbilityIndices = null } },
                leaderIndex = 5,
            };

            SaveSystem.MigrateParty(save);

            Assert.AreEqual(1, save.party.Count);
            Assert.AreEqual(0, save.leaderIndex);
            Assert.AreEqual(PlayerUnit.MaxLevel, save.party[0].currentLevel);
            Assert.IsNotNull(save.party[0].upgradedAbilityIndices);
        }
    }
}
#endif
