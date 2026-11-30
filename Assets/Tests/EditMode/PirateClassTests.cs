#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Captain Bram "Powderbeard" Vance, the playable pirate (Vili, 2026-11-30): his class data, abilities and icons,
    /// his model on PlayerHero, and the crew he travels with (Bram, Sir Roland and Elisa).
    /// </summary>
    [TestFixture]
    public class PirateClassTests
    {
        private bool hadFlag;

        [SetUp]
        public void SetUp()
        {
            hadFlag = StoryFlags.Has(PartySpawner.PirateCaptainFlag);
            StoryFlags.Remove(PartySpawner.PirateCaptainFlag);
        }

        [TearDown]
        public void TearDown()
        {
            if (hadFlag) StoryFlags.Set(PartySpawner.PirateCaptainFlag);
            else StoryFlags.Remove(PartySpawner.PirateCaptainFlag);
        }

        private static CharacterClassSO Pirate()
        {
            CharacterClassSO cls = HeroRosterSO.Find(CharacterClassType.Pirate);
            Assert.IsNotNull(cls, "Resources/HeroRoster holds the pirate");
            return cls;
        }

        [Test]
        public void Roster_HoldsCaptainBramWithFourAbilitiesAPortraitAndALevel4Ability()
        {
            CharacterClassSO cls = Pirate();
            Assert.AreEqual("Captain Bram \"Powderbeard\" Vance", cls.CharacterName);
            Assert.AreEqual(4, cls.StartingAbilities.Count);
            Assert.IsNotNull(cls.Level4Ability);
            Assert.IsNotNull(cls.CharacterPortrait, "portrait sprite");
            Assert.IsNotNull(Resources.Load<Sprite>("HeroPortraits/Pirate"), "Choose Your Hero portrait");
            CollectionAssert.AreEqual(
                new[] { "pirate_blunderbuss_blast", "pirate_grapeshot", "pirate_dirty_trick", "pirate_rum_swig" },
                cls.StartingAbilities.Select(a => a.AbilityID).ToArray());
            Assert.AreEqual("pirate_powder_keg", cls.Level4Ability.AbilityID);
            foreach (AbilitySO a in cls.StartingAbilities.Concat(new[] { cls.Level4Ability }))
            {
                Assert.IsNotNull(a.AbilityIcon, a.AbilityID + " has an icon");
                Assert.IsFalse(string.IsNullOrEmpty(a.Description), a.AbilityID + " has a description");
            }
        }

        [Test]
        public void Abilities_UseTheRulesTheirTextsPromise()
        {
            CharacterClassSO cls = Pirate();
            AbilitySO blast = cls.StartingAbilities[0], grape = cls.StartingAbilities[1], trick = cls.StartingAbilities[2], rum = cls.StartingAbilities[3];
            AbilitySO keg = cls.Level4Ability;

            Assert.AreEqual(5, blast.Range);
            Assert.AreEqual(AbilityTargetType.Area3x3, grape.TargetType);
            Assert.IsTrue(CombatRules.TryGetSave(grape, out HeroAttribute a1, out bool half1) && a1 == HeroAttribute.Dexterity && half1);
            Assert.IsTrue(CombatRules.TryGetSave(keg, out HeroAttribute a2, out bool half2) && a2 == HeroAttribute.Dexterity && half2);
            Assert.AreEqual(StatusEffectType.Blind, trick.AppliedEffect);
            Assert.AreEqual(AbilityTargetType.Self, rum.TargetType);
            Assert.IsTrue(ActionEconomy.IsBonusAction(rum), "Swig of Rum is a bonus action");
            Assert.AreEqual(StatusEffectType.Dodging, rum.AppliedEffect);
            Assert.Greater(AbilityCooldowns.GetCooldownTurns(rum), 0);
            Assert.Greater(AbilityCooldowns.GetCooldownTurns(keg), 0);
            Assert.IsTrue(ClassFeatures.IsBlunderbussBlast(blast));
        }

        [Test]
        public void ClassRules_DexterityPrimaryFeaturesAtLevels235()
        {
            Assert.AreEqual(HeroAttribute.Dexterity, HeroAttributes.GetPrimaryAttribute(CharacterClassType.Pirate));
            Assert.IsTrue(HeroAttributes.IsSaveProficient(CharacterClassType.Pirate, HeroAttribute.Dexterity));
            Assert.IsTrue(HeroAttributes.IsProficient(CharacterClassType.Pirate, HeroSkill.Acrobatics));
            Assert.AreEqual(5, PlayerUnit.HitPointsPerLevel(CharacterClassType.Pirate));
            foreach (int level in new[] { 2, 3, 5 })
            {
                StringAssert.Contains(":", ClassFeatures.FeatureAt(CharacterClassType.Pirate, level), "feature at level " + level);
            }
        }

        [Test]
        public void Crew_IsBramRolandAndElisa_WhoeverLeads()
        {
            var wanted = new List<CharacterClassType>();
            PartySpawner.WantedCompanions(CharacterClassType.Pirate, wanted);
            CollectionAssert.AreEquivalent(new[] { CharacterClassType.Warrior, CharacterClassType.Mage }, wanted);

            StoryFlags.Set(PartySpawner.PirateCaptainFlag);
            PartySpawner.WantedCompanions(CharacterClassType.Warrior, wanted);
            CollectionAssert.AreEquivalent(new[] { CharacterClassType.Pirate, CharacterClassType.Mage }, wanted, "Roland leading keeps Bram");
            Assert.AreEqual(CharacterClassType.Pirate, PartySwitch.SlotClass(0));

            StoryFlags.Remove(PartySpawner.PirateCaptainFlag);
            PartySpawner.WantedCompanions(CharacterClassType.Warrior, wanted);
            CollectionAssert.AreEquivalent(new[] { CharacterClassType.Mage, CharacterClassType.Rogue }, wanted, "the original party is unchanged");
        }

        [Test]
        public void SaveMigration_StartsThePirateWithRolandAndElisa()
        {
            var save = new PlayerSaveData { characterClass = (int)CharacterClassType.Pirate, currentLevel = 2 };
            SaveSystem.MigrateParty(save);
            CollectionAssert.AreEquivalent(
                new[] { (int)CharacterClassType.Pirate, (int)CharacterClassType.Warrior, (int)CharacterClassType.Mage },
                save.party.Select(h => h.characterClass).ToArray());
        }

        [Test]
        public void PlayerHero_CarriesBramsModelWithHisBlunderbuss()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Players/PlayerHero.prefab");
            HeroClassModels models = prefab.GetComponent<HeroClassModels>();
            Assert.IsNotNull(models);
            GameObject model = models.PirateModel;
            Assert.IsNotNull(model, "pirateModel is wired");
            Assert.IsFalse(model.activeSelf, "hidden until the pirate is chosen");
            Animator animator = model.GetComponent<Animator>();
            Assert.IsNotNull(animator);
            Assert.IsTrue(animator.avatar != null && animator.avatar.isHuman);
            Assert.IsNotNull(animator.runtimeAnimatorController);
            var ctrl = (UnityEditor.Animations.AnimatorController)animator.runtimeAnimatorController;
            foreach (string trigger in new[] { "Attack", "CastSpell", "TakeHit", "Die", "pirate_powder_keg", "pirate_dirty_trick", "pirate_rum_swig" })
            {
                Assert.IsTrue(ctrl.parameters.Any(p => p.name == trigger), "trigger " + trigger);
            }
            Assert.IsNotNull(model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Pirate_Blunderbuss"), "blunderbuss in hand");
        }
    }
}
#endif
