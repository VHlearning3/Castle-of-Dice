#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Party phase 3 (Vili, 2026-11-29): taking control of another hero trades the two heroes' own progression
    /// between the session and the companion store; the party's gold stays put.
    /// </summary>
    [TestFixture]
    public class PartySwitchTests
    {
        private readonly List<Object> created = new List<Object>();
        private PlayerDataSO previousSession;
        private PlayerDataSO sessionData;

        [SetUp]
        public void SetUp()
        {
            previousSession = PlayerDataSO.Session;
            sessionData = ScriptableObject.CreateInstance<PlayerDataSO>();
            created.Add(sessionData);
            PlayerDataSO.Session = sessionData;
            PlayerDataSO.ClearCompanionData();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerDataSO.ClearCompanionData();
            PlayerDataSO.Session = previousSession;
            foreach (Object o in created)
            {
                if (o != null) Object.DestroyImmediate(o);
            }
            created.Clear();
        }

        private CharacterClassSO MakeClass(CharacterClassType type)
        {
            CharacterClassSO cls = ScriptableObject.CreateInstance<CharacterClassSO>();
            cls.Initialize(type, type + " hero", "Test", 20, 12, 4, 3, new List<AbilitySO>());
            created.Add(cls);
            return cls;
        }

        [Test]
        public void SwapLeaderWith_TradesTheHeroesOwnProgression_AndKeepsTheGold()
        {
            CharacterClassSO warrior = MakeClass(CharacterClassType.Warrior);
            CharacterClassSO mage = MakeClass(CharacterClassType.Mage);
            sessionData.SelectedClass = warrior;
            sessionData.CurrentLevel = 2;
            sessionData.Experience = 120;
            sessionData.WeaponDamageBonus = 1;
            sessionData.CurrentHP = 21;
            sessionData.RegisterUpgradedAbility(0);
            sessionData.Gold = 55;
            sessionData.ScrapMetal = 7;

            PlayerDataSO mageStore = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            mageStore.SelectedClass = mage;
            mageStore.CurrentLevel = 3;
            mageStore.Experience = 450;
            mageStore.HasTough = true;
            mageStore.CurrentHP = 9;

            PlayerDataSO returned = PlayerDataSO.SwapLeaderWith(CharacterClassType.Mage);

            Assert.AreSame(mageStore, returned, "the companion keeps the same store object, now holding the old leader");
            Assert.AreSame(mage, sessionData.SelectedClass);
            Assert.AreEqual(CharacterClassType.Mage, sessionData.HeroClassType);
            Assert.AreEqual(3, sessionData.CurrentLevel);
            Assert.AreEqual(450, sessionData.Experience);
            Assert.IsTrue(sessionData.HasTough);
            Assert.AreEqual(9, sessionData.CurrentHP);
            Assert.AreEqual(0, sessionData.WeaponDamageBonus);
            Assert.IsEmpty(sessionData.UpgradedAbilityIndices);
            Assert.AreEqual(55, sessionData.Gold, "gold stays with the party");
            Assert.AreEqual(7, sessionData.ScrapMetal);

            Assert.AreSame(warrior, mageStore.SelectedClass);
            Assert.AreEqual(CharacterClassType.Warrior, mageStore.HeroClassType);
            Assert.AreEqual(2, mageStore.CurrentLevel);
            Assert.AreEqual(120, mageStore.Experience);
            Assert.AreEqual(1, mageStore.WeaponDamageBonus);
            Assert.AreEqual(21, mageStore.CurrentHP);
            Assert.AreEqual(new[] { 0 }, mageStore.UpgradedAbilityIndices);

            Assert.IsTrue(PlayerDataSO.HasCompanionData(CharacterClassType.Warrior));
            Assert.IsFalse(PlayerDataSO.HasCompanionData(CharacterClassType.Mage), "the new leader reads the session");
            Assert.AreSame(mageStore, PlayerDataSO.CompanionData(CharacterClassType.Warrior));
            Assert.AreSame(sessionData, PlayerDataSO.ForClass(CharacterClassType.Mage));

            // And back again: everything returns where it was
            PlayerDataSO.SwapLeaderWith(CharacterClassType.Warrior);
            Assert.AreSame(warrior, sessionData.SelectedClass);
            Assert.AreEqual(2, sessionData.CurrentLevel);
            Assert.AreEqual(21, sessionData.CurrentHP);
            Assert.AreEqual(3, PlayerDataSO.CompanionData(CharacterClassType.Mage).CurrentLevel);
            Assert.AreEqual(55, sessionData.Gold);
        }

        [Test]
        public void SwapLeaderWith_ACompanionThatIsNotThere_ChangesNothing()
        {
            sessionData.SelectedClass = MakeClass(CharacterClassType.Warrior);
            sessionData.CurrentLevel = 2;

            Assert.IsNull(PlayerDataSO.SwapLeaderWith(CharacterClassType.Rogue));
            Assert.IsNull(PlayerDataSO.SwapLeaderWith(CharacterClassType.Warrior), "the leader cannot swap with itself");
            Assert.AreEqual(CharacterClassType.Warrior, sessionData.HeroClassType);
            Assert.AreEqual(2, sessionData.CurrentLevel);
        }

        [Test]
        public void ShortNames_ForThePartyButtons()
        {
            Assert.AreEqual("Roland", CharacterSheetUI.ShortName("Sir Roland the Brave"));
            Assert.AreEqual("Elisa", CharacterSheetUI.ShortName("Scholar Elisa Star-Eye"));
            Assert.AreEqual("Sylvaine", CharacterSheetUI.ShortName("Sylvaine the Veiled"));
            Assert.AreEqual(string.Empty, CharacterSheetUI.ShortName(null));
        }

        [Test]
        public void PartySlots_AreRolandElisaSylvaine()
        {
            Assert.AreEqual(CharacterClassType.Warrior, World.PartySwitch.SlotClass(0));
            Assert.AreEqual(CharacterClassType.Mage, World.PartySwitch.SlotClass(1));
            Assert.AreEqual(CharacterClassType.Rogue, World.PartySwitch.SlotClass(2));
        }
    }
}
#endif
