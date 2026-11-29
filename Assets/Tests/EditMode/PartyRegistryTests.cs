#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Party phase 0 (Vili, 2026-11-29): the Party registry answers "who is the hero" the same way the old
    /// FindAnyObjectByType&lt;PlayerUnit&gt;() search did, and gameplay code no longer searches the scene itself.
    /// </summary>
    [TestFixture]
    public class PartyRegistryTests
    {
        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            Party.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            Party.Clear();
        }

        private PlayerUnit MakeHero(string name, CharacterClassType type)
        {
            GameObject go = new GameObject(name);
            spawned.Add(go);
            go.AddComponent<StatusEffectController>();
            PlayerUnit hero = go.AddComponent<PlayerUnit>();
            CharacterClassSO cls = ScriptableObject.CreateInstance<CharacterClassSO>();
            cls.Initialize(type, name, "Test", 20, 12, 4, 3, new List<AbilitySO>());
            hero.SetCharacterClass(cls);
            return hero;
        }

        [Test]
        public void Leader_WithNothingRegistered_FallsBackToSceneSearch()
        {
            PlayerUnit hero = MakeHero("Solo", CharacterClassType.Warrior);

            Assert.That(Party.Leader, Is.SameAs(hero));
            Assert.That(Party.Members.Count, Is.EqualTo(1));
            Assert.That(Party.Contains(CharacterClassType.Warrior), Is.True);
            Assert.That(Party.Contains(CharacterClassType.Mage), Is.False);
        }

        [Test]
        public void Leader_WithNoHero_IsNull()
        {
            Assert.That(Party.Leader, Is.Null);
            Assert.That(Party.LeaderIncludingInactive, Is.Null);
            Assert.That(Party.Members.Count, Is.EqualTo(0));
        }

        [Test]
        public void Leader_IsFirstActiveRegisteredHero_UntilAnotherIsChosen()
        {
            PlayerUnit roland = MakeHero("Roland", CharacterClassType.Warrior);
            PlayerUnit elisa = MakeHero("Elisa", CharacterClassType.Mage);
            Party.Register(roland);
            Party.Register(elisa);

            Assert.That(Party.Leader, Is.SameAs(roland));
            Assert.That(Party.Members, Is.EqualTo(new[] { roland, elisa }));

            PlayerUnit seenPrevious = null, seenCurrent = null;
            int calls = 0;
            System.Action<PlayerUnit, PlayerUnit> handler = (p, c) => { seenPrevious = p; seenCurrent = c; calls++; };
            Party.OnLeaderChanged += handler;
            try
            {
                Party.SetLeader(elisa);
                Party.SetLeader(elisa);
            }
            finally
            {
                Party.OnLeaderChanged -= handler;
            }

            Assert.That(Party.Leader, Is.SameAs(elisa));
            Assert.That(Party.IsLeader(elisa), Is.True);
            Assert.That(Party.IsLeader(roland), Is.False);
            Assert.That(calls, Is.EqualTo(1), "Choosing the same leader again raises no event.");
            Assert.That(seenPrevious, Is.SameAs(roland));
            Assert.That(seenCurrent, Is.SameAs(elisa));
        }

        [Test]
        public void InactiveLeader_IsSkipped_ButFoundIncludingInactive()
        {
            PlayerUnit roland = MakeHero("Roland", CharacterClassType.Warrior);
            PlayerUnit sylvaine = MakeHero("Sylvaine", CharacterClassType.Rogue);
            Party.Register(roland);
            Party.Register(sylvaine);
            Party.SetLeader(roland);

            roland.gameObject.SetActive(false);

            Assert.That(Party.Leader, Is.SameAs(sylvaine), "A fallen (deactivated) leader hands control to an active hero.");
            Assert.That(Party.Members, Is.EqualTo(new[] { sylvaine }));

            sylvaine.gameObject.SetActive(false);
            Assert.That(Party.Leader, Is.Null);
            Assert.That(Party.LeaderIncludingInactive, Is.SameAs(roland));
        }

        [Test]
        public void SoloInactiveHero_FoundOnlyIncludingInactive_LikeTheOldSearch()
        {
            PlayerUnit hero = MakeHero("Solo", CharacterClassType.Mage);
            hero.gameObject.SetActive(false);

            Assert.That(Party.Leader, Is.Null);
            Assert.That(Party.LeaderIncludingInactive, Is.SameAs(hero));
        }

        [Test]
        public void DestroyedHero_LeavesTheRegistry()
        {
            PlayerUnit roland = MakeHero("Roland", CharacterClassType.Warrior);
            PlayerUnit elisa = MakeHero("Elisa", CharacterClassType.Mage);
            Party.Register(roland);
            Party.Register(elisa);
            Party.SetLeader(roland);

            Party.Unregister(roland);
            Object.DestroyImmediate(roland.gameObject);

            Assert.That(Party.Leader, Is.SameAs(elisa));
            Assert.That(Party.Find(CharacterClassType.Warrior), Is.Null);
            Assert.That(Party.Find(CharacterClassType.Mage), Is.SameAs(elisa));
        }

        [Test]
        public void RegisteringTwice_KeepsOneEntry()
        {
            PlayerUnit roland = MakeHero("Roland", CharacterClassType.Warrior);
            Party.Register(roland);
            Party.Register(roland);
            Assert.That(Party.Members.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// Guard: the hero is looked up through Party, never by searching the scene, so a second or third hero
        /// can never be picked by accident. Only Party.cs itself may search.
        /// </summary>
        [Test]
        public void RuntimeCode_DoesNotSearchTheSceneForTheHero()
        {
            var search = new Regex(@"(FindAnyObjectByType|FindFirstObjectByType|FindObjectOfType)\s*<\s*([A-Za-z_]+\.)*(PlayerUnit|PlayerExplorationMovement)\s*>");
            var offenders = new List<string>();
            foreach (string path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                string normalized = path.Replace('\\', '/');
                if (normalized.EndsWith("/Combat/Party.cs")) continue;
                if (normalized.Contains("/Editor/")) continue;
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (search.IsMatch(lines[i])) offenders.Add(normalized + ":" + (i + 1));
                }
            }
            Assert.That(offenders, Is.Empty, "Use Party.Leader instead:\n" + string.Join("\n", offenders));
        }
    }
}
#endif
