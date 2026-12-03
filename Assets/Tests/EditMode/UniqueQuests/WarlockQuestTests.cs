using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>The warlock's quest, The Ghost's Bargain (2026-12-03): the pact table, the lie's cost and the circle's chest.</summary>
    public class WarlockQuestTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp() => StoryFlags.Clear();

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
        public void EveryPair_HasExactlyOneHonestPact_AndSmallPrintPointingAtTheLie()
        {
            Assert.GreaterOrEqual(WarlockPacts.Pairs.Length, 6);
            for (int p = 0; p < WarlockPacts.Pairs.Length; p++)
            {
                WarlockPacts.Pair pair = WarlockPacts.Pairs[p];
                int honest = 0;
                for (int i = 0; i < 2; i++)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(pair.Offer(i)), $"pair {p} offer {i}");
                    if (pair.IsTrue(i)) honest++;
                }
                Assert.AreEqual(1, honest, $"pair {p} has exactly one honest pact");
                Assert.AreNotEqual(pair.First, pair.Second);
                Assert.IsFalse(string.IsNullOrEmpty(pair.SmallPrint), $"pair {p} small print");

                // A quoted phrase in the small print is lifted from the lie, not from the honest pact
                int open = pair.SmallPrint.IndexOf('"');
                int close = open >= 0 ? pair.SmallPrint.IndexOf('"', open + 1) : -1;
                if (close > open + 1)
                {
                    string quote = pair.SmallPrint.Substring(open + 1, close - open - 1).TrimEnd('.').ToLowerInvariant();
                    StringAssert.Contains(quote, pair.Offer(pair.LieIndex).ToLowerInvariant(), $"pair {p}: the clue is in the lie");
                    StringAssert.DoesNotContain(quote, pair.Offer(pair.TrueIndex).ToLowerInvariant(), $"pair {p}: not in the honest pact");
                }
            }
        }

        [Test]
        public void Lie_CostsTwoHp_NeverBelowOne()
        {
            Assert.AreEqual(8, WarlockPacts.HpAfterLie(10));
            Assert.AreEqual(1, WarlockPacts.HpAfterLie(3));
            Assert.AreEqual(1, WarlockPacts.HpAfterLie(2));
            Assert.AreEqual(1, WarlockPacts.HpAfterLie(1));
        }

        [Test]
        public void NewPairs_CycleThroughEveryBargain()
        {
            for (int stone = 1; stone <= WarlockPacts.StoneCount; stone++)
            {
                HashSet<int> seen = new HashSet<int>();
                int pair = WarlockPacts.FirstPair(stone);
                for (int i = 0; i < WarlockPacts.Pairs.Length; i++)
                {
                    seen.Add(pair);
                    pair = WarlockPacts.NextPair(pair);
                }
                Assert.AreEqual(WarlockPacts.Pairs.Length, seen.Count, $"stone {stone} sees every pair before repeating");
            }
        }

        [Test]
        public void SealingAllThreeStones_MaterialisesTheChest()
        {
            GameObject chest = Track(new GameObject("Chest"));
            chest.SetActive(false);
            WarlockCircle circle = Track(new GameObject("Circle")).AddComponent<WarlockCircle>();
            circle.Chest = chest;

            for (int s = 1; s <= WarlockPacts.StoneCount; s++)
            {
                WarlockSigil sigil = Track(new GameObject("Sigil_" + s)).AddComponent<WarlockSigil>();
                sigil.StoneNumber = s;
                sigil.Circle = circle;
                Assert.IsFalse(chest.activeSelf, "the chest waits for all three stones");
                sigil.Seal();
                Assert.IsTrue(sigil.IsLit);
                Assert.IsTrue(WarlockPacts.IsLit(s));
            }

            Assert.IsTrue(StoryFlags.Has(WarlockPacts.SealedFlag));
            Assert.IsTrue(circle.IsSealed);
            Assert.IsTrue(chest.activeSelf);
        }

        private T Track<T>(T obj) where T : Object
        {
            spawned.Add(obj);
            return obj;
        }
    }
}
