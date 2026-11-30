#if UNITY_EDITOR
using System.Collections.Generic;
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
    /// BG3 rests (Vili, 2026-11-30): two short rests heal half, a long rest heals fully and gives them back, a rest
    /// gets the downed up, the dead stay dead, and shrines are waypoints that remember being found.
    /// </summary>
    [TestFixture]
    public class PartyRestTests
    {
        private readonly List<Object> created = new List<Object>();
        private readonly List<string> previousFlags = new List<string>();
        private PlayerDataSO previousSession;

        [SetUp]
        public void SetUp()
        {
            Party.Clear();
            StoryFlags.CaptureTo(previousFlags);
            StoryFlags.Clear();
            previousSession = PlayerDataSO.Session;
            PlayerDataSO session = ScriptableObject.CreateInstance<PlayerDataSO>();
            created.Add(session);
            PlayerDataSO.Session = session;

            // A fight left running by an earlier test would block resting
            if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) TurnManager.Instance.EndCombat(false);
            if (GameManager.Instance != null) GameManager.Instance.SetMode(GamePlayMode.Exploration);
        }

        [TearDown]
        public void TearDown()
        {
            Party.Clear();
            PlayerDataSO.ClearCompanionData();
            PlayerDataSO.Session = previousSession;
            StoryFlags.Restore(previousFlags);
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
            Party.Register(hero);
            return hero;
        }

        [Test]
        public void TwoShortRests_HealHalf_AndGetTheDownedUp()
        {
            PlayerUnit roland = Hero("Character_Warrior_SirRoland", false);
            PlayerUnit elisa = Hero("Character_Mage_Elira", true);
            roland.SetCurrentHP(1);
            elisa.Die();
            Assert.IsTrue(elisa.IsDowned);

            Assert.AreEqual(PartyRest.MaxShortRests, PartyRest.ShortRestsLeft);
            Assert.IsTrue(PartyRest.ShortRest(out _));
            Assert.AreEqual(Mathf.Min(roland.MaxHP, 1 + Mathf.CeilToInt(roland.MaxHP * 0.5f)), roland.CurrentHP);
            Assert.IsFalse(elisa.IsDowned, "a rest gets the downed up");
            Assert.AreEqual(Mathf.CeilToInt(elisa.MaxHP * 0.5f), elisa.CurrentHP);
            Assert.AreEqual(1, PartyRest.ShortRestsLeft);

            Assert.IsTrue(PartyRest.ShortRest(out _));
            Assert.AreEqual(0, PartyRest.ShortRestsLeft);
            Assert.IsFalse(PartyRest.ShortRest(out string message), "no third short rest");
            StringAssert.Contains("long rest", message);
        }

        [Test]
        public void LongRest_HealsFully_GivesShortRestsBack_ButNotTheDead()
        {
            PlayerUnit roland = Hero("Character_Warrior_SirRoland", false);
            PlayerUnit sylvaine = Hero("Character_Rogue_Corvo", true);
            roland.SetCurrentHP(3);
            sylvaine.KillOutright();
            PartyRest.ShortRest(out _);

            Assert.IsTrue(PartyRest.LongRest(out string message, free: true));
            Assert.AreEqual(roland.MaxHP, roland.CurrentHP);
            Assert.AreEqual(PartyRest.MaxShortRests, PartyRest.ShortRestsLeft);
            Assert.IsTrue(sylvaine.IsDead, "a long rest does not raise the dead");
            StringAssert.Contains("Revivify", message);
            Assert.AreSame(sylvaine, PartyRest.FirstDead());
        }

        [Test]
        public void LongRest_WithoutSupplies_IsRefused()
        {
            Hero("Character_Warrior_SirRoland", false);
            Assert.IsFalse(PartyRest.LongRest(out string message));
            StringAssert.Contains("camp supplies", message);
        }

        [Test]
        public void Shrines_RememberBeingFound()
        {
            Assert.IsFalse(SavePoint.IsDiscovered("Zone_2_ForestPath"));
            StoryFlags.Set(SavePoint.DiscoveredFlagPrefix + "Zone_5_CastleHall");
            StoryFlags.Set(SavePoint.DiscoveredFlagPrefix + "Zone_2_ForestPath");
            var found = new List<string>();
            SavePoint.GetDiscovered(found);
            CollectionAssert.AreEqual(new[] { "Zone_2_ForestPath", "Zone_5_CastleHall" }, found, "in map (build) order");
            Assert.AreEqual("Whispering Woods", SavePoint.ZoneName("Zone_2_ForestPath"));
        }
    }
}
#endif
