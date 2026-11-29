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
    /// <summary>
    /// Party phase 2 (Vili, 2026-11-29): companions are runtime clones of the scene's hero with their own class and
    /// progression store; the leader is never a companion unless chosen; the roster holds every class.
    /// </summary>
    [TestFixture]
    public class PartyCompanionTests
    {
        private readonly List<Object> created = new List<Object>();
        private PlayerDataSO previousSession;
        private PlayerDataSO sessionData;

        [SetUp]
        public void SetUp()
        {
            Party.Clear();
            previousSession = PlayerDataSO.Session;
            sessionData = ScriptableObject.CreateInstance<PlayerDataSO>();
            created.Add(sessionData);
            PlayerDataSO.Session = sessionData;
            PlayerDataSO.ClearCompanionData();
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

        private CharacterClassSO MakeClass(CharacterClassType type, int hp)
        {
            CharacterClassSO cls = ScriptableObject.CreateInstance<CharacterClassSO>();
            cls.Initialize(type, type + " hero", "Test", hp, 12, 4, 3, new List<AbilitySO>());
            created.Add(cls);
            return cls;
        }

        private PlayerUnit MakeHero(string name)
        {
            GameObject go = new GameObject(name);
            created.Add(go);
            go.AddComponent<StatusEffectController>();
            PlayerUnit unit = go.AddComponent<PlayerUnit>();
            // Edit Mode does not run Awake for AddComponent; run it like the engine would (health reporting)
            typeof(PlayerUnit).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                .Invoke(unit, null);
            return unit;
        }

        [Test]
        public void HeroRoster_InResources_HoldsTheThreeOriginalHeroes()
        {
            HeroRosterSO roster = HeroRosterSO.Instance;
            Assert.IsNotNull(roster, "Resources/HeroRoster exists");
            Assert.AreEqual(CharacterClassType.Warrior, roster.ClassFor(CharacterClassType.Warrior).ClassType);
            Assert.AreEqual(CharacterClassType.Mage, roster.ClassFor(CharacterClassType.Mage).ClassType);
            Assert.AreEqual(CharacterClassType.Rogue, roster.ClassFor(CharacterClassType.Rogue).ClassType);
            Assert.AreEqual("Sir Roland the Brave", HeroRosterSO.Find(CharacterClassType.Warrior).CharacterName);
            Assert.AreEqual("Scholar Elisa Star-Eye", HeroRosterSO.Find(CharacterClassType.Mage).CharacterName);
        }

        [Test]
        public void WantedCompanions_AreTheTwoOriginalHeroesWhoDoNotLead()
        {
            var wanted = new List<CharacterClassType>();
            PartySpawner.WantedCompanions(CharacterClassType.Mage, wanted);
            Assert.AreEqual(new[] { CharacterClassType.Warrior, CharacterClassType.Rogue }, wanted);
            PartySpawner.WantedCompanions(CharacterClassType.Warrior, wanted);
            Assert.AreEqual(new[] { CharacterClassType.Mage, CharacterClassType.Rogue }, wanted);
            PartySpawner.WantedCompanions(CharacterClassType.Rogue, wanted);
            Assert.AreEqual(new[] { CharacterClassType.Warrior, CharacterClassType.Mage }, wanted);
        }

        [Test]
        public void Companion_UsesItsOwnStore_NeverTheLeadersSession()
        {
            CharacterClassSO warrior = MakeClass(CharacterClassType.Warrior, 30);
            CharacterClassSO mage = MakeClass(CharacterClassType.Mage, 20);
            sessionData.SelectedClass = warrior;
            sessionData.CurrentLevel = 1;

            PlayerDataSO mageData = PlayerDataSO.CompanionData(CharacterClassType.Mage);
            mageData.SelectedClass = mage;
            mageData.CurrentLevel = 3;

            PlayerUnit companion = MakeHero("Companion_Mage");
            companion.MakeCompanion(mageData);
            companion.InitializeUnit();

            Assert.IsTrue(companion.IsCompanion);
            Assert.AreSame(mageData, companion.OwnProgression);
            Assert.AreEqual(CharacterClassType.Mage, companion.CharacterClass.ClassType, "the companion takes its store's class");
            Assert.AreEqual(3, companion.Level, "and its store's level");
            Assert.AreSame(warrior, sessionData.SelectedClass, "the leader's session keeps the leader's class");
            Assert.AreEqual(1, sessionData.CurrentLevel);

            // Damage reported by the companion lands in its own store
            companion.SetCurrentHP(5);
            Assert.AreEqual(5, mageData.CurrentHP);
            Assert.AreEqual(-1, sessionData.CurrentHP);

            // A replaced (thrown away) store never makes the companion fall back to the session
            PlayerDataSO.ClearCompanionData();
            Assert.IsTrue(companion.IsCompanion);
            Assert.AreNotSame(sessionData, companion.OwnProgression);
        }

        [Test]
        public void SceneHero_StillUsesTheSession()
        {
            CharacterClassSO rogue = MakeClass(CharacterClassType.Rogue, 25);
            PlayerUnit hero = MakeHero("Hero");
            hero.SetCharacterClass(rogue);

            Assert.IsFalse(hero.IsCompanion);
            Assert.AreSame(sessionData, hero.OwnProgression);
            Assert.AreSame(rogue, sessionData.SelectedClass);
        }

        [Test]
        public void Leader_IsNeverACompanion_UnlessChosen()
        {
            PlayerUnit companion = MakeHero("Companion");
            companion.MakeCompanion(PlayerDataSO.CompanionData(CharacterClassType.Mage));
            Party.Register(companion);

            Assert.IsNull(Party.Leader, "a companion alone does not lead");
            Assert.IsNull(Party.LeaderIncludingInactive);

            PlayerUnit hero = MakeHero("Hero");
            Party.Register(hero);
            Assert.AreSame(hero, Party.Leader);
            Assert.AreEqual(2, Party.Members.Count);

            hero.gameObject.SetActive(false);
            Assert.IsNull(Party.Leader, "a fallen scene hero is not replaced by a companion");
            Assert.AreSame(hero, Party.LeaderIncludingInactive, "the defeat screen still finds the fallen hero");

            Party.SetLeader(companion);
            Assert.AreSame(companion, Party.Leader, "a chosen companion leads");
        }

        [Test]
        public void SlotPositions_FormATriangleBehindTheLeader()
        {
            PlayerUnit leader = MakeHero("Leader");
            leader.transform.SetPositionAndRotation(new Vector3(10f, 0f, 5f), Quaternion.identity);

            GameObject a = new GameObject("FollowerA");
            created.Add(a);
            a.AddComponent<CharacterController>();
            a.AddComponent<PlayerExplorationMovement>();
            CompanionFollower left = a.AddComponent<CompanionFollower>();
            left.SlotIndex = 0;

            Vector3 slot0 = left.SlotPosition(leader);
            left.SlotIndex = 1;
            Vector3 slot1 = left.SlotPosition(leader);

            Assert.AreEqual(10f - CompanionFollower.SideDistance, slot0.x, 0.001f);
            Assert.AreEqual(5f - CompanionFollower.BehindDistance, slot0.z, 0.001f);
            Assert.AreEqual(10f + CompanionFollower.SideDistance, slot1.x, 0.001f);
            Assert.AreEqual(5f - CompanionFollower.BehindDistance, slot1.z, 0.001f);

            // Turned to face +x, "behind" is -x
            leader.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Vector3 turned = left.SlotPosition(leader);
            Assert.AreEqual(10f - CompanionFollower.BehindDistance, turned.x, 0.001f);
        }
    }
}
#endif
