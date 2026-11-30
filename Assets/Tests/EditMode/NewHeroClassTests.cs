#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Editor;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The six UBC heroes made playable (Vili, 2026-11-30): Maren, Kestrel, Grisa, Fennick, Wren and Vesper have class
    /// assets in the roster, their models on PlayerHero, D&amp;D numbers, and any three heroes can make the party.
    /// </summary>
    [TestFixture]
    public class NewHeroClassTests
    {
        private List<string> savedFlags;

        [SetUp]
        public void SetUp()
        {
            savedFlags = new List<string>();
            StoryFlags.CaptureTo(savedFlags);
            PartySpawner.ClearChosenCrew();
        }

        [TearDown]
        public void TearDown()
        {
            StoryFlags.Restore(savedFlags);
        }

        [Test]
        public void Roster_HoldsAllTenHeroes_EachOnce()
        {
            HeroRosterSO roster = HeroRosterSO.Instance;
            Assert.IsNotNull(roster);
            var types = roster.Heroes.Where(h => h != null).Select(h => h.ClassType).ToList();
            CollectionAssert.AllItemsAreUnique(types);
            foreach (CharacterClassType type in System.Enum.GetValues(typeof(CharacterClassType)))
            {
                Assert.Contains(type, types, type + " is in Resources/HeroRoster");
            }
        }

        [Test]
        public void NewHeroes_HaveTheirAbilities_AndALevel4Ability()
        {
            foreach (NewHeroClassSetup.Hero hero in NewHeroClassSetup.Heroes)
            {
                CharacterClassSO cls = HeroRosterSO.Find(hero.type);
                Assert.IsNotNull(cls, hero.type.ToString());
                Assert.AreEqual(hero.displayName, cls.CharacterName);
                Assert.AreEqual(4, cls.StartingAbilities.Count, hero.type + " starting abilities");
                for (int i = 0; i < 4; i++)
                {
                    Assert.AreEqual($"Ability_{hero.abilityPrefix}_{hero.abilities[i]}", cls.StartingAbilities[i].name);
                }
                Assert.IsNotNull(cls.Level4Ability, hero.type + " level 4 ability");
                Assert.AreEqual($"Ability_{hero.abilityPrefix}_{hero.abilities[4]}", cls.Level4Ability.name);
                Assert.Greater(cls.BaseMaxHealth, 15);
                Assert.GreaterOrEqual(cls.BaseArmorClass, 12);
            }
        }

        [Test]
        public void PlayerHero_CarriesEveryNewHeroModel_HiddenAndAnimated()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Players/PlayerHero.prefab");
            HeroClassModels models = prefab.GetComponent<HeroClassModels>();
            Assert.IsNotNull(models);
            GameObject knight = models.ModelOf(CharacterClassType.Warrior);
            var seen = new HashSet<GameObject>();
            foreach (NewHeroClassSetup.Hero hero in NewHeroClassSetup.Heroes)
            {
                GameObject model = models.ModelOf(hero.type);
                Assert.IsNotNull(model, hero.type.ToString());
                Assert.AreNotEqual(knight, model, hero.type + " has its own model, not Sir Roland's");
                Assert.IsTrue(seen.Add(model));
                Assert.AreEqual(NewHeroClassSetup.ModelName(hero.type), model.name);
                Assert.IsFalse(model.activeSelf, hero.type + " hidden until chosen");
                Animator animator = model.GetComponent<Animator>();
                Assert.IsNotNull(animator, hero.type + " animator");
                Assert.IsTrue(animator.avatar != null && animator.avatar.isHuman, hero.type + " humanoid avatar");
                Assert.IsNotNull(animator.runtimeAnimatorController, hero.type + " controller");
                Assert.Greater(model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, 0, hero.type + " mesh");
                Assert.Greater(model.GetComponentsInChildren<MeshRenderer>(true).Length, 0, hero.type + " carries a weapon");
            }
        }

        [Test]
        public void NewClasses_HaveTheirOwnDnDNumbers()
        {
            Assert.AreEqual(HeroAttribute.Wisdom, HeroAttributes.GetPrimaryAttribute(CharacterClassType.Cleric));
            Assert.AreEqual(HeroAttribute.Dexterity, HeroAttributes.GetPrimaryAttribute(CharacterClassType.Ranger));
            Assert.AreEqual(HeroAttribute.Strength, HeroAttributes.GetPrimaryAttribute(CharacterClassType.Barbarian));
            Assert.AreEqual(HeroAttribute.Charisma, HeroAttributes.GetPrimaryAttribute(CharacterClassType.Bard));
            Assert.AreEqual(HeroAttribute.Wisdom, HeroAttributes.GetPrimaryAttribute(CharacterClassType.Druid));
            Assert.AreEqual(HeroAttribute.Charisma, HeroAttributes.GetPrimaryAttribute(CharacterClassType.Warlock));
            Assert.AreEqual(6, PlayerUnit.HitPointsPerLevel(CharacterClassType.Barbarian));
            Assert.AreEqual(5, PlayerUnit.HitPointsPerLevel(CharacterClassType.Cleric));
            Assert.AreEqual(4, PlayerUnit.HitPointsPerLevel(CharacterClassType.Warlock));
            Assert.IsTrue(HeroAttributes.IsProficient(CharacterClassType.Cleric, HeroSkill.Medicine));
            Assert.IsTrue(HeroAttributes.IsProficient(CharacterClassType.Ranger, HeroSkill.Survival));
            Assert.IsTrue(HeroAttributes.IsProficient(CharacterClassType.Bard, HeroSkill.Performance));
            Assert.IsTrue(HeroAttributes.IsSaveProficient(CharacterClassType.Barbarian, HeroAttribute.Constitution));
            Assert.IsTrue(HeroAttributes.IsSaveProficient(CharacterClassType.Druid, HeroAttribute.Wisdom));
        }

        [Test]
        public void ChosenCrew_IsTheParty_InPickOrder_WhoeverLeads()
        {
            PartySpawner.SetChosenCrew(CharacterClassType.Cleric, new[] { CharacterClassType.Barbarian, CharacterClassType.Rogue });
            Assert.IsTrue(PartySpawner.HasChosenCrew);
            CollectionAssert.AreEqual(new[] { CharacterClassType.Cleric, CharacterClassType.Barbarian, CharacterClassType.Rogue }, PartySpawner.Members);
            Assert.AreEqual(CharacterClassType.Barbarian, PartySwitch.SlotClass(1));

            var wanted = new List<CharacterClassType>();
            PartySpawner.WantedCompanions(CharacterClassType.Barbarian, wanted);
            CollectionAssert.AreEqual(new[] { CharacterClassType.Cleric, CharacterClassType.Rogue }, wanted, "Grisa leading keeps Maren and Sylvaine");

            PartySpawner.ClearChosenCrew();
            Assert.IsFalse(PartySpawner.HasChosenCrew);
            PartySpawner.WantedCompanions(CharacterClassType.Warrior, wanted);
            CollectionAssert.AreEqual(new[] { CharacterClassType.Mage, CharacterClassType.Rogue }, wanted, "the original party is back");
        }

        [Test]
        public void ChosenCrew_SkipsDuplicates_AndFillsUpFromTheDefaultCrew()
        {
            PartySpawner.SetChosenCrew(CharacterClassType.Warlock, new[] { CharacterClassType.Warlock });
            CollectionAssert.AreEqual(new[] { CharacterClassType.Warlock, CharacterClassType.Warrior, CharacterClassType.Mage }, PartySpawner.Members);
            CollectionAssert.AreEqual(new[] { CharacterClassType.Druid, CharacterClassType.Warrior, CharacterClassType.Mage }, PartySpawner.MembersFor(CharacterClassType.Druid));
        }
    }
}
#endif
