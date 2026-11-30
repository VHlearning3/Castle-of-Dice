using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Features.FoundersChalice;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>Founder's Chalice (Vili 2026-11-30): the data, the saved state and the passive checks.</summary>
    public class FoundersChaliceTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<PlayerDataSO> stores = new List<PlayerDataSO>();

        [SetUp]
        public void SetUp()
        {
            StoryFlags.Clear();
            Party.Clear();
            ChalicePassiveChecks.Forced = ChalicePassiveChecks.ForcedOutcome.None;
            ChalicePassiveChecks.RawRoller = null;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++) if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            spawned.Clear();
            for (int i = 0; i < stores.Count; i++) if (stores[i] != null) Object.DestroyImmediate(stores[i]);
            stores.Clear();
            StoryFlags.Clear();
            Party.Clear();
            ChalicePassiveChecks.Forced = ChalicePassiveChecks.ForcedOutcome.None;
            ChalicePassiveChecks.RawRoller = null;
        }

        private PlayerUnit Hero(CharacterClassType type, string name)
        {
            GameObject go = new GameObject("Test_" + name);
            spawned.Add(go);
            go.AddComponent<StatusEffectController>();
            PlayerUnit hero = go.AddComponent<PlayerUnit>();
            // Each test hero keeps its own progression store: a death reported to the shared session store would
            // leave the next test class's hero lying down
            PlayerDataSO store = ScriptableObject.CreateInstance<PlayerDataSO>();
            stores.Add(store);
            hero.MakeCompanion(store);
            hero.InitializeUnit();
            CharacterClassSO cls = ScriptableObject.CreateInstance<CharacterClassSO>();
            cls.Initialize(type, name, "Test", 20, 12, 4, 3, new List<AbilitySO> { ScriptableObject.CreateInstance<AbilitySO>() });
            hero.SetCharacterClass(cls);
            return hero;
        }

        [Test]
        public void Catalog_HasFiveChalices_InAltarOrder_OneCorrect()
        {
            IReadOnlyList<ChaliceDefinitionSO> all = ChaliceCatalog.All;
            Assert.AreEqual(5, all.Count);
            int correct = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Assert.AreEqual(i, all[i].AltarSlot);
                Assert.IsNotNull(all[i].Item, all[i].DisplayName + " needs its item");
                Assert.IsNotEmpty(all[i].ClueText);
                Assert.IsNotEmpty(all[i].CheckSkills);
                if (all[i].IsCorrect)
                {
                    correct++;
                    Assert.AreEqual(ChaliceDeathType.None, all[i].DeathType);
                }
                else
                {
                    Assert.AreNotEqual(ChaliceDeathType.None, all[i].DeathType);
                }
            }
            Assert.AreEqual(1, correct);
            Assert.AreEqual("clay_mug", ChaliceCatalog.Correct.ChaliceId);
        }

        [Test]
        public void Catalog_MatchesSpec()
        {
            AssertChalice("ruby_gold", ChaliceDeathType.TurnToAsh, 12, HeroSkill.Arcana);
            AssertChalice("silver_lion", ChaliceDeathType.LethalPoison, 10, HeroSkill.History);
            AssertChalice("crystal_wine", ChaliceDeathType.Petrify, 12, HeroSkill.Perception);
            AssertChalice("black_iron", ChaliceDeathType.InternalFire, 14, HeroSkill.History, HeroSkill.Religion);
            AssertChalice("clay_mug", ChaliceDeathType.None, 10, HeroSkill.Investigation);
            Assert.AreEqual("History or Religion", ChaliceCatalog.Find("black_iron").SkillLabel());
        }

        private static void AssertChalice(string id, ChaliceDeathType death, int dc, params HeroSkill[] skills)
        {
            ChaliceDefinitionSO c = ChaliceCatalog.Find(id);
            Assert.IsNotNull(c, id);
            Assert.AreEqual(death, c.DeathType, id);
            Assert.AreEqual(dc, c.CheckDC, id);
            CollectionAssert.AreEqual(skills, c.CheckSkills, id);
        }

        [Test]
        public void Phase_FollowsFlags()
        {
            Assert.AreEqual(VaultPhase.Sealed, ChaliceVaultState.Phase);
            ChaliceVaultState.MarkEntered();
            Assert.AreEqual(VaultPhase.Active, ChaliceVaultState.Phase);
            Assert.IsTrue(ChaliceVaultState.CanDrink);
            Assert.IsFalse(ChaliceVaultState.CanTake);
            ChaliceVaultState.MarkResolved();
            Assert.AreEqual(VaultPhase.Resolved, ChaliceVaultState.Phase);
            Assert.IsFalse(ChaliceVaultState.CanDrink);
            Assert.IsTrue(ChaliceVaultState.CanTake);
            Assert.IsTrue(ChaliceVaultState.SealGuards);
            ChaliceVaultState.MarkGuardianHostile();
            Assert.AreEqual(VaultPhase.GuardianHostile, ChaliceVaultState.Phase);
            ChaliceVaultState.MarkGuardianDefeated();
            Assert.AreEqual(VaultPhase.GuardianDefeated, ChaliceVaultState.Phase);
            Assert.IsFalse(ChaliceVaultState.SealGuards);
        }

        [Test]
        public void Fallen_IsKeptByClass_AndCleared()
        {
            ChaliceVaultState.MarkFallen(CharacterClassType.Mage);
            ChaliceVaultState.MarkFallen(CharacterClassType.Pirate);
            var fallen = new List<CharacterClassType>();
            ChaliceVaultState.GetFallen(fallen);
            CollectionAssert.AreEquivalent(new[] { CharacterClassType.Mage, CharacterClassType.Pirate }, fallen);
            ChaliceVaultState.ClearFallen();
            ChaliceVaultState.GetFallen(fallen);
            Assert.IsEmpty(fallen);
        }

        [Test]
        public void ResetAll_ClearsOnlyVaultFlags()
        {
            StoryFlags.Set("CommanderArmorWeakened");
            ChaliceVaultState.MarkEntered();
            ChaliceVaultState.RevealClue("ruby_gold");
            ChaliceVaultState.MarkRolled("ruby_gold", CharacterClassType.Warrior);
            ChaliceVaultState.ResetAll();
            Assert.AreEqual(VaultPhase.Sealed, ChaliceVaultState.Phase);
            Assert.IsFalse(ChaliceVaultState.HasClue("ruby_gold"));
            Assert.IsFalse(ChaliceVaultState.HasRolled("ruby_gold", CharacterClassType.Warrior));
            Assert.IsTrue(StoryFlags.Has("CommanderArmorWeakened"));
        }

        [Test]
        public void PassiveChecks_RollOncePerHero_AndRevealClue()
        {
            ChaliceDefinitionSO ruby = ChaliceCatalog.Find("ruby_gold");
            PlayerUnit warrior = Hero(CharacterClassType.Warrior, "Roland");
            PlayerUnit mage = Hero(CharacterClassType.Mage, "Elisa");
            var heroes = new List<PlayerUnit> { warrior, mage };
            var results = new List<ChaliceCheckResult>();

            ChalicePassiveChecks.RawRoller = () => 2; // fails DC 12 for both
            Assert.AreEqual(-1, ChalicePassiveChecks.RollAll(ruby, heroes, results));
            Assert.AreEqual(2, results.Count);
            Assert.IsFalse(ChaliceVaultState.HasClue("ruby_gold"));

            // A second inspect rolls nobody again
            ChalicePassiveChecks.RawRoller = () => 20;
            Assert.AreEqual(-1, ChalicePassiveChecks.RollAll(ruby, heroes, results));
            Assert.AreEqual(0, results.Count);
            Assert.IsFalse(ChaliceVaultState.HasClue("ruby_gold"));
        }

        [Test]
        public void PassiveChecks_SuccessRevealsClue_SkipsDeadHeroes()
        {
            ChaliceDefinitionSO clay = ChaliceCatalog.Find("clay_mug");
            PlayerUnit warrior = Hero(CharacterClassType.Warrior, "Roland");
            PlayerUnit mage = Hero(CharacterClassType.Mage, "Elisa");
            warrior.Die();
            var results = new List<ChaliceCheckResult>();

            ChalicePassiveChecks.Forced = ChalicePassiveChecks.ForcedOutcome.Pass;
            int first = ChalicePassiveChecks.RollAll(clay, new List<PlayerUnit> { warrior, mage }, results);
            Assert.AreEqual(0, first);
            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(CharacterClassType.Mage, results[0].Hero);
            Assert.AreEqual(HeroSkill.Investigation, results[0].Skill);
            Assert.IsTrue(ChaliceVaultState.HasClue("clay_mug"));
            Assert.IsFalse(ChaliceVaultState.HasRolled("clay_mug", CharacterClassType.Warrior));
            StringAssert.Contains(clay.ClueText, clay.DescribeForPlayer(true));
            Assert.AreEqual(clay.InspectText, clay.DescribeForPlayer(false));
        }

        [Test]
        public void PassiveChecks_UseBestOfTheChalicesSkills()
        {
            ChaliceDefinitionSO iron = ChaliceCatalog.Find("black_iron");
            PlayerUnit cleric = Hero(CharacterClassType.Cleric, "Maren");
            int bonus = ChalicePassiveChecks.BestBonus(cleric, iron, out HeroSkill skill);
            Assert.AreEqual(HeroSkill.Religion, skill, "The cleric is trained in Religion, not History");
            Assert.AreEqual(HeroAttributes.GetSkillBonus(cleric, HeroSkill.Religion), bonus);
        }

        [Test]
        public void VaultScene_RewardChestHolds100Gold_AndGuardianIsTheSkeletonKnight()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FoundersVaultZone.ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
            ChaliceVaultController vault = Object.FindAnyObjectByType<ChaliceVaultController>(FindObjectsInactive.Include);
            Assert.IsNotNull(vault, "the vault has its puzzle");
            Assert.IsNotNull(vault.RewardChest, "the vault has its reward chest");
            var chest = vault.RewardChest.GetComponentInChildren<World.ChestRewardInteraction>(true);
            Assert.IsNotNull(chest);
            var so = new UnityEditor.SerializedObject(chest);
            Assert.AreEqual(100, so.FindProperty("goldReward").intValue, "100 gold (Vili 2026-11-30)");
            Assert.IsNull(so.FindProperty("itemReward").objectReferenceValue, "gold only");
            Assert.IsNotNull(vault.GuardianFight);
            Assert.AreEqual(1, vault.GuardianFight.roomEnemies.Count);
            StringAssert.StartsWith("Boss_Founders_Guardian", vault.GuardianFight.roomEnemies[0].name);
        }

        [Test]
        public void ConfirmText_NamesHeroAndChalice()
        {
            Assert.AreEqual("Are you sure Sir Roland should drink from the Cracked Clay Mug?",
                ChaliceVaultTexts.ConfirmDrink("Sir Roland", "Cracked Clay Mug"));
        }
    }
}
