#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    [TestFixture]
    public class MilestoneLevelUpTests
    {
        private GameObject playerGo;
        private PlayerUnit player;
        private GameObject progGo;
        private PlayerProgressionManager progressionManager;
        private CharacterClassSO warriorClass;
        private AbilitySO slashAbility;
        private readonly List<GameObject> spawned = new List<GameObject>();
        private PlayerDataSO previousSession;
        private string previousSaveKey;
        private const string TestSaveKey = "CastleOfDice_SaveData_LevelUpTests";

        [SetUp]
        public void SetUp()
        {
            slashAbility = ScriptableObject.CreateInstance<AbilitySO>();
            slashAbility.Initialize(
                "test_slash",
                "Slash",
                "Basic strike",
                AbilityTargetType.SingleTarget,
                1,
                0,
                6,
                true,
                StatusEffectType.None,
                0,
                "Attack"
            );

            warriorClass = ScriptableObject.CreateInstance<CharacterClassSO>();
            warriorClass.Initialize(
                CharacterClassType.Warrior,
                "Sir Roland",
                "Resilient frontline fighter",
                20,
                14,
                3,
                3,
                new List<AbilitySO> { slashAbility }
            );

            previousSession = PlayerDataSO.Session;
            PlayerDataSO.Session = ScriptableObject.CreateInstance<PlayerDataSO>();
            previousSaveKey = SaveSystem.EditorSaveKeyOverride;
            SaveSystem.EditorSaveKeyOverride = TestSaveKey; // level-up picks save the game: never into the editor's slot

            playerGo = new GameObject("Test_PlayerUnit");
            player = playerGo.AddComponent<PlayerUnit>();
            player.SetCharacterClass(warriorClass);
            player.Level = 1;

            progGo = new GameObject("Test_PlayerProgressionManager");
            progressionManager = progGo.AddComponent<PlayerProgressionManager>();
            StoryFlags.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            StoryFlags.Clear();
            PlayerPrefs.DeleteKey(TestSaveKey);
            SaveSystem.EditorSaveKeyOverride = previousSaveKey;
            if (PlayerDataSO.Session != null && PlayerDataSO.Session != previousSession) Object.DestroyImmediate(PlayerDataSO.Session);
            PlayerDataSO.Session = previousSession;
            foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
            if (progGo != null) Object.DestroyImmediate(progGo);
            if (playerGo != null) Object.DestroyImmediate(playerGo);
            if (warriorClass != null) Object.DestroyImmediate(warriorClass);
            if (slashAbility != null) Object.DestroyImmediate(slashAbility);
        }

        [Test]
        public void ProgressionManager_StartsAtLevel1()
        {
            Assert.AreEqual(1, progressionManager.CurrentLevel, "Initial milestone level must be 1.");
        }

        [Test]
        public void ProgressionManager_AdvanceToMilestone2_FiresEvent()
        {
            int recordedOld = -1;
            int recordedNew = -1;
            PlayerProgressionManager.OnMilestoneReached += (oldLvl, newLvl) =>
            {
                recordedOld = oldLvl;
                recordedNew = newLvl;
            };

            progressionManager.AdvanceToMilestone(2, "Test Boss Defeated");

            Assert.AreEqual(2, progressionManager.CurrentLevel, "Milestone level should advance to 2.");
            Assert.AreEqual(1, recordedOld, "Old level in event should be 1.");
            Assert.AreEqual(2, recordedNew, "New level in event should be 2.");
            Assert.AreEqual(2, player.Level, "PlayerUnit level must be updated to 2.");
        }

        [Test]
        public void HeroResilience_IncreasesMaxHPAndHealsFully()
        {
            int initialMax = player.MaxHP;
            player.TakeDamage(10);
            Assert.AreEqual(10, player.CurrentHP);

            player.ApplyHeroResilience(8);

            Assert.AreEqual(initialMax + 8, player.MaxHP, "MaxHP must increase by exactly 8.");
            Assert.AreEqual(player.MaxHP, player.CurrentHP, "CurrentHP must be fully restored upon choosing Resilience.");
        }

        [Test]
        public void AttributeBonusGrowth_IncrementsPrimaryAttribute()
        {
            int initialBonus = player.PrimaryAttributeBonus;

            player.AddAttributeBonus(1);

            Assert.AreEqual(initialBonus + 1, player.PrimaryAttributeBonus,
                "PrimaryAttributeBonus must increase by exactly 1.");
        }

        [Test]
        public void UpgradeAbilityToRank2_BoostsBaseValueBy3()
        {
            Assert.AreEqual(6, player.ActiveAbilities[0].BaseValue);

            bool upgraded = player.UpgradeAbilityToRank2(0);
            Assert.IsTrue(upgraded, "Upgrade to Rank 2 should succeed for slot 0.");
            Assert.AreEqual(9, player.ActiveAbilities[0].BaseValue, "Rank 2 base value must be original + 3.");
            Assert.IsTrue(player.ActiveAbilities[0].AbilityName.Contains("[Rank 2]"), "Ability name must denote Rank 2.");
        }

        // Levels from experience points (Vili, 2026-10-12): 50 / 400 / 800 / 1300 XP, every source pays once.

        private DungeonRoomController Room(string name, params System.Type[] enemyTypes)
        {
            GameObject go = new GameObject(name);
            spawned.Add(go);
            DungeonRoomController room = go.AddComponent<DungeonRoomController>();
            foreach (System.Type type in enemyTypes)
            {
                GameObject enemy = new GameObject(name + "_" + type.Name);
                spawned.Add(enemy);
                enemy.AddComponent(type);
                room.roomEnemies.Add(enemy);
            }
            return room;
        }

        private static EnemyUnit NamedEnemy(List<GameObject> owner, string unitName)
        {
            GameObject go = new GameObject(unitName);
            owner.Add(go);
            EnemyUnit enemy = go.AddComponent<EnemyUnit>();
            typeof(CombatUnit).GetField("unitName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(enemy, unitName);
            return enemy;
        }

        [Test]
        public void Thresholds_Are50_400_800_1300()
        {
            Assert.AreEqual(0, ExperienceTable.XpForLevel(1));
            Assert.AreEqual(50, ExperienceTable.XpForLevel(2));
            Assert.AreEqual(400, ExperienceTable.XpForLevel(3));
            Assert.AreEqual(800, ExperienceTable.XpForLevel(4));
            Assert.AreEqual(1300, ExperienceTable.XpForLevel(5));
            Assert.AreEqual(1, ExperienceTable.LevelForXp(49));
            Assert.AreEqual(2, ExperienceTable.LevelForXp(50));
            Assert.AreEqual(2, ExperienceTable.LevelForXp(399));
            Assert.AreEqual(3, ExperienceTable.LevelForXp(400));
            Assert.AreEqual(4, ExperienceTable.LevelForXp(1299));
            Assert.AreEqual(5, ExperienceTable.LevelForXp(1300));
            Assert.AreEqual(5, ExperienceTable.LevelForXp(99999), "level 5 is the top");
        }

        [Test]
        public void EnemyTable_MatchesTheDesign()
        {
            Assert.AreEqual(25, NamedEnemy(spawned, "Giant Cellar Rat").ExperienceValue);
            Assert.AreEqual(50, NamedEnemy(spawned, "Rotting Zombie").ExperienceValue);
            Assert.AreEqual(50, NamedEnemy(spawned, "Armored Skeleton Guard").ExperienceValue);
            Assert.AreEqual(50, NamedEnemy(spawned, "Skeleton Archer").ExperienceValue);
            Assert.AreEqual(0, NamedEnemy(spawned, "Shadow Decoy").ExperienceValue, "the Witch's mirror image");
            Assert.AreEqual(25, Room("W", typeof(WolfUnit)).ExperienceReward);
            Assert.AreEqual(50, Room("C", typeof(CultistCaster)).ExperienceReward);
            Assert.AreEqual(150, Room("M", typeof(MimicUnit)).ExperienceReward);
            Assert.AreEqual(300, Room("B1", typeof(Bosses.CursedCommanderBoss)).ExperienceReward);
            Assert.AreEqual(400, Room("B2", typeof(Bosses.ShadowMageMalakorBoss)).ExperienceReward);
            Assert.AreEqual(500, Room("B3", typeof(Bosses.MirrorTwinBoss)).ExperienceReward);
            Assert.AreEqual(600, Room("B4", typeof(Bosses.GargoyleKingBoss)).ExperienceReward);
            Assert.AreEqual(0, Room("Brawl", typeof(NpcBrawlerUnit)).ExperienceReward, "a village fist fight");
        }

        [Test]
        public void NewFights_FitTheTable()
        {
            // Courtyard graveyard: two zombies and a skeleton guard; the Throne Room door guards: two sword
            // skeletons and an archer; the Library arrival: two cultists; the Castle Hall armory: the mimic
            DungeonRoomController graveyard = Room("Graveyard");
            graveyard.roomEnemies.Add(NamedEnemy(spawned, "Rotting Zombie").gameObject);
            graveyard.roomEnemies.Add(NamedEnemy(spawned, "Rotting Zombie").gameObject);
            graveyard.roomEnemies.Add(NamedEnemy(spawned, "Armored Skeleton Guard").gameObject);
            Assert.AreEqual(150, graveyard.ExperienceReward);

            DungeonRoomController guards = Room("ThroneGuards");
            guards.roomEnemies.Add(NamedEnemy(spawned, "Skeleton Swordsman").gameObject);
            guards.roomEnemies.Add(NamedEnemy(spawned, "Skeleton Swordsman").gameObject);
            guards.roomEnemies.Add(NamedEnemy(spawned, "Skeleton Archer").gameObject);
            Assert.AreEqual(150, guards.ExperienceReward);

            Assert.AreEqual(100, Room("LibraryArrival", typeof(CultistCaster), typeof(CultistCaster)).ExperienceReward);
            Assert.AreEqual(150, Room("Armory", typeof(MimicUnit)).ExperienceReward);
        }

        [Test]
        public void RoomXP_IsGivenOncePerRoom_AndLevelsUpAtTheThresholds()
        {
            DungeonRoomController cellar = Room("Cellar_Room", typeof(WolfUnit));
            progressionManager.HandleRoomCleared(cellar);
            Assert.AreEqual(25, progressionManager.Experience);
            Assert.AreEqual(1, progressionManager.CurrentLevel, "25 XP is not enough for level 2");

            progressionManager.HandleRoomCleared(cellar);
            Assert.AreEqual(25, progressionManager.Experience, "the same room pays once");
            Assert.AreEqual(1, PlayerProgressionManager.BattlesWon);

            progressionManager.HandleRoomCleared(Room("Cellar_Room_2", typeof(WolfUnit)));
            Assert.AreEqual(50, progressionManager.Experience);
            Assert.AreEqual(2, progressionManager.CurrentLevel, "50 XP reaches level 2");
            Assert.AreEqual(2, player.Level);

            progressionManager.HandleRoomCleared(Room("Courtyard_Boss", typeof(Bosses.CursedCommanderBoss)));
            Assert.AreEqual(350, progressionManager.Experience);
            Assert.AreEqual(2, progressionManager.CurrentLevel);
        }

        [Test]
        public void BigWin_PassesTwoThresholds_AndEachLevelIsReached()
        {
            int levelUps = 0;
            System.Action<int, int> count = (oldLvl, newLvl) => levelUps++;
            PlayerProgressionManager.OnMilestoneReached += count;
            try
            {
                progressionManager.HandleRoomCleared(Room("Witch", typeof(Bosses.ShadowMageMalakorBoss)));
            }
            finally
            {
                PlayerProgressionManager.OnMilestoneReached -= count;
            }
            Assert.AreEqual(400, progressionManager.Experience);
            Assert.AreEqual(3, progressionManager.CurrentLevel);
            Assert.AreEqual(2, levelUps, "levels 2 and 3, one window each");
        }

        [Test]
        public void QuestsAndSkillChecks_PayOnce()
        {
            Economy.QuestSO signet = ScriptableObject.CreateInstance<Economy.QuestSO>();
            Economy.QuestSO mainQuest = ScriptableObject.CreateInstance<Economy.QuestSO>();
            try
            {
                signet.Initialize("quest_lost_signet_ring", "The Lost Signet Ring", "", QuestState.NotStarted, 1, 0, 0, null);
                mainQuest.Initialize("quest_main_curse", "Break the Castle's Curse", "", QuestState.NotStarted, 1, 0, 0, null);

                progressionManager.HandleQuestCompleted(signet, 0);
                progressionManager.HandleQuestCompleted(signet, 0);
                Assert.AreEqual(ExperienceTable.SignetXP, progressionManager.Experience, "a quest pays once");

                progressionManager.HandleQuestCompleted(mainQuest, 0);
                Assert.AreEqual(ExperienceTable.SignetXP, progressionManager.Experience, "the main quest gives no XP");
            }
            finally
            {
                Object.DestroyImmediate(signet);
                Object.DestroyImmediate(mainQuest);
            }

            Assert.IsTrue(progressionManager.AwardExperience(ExperienceTable.SkillCheckXP, "Skill check", "Skill:Lockpick:test"));
            Assert.IsFalse(progressionManager.AwardExperience(ExperienceTable.SkillCheckXP, "Skill check", "Skill:Lockpick:test"));
            Assert.AreEqual(ExperienceTable.SignetXP + 10, progressionManager.Experience);

            Assert.AreEqual(25, ExperienceTable.ForQuest("quest_cellar_pests"));
            Assert.AreEqual(50, ExperienceTable.ForQuest("quest_swamp_herbs"));
            Assert.AreEqual(50, ExperienceTable.ForQuest("quest_scrap_metal"));
            Assert.AreEqual(150, ExperienceTable.ClassQuestXP);
            Assert.AreEqual(200, ExperienceTable.TowerChallengeXP);
        }

        [Test]
        public void OldSave_GetsItsLevelsXP_AndV5KeepsXpAndTough()
        {
            string previousKey = SaveSystem.EditorSaveKeyOverride;
            SaveSystem.EditorSaveKeyOverride = "CastleOfDice_SaveData_XpMigrationTest";
            try
            {
                PlayerPrefs.SetString(SaveSystem.EditorSaveKeyOverride, "{\"saveVersion\":4,\"currentLevel\":3,\"gold\":10}");
                PlayerSaveData old = SaveSystem.PeekSave();
                Assert.AreEqual(3, old.currentLevel);
                Assert.AreEqual(400, old.experience, "a milestone save starts with its level's XP");
                Assert.IsFalse(old.hasTough);

                PlayerPrefs.SetString(SaveSystem.EditorSaveKeyOverride, "{\"saveVersion\":5,\"currentLevel\":4,\"experience\":950,\"hasTough\":true}");
                PlayerSaveData v5 = SaveSystem.PeekSave();
                Assert.AreEqual(950, v5.experience);
                Assert.IsTrue(v5.hasTough);
            }
            finally
            {
                PlayerPrefs.DeleteKey(SaveSystem.EditorSaveKeyOverride);
                SaveSystem.EditorSaveKeyOverride = previousKey;
            }
            Assert.AreEqual(7, PlayerSaveData.CurrentVersion, "version 6 adds the party (2026-11-29), 7 the life states (2026-11-30)");
        }

        [Test]
        public void Tough_AddsTwoHpPerLevel_NowAndLater()
        {
            player.Level = 4;
            int before = player.MaxHP;
            Assert.IsTrue(player.TakeToughFeat());
            Assert.AreEqual(before + 8, player.MaxHP, "+2 for each of four levels");
            Assert.IsFalse(player.TakeToughFeat(), "only once");

            int atFour = player.MaxHP;
            player.Level = 5;
            Assert.AreEqual(atFour + PlayerUnit.HitPointsPerLevel(CharacterClassType.Warrior) + 2, player.MaxHP);
            Assert.AreEqual(0, player.MaxHPBonus, "Tough follows the level, it is not a flat bonus");

            // Saved and loaded with the adventure
            PlayerDataSO.Session.SyncFromPlayer(player);
            Assert.IsTrue(PlayerDataSO.Session.HasTough);
            int max = player.MaxHP;
            player.ApplyProgression(5, 0, 0, 0, 0, null, true);
            Assert.AreEqual(max, player.MaxHP, "applying the same progression again stacks nothing");
        }

        [Test]
        public void AttributePick_StopsAtPlusFour()
        {
            Assert.AreEqual(3, player.PrimaryAttributeBonus);
            Assert.IsTrue(player.RaisePrimaryAttribute());
            Assert.AreEqual(PlayerUnit.MaxPrimaryAttribute, player.PrimaryAttributeBonus);
            Assert.IsFalse(player.RaisePrimaryAttribute());
            Assert.AreEqual(4, player.PrimaryAttributeBonus);
        }

        [Test]
        public void GrantBonusLevel_RaisesXpToTheLevel()
        {
            progressionManager.GrantBonusLevel("Test");
            Assert.AreEqual(2, progressionManager.CurrentLevel);
            Assert.AreEqual(50, progressionManager.Experience);
        }

        private static T Field<T>(UI.LevelUpUIController ui, string name)
        {
            return (T)typeof(UI.LevelUpUIController).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ui);
        }

        [Test]
        public void LevelUpMenu_OffersHpOrRank2_AndAtLevel4AttributeOrTough()
        {
            GameObject canvasGo = new GameObject("Canvas", typeof(Canvas));
            spawned.Add(canvasGo);
            GameObject uiGo = new GameObject("LevelUpUI");
            uiGo.transform.SetParent(canvasGo.transform);
            UI.LevelUpUIController ui = uiGo.AddComponent<UI.LevelUpUIController>();

            player.Level = 2;
            ui.ShowLevelUpModal(2, player);
            UnityEngine.UI.Button hp = Field<UnityEngine.UI.Button>(ui, "resilienceCardButton");
            UnityEngine.UI.Button attr = Field<UnityEngine.UI.Button>(ui, "attributeCardButton");
            UnityEngine.UI.Button rank = Field<UnityEngine.UI.Button>(ui, "abilityCardButton");
            Assert.IsTrue(hp.gameObject.activeSelf);
            Assert.IsTrue(rank.gameObject.activeSelf);
            Assert.IsFalse(attr.gameObject.activeSelf, "no attribute pick at level 2");
            int max = player.MaxHP;
            hp.onClick.Invoke();
            Assert.AreEqual(max + UI.LevelUpUIController.ResilienceHitPoints, player.MaxHP, "+8 Max HP");
            Assert.IsFalse(ui.IsModalOpen);

            player.Level = 4;
            ui.ShowLevelUpModal(4, player);
            Assert.IsTrue(attr.gameObject.activeSelf);
            Assert.IsTrue(hp.gameObject.activeSelf, "the HP card is Tough at level 4");
            Assert.IsFalse(rank.gameObject.activeSelf, "no Rank 2 at level 4");
            StringAssert.Contains("TOUGH", Field<TMPro.TMP_Text>(ui, "resilienceTitleText").text);
            hp.onClick.Invoke();
            Assert.IsTrue(player.HasTough);
            Assert.AreEqual(3, player.PrimaryAttributeBonus, "Tough taken, not the attribute");
        }

        [Test]
        public void LevelUpMenu_Level5_ListsFiveAbilities()
        {
            AbilitySO fifth = ScriptableObject.CreateInstance<AbilitySO>();
            fifth.Initialize("test_fifth", "Retaliation", "", AbilityTargetType.SingleTarget, 1, 0, 6, true, StatusEffectType.None, 0, "Attack");
            AbilitySO second = ScriptableObject.CreateInstance<AbilitySO>();
            second.Initialize("test_second", "Block", "", AbilityTargetType.Self, 0, 0, 4, false, StatusEffectType.None, 0, "Block");
            AbilitySO third = ScriptableObject.CreateInstance<AbilitySO>();
            third.Initialize("test_third", "Cry", "", AbilityTargetType.Self, 0, 0, 4, false, StatusEffectType.None, 0, "Cry");
            AbilitySO fourth = ScriptableObject.CreateInstance<AbilitySO>();
            fourth.Initialize("test_fourth", "Will", "", AbilityTargetType.Self, 0, 0, 4, false, StatusEffectType.None, 0, "Will");
            CharacterClassSO full = ScriptableObject.CreateInstance<CharacterClassSO>();
            try
            {
                full.Initialize(CharacterClassType.Warrior, "Sir Roland", "", 30, 14, 4, 3,
                    new List<AbilitySO> { slashAbility, second, third, fourth });
                full.Level4Ability = fifth;
                player.SetCharacterClass(full);
                player.Level = 5;
                Assert.AreEqual(5, player.ActiveAbilities.Count);

                GameObject canvasGo = new GameObject("Canvas", typeof(Canvas));
                spawned.Add(canvasGo);
                GameObject uiGo = new GameObject("LevelUpUI");
                uiGo.transform.SetParent(canvasGo.transform);
                UI.LevelUpUIController ui = uiGo.AddComponent<UI.LevelUpUIController>();
                ui.ShowLevelUpModal(5, player);
                Field<UnityEngine.UI.Button>(ui, "abilityCardButton").onClick.Invoke();

                UnityEngine.UI.Button[] slots = Field<UnityEngine.UI.Button[]>(ui, "abilitySlotButtons");
                Assert.AreEqual(5, slots.Length);
                Assert.IsTrue(slots[4].gameObject.activeSelf, "the level 4 ability can be ranked at level 5");
                slots[4].onClick.Invoke();
                Assert.IsTrue(player.ActiveAbilities[4].IsRank2);
            }
            finally
            {
                Object.DestroyImmediate(full);
                Object.DestroyImmediate(fifth);
                Object.DestroyImmediate(second);
                Object.DestroyImmediate(third);
                Object.DestroyImmediate(fourth);
            }
        }

        [Test]
        public void TwoLevelsAtOnce_EachGetTheirOwnChoice()
        {
            GameObject uiGo = new GameObject("LevelUpUI");
            spawned.Add(uiGo);
            UI.LevelUpUIController ui = uiGo.AddComponent<UI.LevelUpUIController>();
            GameObject panel = new GameObject("Panel");
            panel.transform.SetParent(uiGo.transform);
            panel.SetActive(false);
            typeof(UI.LevelUpUIController).GetField("levelUpModalPanel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(ui, panel);

            ui.ShowLevelUpModal(2, player);
            Assert.IsTrue(ui.IsModalOpen);
            ui.ShowLevelUpModal(3, player);
            Assert.AreEqual(1, ui.QueuedLevelUps, "the second level waits for its own window");
            ui.CloseLevelUpModal();
        }
    }
}
#endif
