using NUnit.Framework;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The ranger's White Hart's Trail (2026-12-03): forks are read in order, a failed read lights both branches
    /// as uncertain (still counts as read), a snare settles an uncertain fork, and the cache waits for all three.
    /// </summary>
    [TestFixture]
    public class RangerQuestTests
    {
        private static readonly int[] TrueBranches = { HartTrailState.Left, HartTrailState.Right, HartTrailState.Left };

        [SetUp]
        public void SetUp() => StoryFlags.Clear();

        [TearDown]
        public void TearDown() => StoryFlags.Clear();

        [Test]
        public void Forks_MustBeReadInOrder()
        {
            HartTrailState state = new HartTrailState(TrueBranches);
            Assert.IsTrue(state.CanRead(0));
            Assert.IsFalse(state.CanRead(1));
            Assert.IsFalse(state.CanRead(2));
            Assert.IsFalse(state.ApplyRoll(2, true), "fork 3 before fork 1");
            Assert.AreEqual(HartForkReading.Unread, state.Reading(2));

            Assert.IsTrue(state.ApplyRoll(0, true));
            Assert.IsTrue(state.CanRead(1));
            Assert.IsFalse(state.CanRead(2));
            Assert.IsFalse(state.CanRead(0), "a read fork can't be read again");
        }

        [Test]
        public void SuccessLightsOnlyTheTrueBranch()
        {
            HartTrailState state = new HartTrailState(TrueBranches);
            Assert.AreEqual(HartPrintTint.Plain, state.TintFor(0, HartTrailState.Left));
            state.ApplyRoll(0, true);
            Assert.AreEqual(HartForkReading.Sure, state.Reading(0));
            Assert.AreEqual(HartPrintTint.True, state.TintFor(0, HartTrailState.Left));
            Assert.AreEqual(HartPrintTint.Plain, state.TintFor(0, HartTrailState.Right));
        }

        [Test]
        public void FailureLightsBothUncertain_AndStillCountsAsRead()
        {
            HartTrailState state = new HartTrailState(TrueBranches);
            state.ApplyRoll(0, false);
            Assert.AreEqual(HartForkReading.Uncertain, state.Reading(0));
            Assert.AreEqual(HartPrintTint.Uncertain, state.TintFor(0, HartTrailState.Left));
            Assert.AreEqual(HartPrintTint.Uncertain, state.TintFor(0, HartTrailState.Right));
            Assert.IsTrue(state.IsRead(0));
            Assert.IsTrue(state.CanRead(1), "an uncertain fork still opens the next");
        }

        [Test]
        public void Snare_SettlesAnUncertainFork()
        {
            HartTrailState state = new HartTrailState(TrueBranches);
            Assert.IsFalse(state.LearnFromSnare(0), "nothing to learn before reading");
            state.ApplyRoll(0, false);
            Assert.IsTrue(state.LearnFromSnare(0));
            Assert.AreEqual(HartForkReading.Sure, state.Reading(0));
            Assert.AreEqual(HartPrintTint.True, state.TintFor(0, HartTrailState.Left));
            Assert.IsFalse(state.LearnFromSnare(0));
        }

        [Test]
        public void Cache_WaitsForAllThreeForks()
        {
            HartTrailState state = new HartTrailState(TrueBranches);
            state.ApplyRoll(0, true);
            state.ApplyRoll(1, false);
            Assert.IsFalse(state.AllRead);
            state.ApplyRoll(2, true);
            Assert.IsTrue(state.AllRead);
        }

        [Test]
        public void Readings_SurviveStoryFlags()
        {
            HartTrailState state = new HartTrailState(TrueBranches);
            state.ApplyRoll(0, true);
            state.SaveToFlags(0);
            state.ApplyRoll(1, false);
            state.SaveToFlags(1);
            Assert.IsTrue(StoryFlags.Has("RangerForkRead_1"));
            Assert.IsTrue(StoryFlags.Has("RangerForkRead_2"));

            HartTrailState loaded = new HartTrailState(TrueBranches);
            loaded.LoadFromFlags();
            Assert.AreEqual(HartForkReading.Sure, loaded.Reading(0));
            Assert.AreEqual(HartForkReading.Uncertain, loaded.Reading(1));
            Assert.AreEqual(HartForkReading.Unread, loaded.Reading(2));
            Assert.IsTrue(loaded.CanRead(2));

            loaded.LearnFromSnare(1);
            loaded.SaveToFlags(1);
            Assert.IsFalse(StoryFlags.Has(HartTrailState.UncertainFlag(1)));
        }

        [Test]
        public void TrueBranches_ComeFromTheWiring()
        {
            HartTrailState state = new HartTrailState(new[] { 1, 0, 1 });
            Assert.AreEqual(HartTrailState.Right, state.TrueBranch(0));
            Assert.AreEqual(HartTrailState.Left, state.TrueBranch(1));
            Assert.AreEqual(HartTrailState.Right, state.TrueBranch(2));
            Assert.AreEqual(HartTrailState.Left, new HartTrailState(null).TrueBranch(1));
        }
    }
}
