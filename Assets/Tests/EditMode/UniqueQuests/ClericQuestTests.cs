using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>The cleric's quest, The Restless Chapel Yard (2026-12-03): epitaph/rite table, advantage rule, crypt opening, giver gate.</summary>
    public class ClericQuestTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            StoryFlags.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = spawned.Count - 1; i >= 0; i--)
            {
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            StoryFlags.Clear();
        }

        [Test]
        public void Graves_EachWaitForADifferentRite_HintedByTheEpitaph()
        {
            Assert.AreEqual(ClericRites.GraveCount, ClericRites.Graves.Length);
            HashSet<ClericRites.Rite> wishes = new HashSet<ClericRites.Rite>();
            string[] hints = { "dawn", "moat", "fire", "bells" };
            for (int g = 0; g < ClericRites.Graves.Length; g++)
            {
                ClericRites.Grave grave = ClericRites.Graves[g];
                Assert.IsFalse(string.IsNullOrEmpty(grave.Name));
                Assert.IsTrue(wishes.Add(grave.Wish), "each grave wants its own rite");
                StringAssert.Contains(hints[(int)grave.Wish], grave.Epitaph.ToLowerInvariant(), "the epitaph hints at " + ClericRites.RiteName(grave.Wish));
            }
        }

        [Test]
        public void RightRite_OrARetryAfterFailure_HasAdvantage()
        {
            for (int g = 1; g <= ClericRites.GraveCount; g++)
            {
                ClericRites.Rite right = ClericRites.Graves[g - 1].Wish;
                ClericRites.Rite wrong = (ClericRites.Rite)(((int)right + 1) % 4);
                Assert.IsTrue(ClericRites.IsRightRite(g, right));
                Assert.IsFalse(ClericRites.IsRightRite(g, wrong));
                Assert.AreEqual(AdvantageType.Advantage, ClericRites.AdvantageFor(g, right, false));
                Assert.AreEqual(AdvantageType.None, ClericRites.AdvantageFor(g, wrong, false), "a wrong rite rolls flat");
                Assert.AreEqual(AdvantageType.Advantage, ClericRites.AdvantageFor(g, wrong, true), "the spirit is listening after a failure");
            }
            Assert.AreEqual(12, ClericRites.RiteDC);
        }

        [Test]
        public void LayingTheLastGrave_OpensTheCryptAndShowsTheChest()
        {
            GameObject chest = Track(new GameObject("Chest"));
            ClericChapelYard yard = Track(new GameObject("Yard")).AddComponent<ClericChapelYard>();
            yard.Chest = chest;
            chest.SetActive(false);

            for (int g = 1; g <= 3; g++) StoryFlags.Set(ClericRites.LaidFlag(g));
            Assert.IsFalse(ClericRites.AllLaid());

            ClericGrave last = Track(new GameObject("Grave_4")).AddComponent<ClericGrave>();
            last.GraveNumber = 4;
            last.Yard = yard;
            last.Lay();

            Assert.IsTrue(last.IsLaid);
            Assert.IsTrue(ClericRites.AllLaid());
            Assert.IsTrue(StoryFlags.Has(ClericRites.BlessedFlag));
            Assert.IsTrue(yard.IsOpen);
            Assert.IsTrue(chest.activeSelf);
        }

        [Test]
        public void ClericQuest_IsOfferedByOthelia_InTheRealGame()
        {
            PlayerUnit cleric = CreateHero(CharacterClassType.Cleric, "Sister Maren");
            List<DialogueNodeSO> nodes = new List<DialogueNodeSO>();
            try
            {
                Assert.AreEqual(CharacterClassType.Cleric, cleric.CharacterClass.ClassType);
                // Since the map expansion (2026-12-03) the quest needs no test scene switch
                Assert.IsNotNull(ClassQuestDialogues.BuildOption("Othelia", cleric, nodes));
                Assert.IsNotNull(ClassQuestDialogues.BuildOption("Elder Othelia", cleric, nodes));
                Assert.IsNull(ClassQuestDialogues.BuildOption("Baldur", cleric, nodes), "only Othelia gives it");
            }
            finally
            {
                for (int i = 0; i < nodes.Count; i++) if (nodes[i] != null) Object.DestroyImmediate(nodes[i]);
            }
        }

        private PlayerUnit CreateHero(CharacterClassType type, string name)
        {
            GameObject go = Track(new GameObject("Hero_" + type));
            go.AddComponent<StatusEffectController>();
            PlayerUnit hero = go.AddComponent<PlayerUnit>();
            hero.InitializeUnit();
            CharacterClassSO cls = Track(ScriptableObject.CreateInstance<CharacterClassSO>());
            cls.Initialize(type, name, "Test", 24, 13, 4, 3, new List<AbilitySO> { Track(ScriptableObject.CreateInstance<AbilitySO>()) });
            hero.SetCharacterClass(cls);
            return hero;
        }

        private T Track<T>(T obj) where T : Object
        {
            spawned.Add(obj);
            return obj;
        }
    }
}
