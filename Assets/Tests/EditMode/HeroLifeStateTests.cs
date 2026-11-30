#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// BG3 death rules (Vili, 2026-11-30): a hero at 0 HP lies downed until helped or healed, three failed death
    /// saves kill for good, only a revival brings the dead back, and the state is saved with each hero.
    /// </summary>
    [TestFixture]
    public class HeroLifeStateTests
    {
        private readonly List<Object> created = new List<Object>();
        private PlayerDataSO previousSession;

        [SetUp]
        public void SetUp()
        {
            Party.Clear();
            previousSession = PlayerDataSO.Session;
            PlayerDataSO session = ScriptableObject.CreateInstance<PlayerDataSO>();
            created.Add(session);
            PlayerDataSO.Session = session;
        }

        [TearDown]
        public void TearDown()
        {
            Party.Clear();
            PlayerDataSO.ClearCompanionData();
            PlayerDataSO.Session = previousSession;
            for (int i = created.Count - 1; i >= 0; i--)
            {
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            }
            created.Clear();
        }

        private PlayerUnit Hero(string asset, bool companion)
        {
            GameObject go = new GameObject(asset);
            created.Add(go);
            go.AddComponent<StatusEffectController>();
            PlayerUnit hero = go.AddComponent<PlayerUnit>();
            CharacterClassSO cls = AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/" + asset + ".asset");
            Assert.IsNotNull(cls, asset);
            if (companion)
            {
                PlayerDataSO data = PlayerDataSO.CompanionData(cls.ClassType);
                data.SelectedClass = cls;
                hero.MakeCompanion(data);
                hero.InitializeUnit();
            }
            else
            {
                hero.SetCharacterClass(cls);
            }
            return hero;
        }

        [Test]
        public void FallingOutsideAFight_LeavesTheHeroDowned_StableAndOnScreen()
        {
            PlayerUnit elisa = Hero("Character_Mage_Elira", true);
            elisa.Die();
            Assert.IsTrue(elisa.IsDowned);
            Assert.IsTrue(elisa.IsStable, "no fight, no death saves");
            Assert.IsFalse(elisa.IsAlive);
            Assert.IsFalse(elisa.IsDead);
            Assert.IsTrue(elisa.gameObject.activeSelf, "a downed hero lies where they fell");
            Assert.AreEqual(HeroLifeState.Downed, elisa.OwnProgression.LifeState, "the state goes into the hero's store");
        }

        [Test]
        public void ThreeFailedDeathSaves_KillForGood_AndHideTheHero()
        {
            PlayerUnit elisa = Hero("Character_Mage_Elira", true);
            elisa.Die();
            elisa.AddDeathSaveFailures(1);
            Assert.IsTrue(elisa.IsDowned, "one failure");
            Assert.IsFalse(elisa.IsStable, "a hit restarts the rolling");
            elisa.AddDeathSaveFailures(2);
            Assert.IsTrue(elisa.IsDead);
            Assert.IsFalse(elisa.IsDowned);
            Assert.IsFalse(elisa.gameObject.activeSelf, "the dead leave the field");
            Assert.AreEqual(HeroLifeState.Dead, elisa.OwnProgression.LifeState);
        }

        [Test]
        public void BlowsOnADownedHero_CountAsFailures_ACriticalAsTwo()
        {
            PlayerUnit elisa = Hero("Character_Mage_Elira", true);
            elisa.Die();
            elisa.TakeDamage(5);
            Assert.AreEqual(1, elisa.DeathSaveFailures);
            elisa.TakeDamage(5, true);
            Assert.IsTrue(elisa.IsDead, "1 + 2 failures");
        }

        [Test]
        public void HealingADownedHero_GetsThemUp()
        {
            PlayerUnit elisa = Hero("Character_Mage_Elira", true);
            elisa.Die();
            elisa.Heal(6);
            Assert.IsTrue(elisa.IsAlive);
            Assert.IsFalse(elisa.IsDowned);
            Assert.AreEqual(6, elisa.CurrentHP);
            Assert.AreEqual(HeroLifeState.Up, elisa.OwnProgression.LifeState);
        }

        [Test]
        public void HealingCannotRaiseTheDead_OnlyARevivalCan()
        {
            PlayerUnit elisa = Hero("Character_Mage_Elira", true);
            elisa.KillOutright();
            Assert.IsTrue(elisa.IsDead);
            elisa.Heal(10);
            Assert.IsTrue(elisa.IsDead, "a potion does nothing for the dead");
            Assert.IsFalse(elisa.GetUpFromDowned(), "nor does Help");
            Assert.IsTrue(elisa.ReviveFromDeath());
            Assert.IsFalse(elisa.IsDead);
            Assert.IsTrue(elisa.IsAlive);
            Assert.AreEqual(PlayerUnit.HelpUpHP, elisa.CurrentHP);
            Assert.IsTrue(elisa.gameObject.activeSelf);
        }

        [Test]
        public void KillOutright_IgnoresDeathsDoorAndDowned()
        {
            PlayerUnit sylvaine = Hero("Character_Rogue_Corvo", true);
            sylvaine.KillOutright();
            Assert.IsTrue(sylvaine.IsDead);
            Assert.IsFalse(sylvaine.IsDowned);
            Assert.AreEqual(HeroLifeState.Dead, sylvaine.LifeState);

            PlayerUnit elisa = Hero("Character_Mage_Elira", true);
            elisa.Die();
            elisa.KillOutright();
            Assert.IsTrue(elisa.IsDead, "a downed hero can be killed outright too");
        }

        [Test]
        public void ASpawnedCompanion_ComesBackInTheSavedState()
        {
            PlayerDataSO data = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            data.LifeState = HeroLifeState.Dead;
            PlayerUnit elisa = Hero("Character_Mage_Elira", true);
            Assert.IsTrue(elisa.IsDead, "a zone change does not wake the dead");
            Assert.IsFalse(elisa.gameObject.activeSelf);

            PlayerDataSO rogue = PlayerDataSO.CompanionData(CharacterClassType.Rogue);
            rogue.LifeState = HeroLifeState.Downed;
            PlayerUnit sylvaine = Hero("Character_Rogue_Corvo", true);
            Assert.IsTrue(sylvaine.IsDowned);
            Assert.IsTrue(sylvaine.IsStable);
            Assert.IsTrue(sylvaine.gameObject.activeSelf);
        }

        [Test]
        public void ADeadLeader_IsNeverHidden_ButLiesDowned()
        {
            PlayerDataSO.Session.LifeState = HeroLifeState.Dead;
            PlayerUnit roland = Hero("Character_Warrior_SirRoland", false);
            Assert.IsTrue(roland.IsDowned, "the scene's hero lies downed until control moves on");
            Assert.IsTrue(roland.gameObject.activeSelf);
        }

        [Test]
        public void HeroSaveData_KeepsDownedAndDead()
        {
            PlayerDataSO store = ScriptableObject.CreateInstance<PlayerDataSO>();
            created.Add(store);
            store.LifeState = HeroLifeState.Dead;
            HeroSaveData entry = HeroSaveData.From(store, (int)CharacterClassType.Rogue);
            Assert.IsTrue(entry.dead);
            Assert.AreEqual(HeroLifeState.Dead, entry.LifeState);

            PlayerDataSO back = ScriptableObject.CreateInstance<PlayerDataSO>();
            created.Add(back);
            entry.ApplyTo(back);
            Assert.AreEqual(HeroLifeState.Dead, back.LifeState);

            store.LifeState = HeroLifeState.Downed;
            entry = HeroSaveData.From(store, (int)CharacterClassType.Rogue);
            Assert.IsTrue(entry.downed);
            Assert.IsFalse(entry.dead);
            Assert.AreEqual(HeroLifeState.Downed, entry.LifeState);
        }

        [Test]
        public void TheAutosave_HasItsOwnSlot()
        {
            Assert.AreNotEqual(SaveSystem.ManualSaveKey, SaveSystem.AutosaveKey);
            StringAssert.StartsWith(SaveSystem.ManualSaveKey, SaveSystem.AutosaveKey);
            Assert.AreEqual(7, PlayerSaveData.CurrentVersion);
        }
    }
}
#endif
