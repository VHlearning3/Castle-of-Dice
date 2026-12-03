using NUnit.Framework;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The barbarian's Collapsed Shaft (2026-12-03): the rage meter's band and curve, Fury after failures, the
    /// back boulder waiting for the front two, and the shaft opening after the third.
    /// </summary>
    [TestFixture]
    public class BarbarianQuestTests
    {
        [SetUp]
        public void SetUp() => StoryFlags.Clear();

        [TearDown]
        public void TearDown() => StoryFlags.Clear();

        [TestCase(1, 0.30f, 12)]
        [TestCase(2, 0.22f, 13)]
        [TestCase(3, 0.15f, 14)]
        public void BandAndDC_PerBoulder(int boulder, float band, int dc)
        {
            Assert.AreEqual(band, RageMeterMath.BandSize(boulder), 0.0001f);
            Assert.AreEqual(band, RageMeterMath.BandMax(boulder) - RageMeterMath.BandMin(boulder), 0.0001f);
            Assert.AreEqual(dc, RageMeterMath.DC(boulder));
        }

        [Test]
        public void InBand_EdgesAndOutside()
        {
            for (int b = 1; b <= RageMeterMath.BoulderCount; b++)
            {
                Assert.IsTrue(RageMeterMath.InBand(RageMeterMath.BandCentre, b));
                Assert.IsTrue(RageMeterMath.InBand(RageMeterMath.BandMin(b), b));
                Assert.IsTrue(RageMeterMath.InBand(RageMeterMath.BandMax(b), b));
                Assert.IsFalse(RageMeterMath.InBand(RageMeterMath.BandMin(b) - 0.01f, b));
                Assert.IsFalse(RageMeterMath.InBand(RageMeterMath.BandMax(b) + 0.01f, b));
                Assert.IsFalse(RageMeterMath.InBand(0f, b));
            }
            // Tighter bands later: a value at the edge of the first band misses the third
            Assert.IsTrue(RageMeterMath.InBand(0.59f, 1));
            Assert.IsFalse(RageMeterMath.InBand(0.59f, 3));
        }

        [Test]
        public void Bar_RisesThenWobblesNearTheTop()
        {
            Assert.AreEqual(0f, RageMeterMath.Value(0f));
            float last = 0f;
            for (float t = 0.05f; t < RageMeterMath.SecondsToFull; t += 0.05f)
            {
                float v = RageMeterMath.Value(t);
                Assert.Greater(v, last, "rises while held");
                last = v;
            }
            Assert.AreEqual(1f, RageMeterMath.Value(RageMeterMath.SecondsToFull), 0.0001f);
            for (float t = RageMeterMath.SecondsToFull; t < RageMeterMath.SecondsToFull + 3f; t += 0.03f)
            {
                float v = RageMeterMath.Value(t);
                Assert.LessOrEqual(v, 1f);
                Assert.GreaterOrEqual(v, 1f - RageMeterMath.WobbleDepth - 0.0001f);
            }
            // Every band can be hit while the bar rises
            for (int b = 1; b <= RageMeterMath.BoulderCount; b++)
            {
                bool hit = false;
                for (float t = 0f; t < RageMeterMath.SecondsToFull; t += 0.01f) hit |= RageMeterMath.InBand(RageMeterMath.Value(t), b);
                Assert.IsTrue(hit, "boulder " + b);
            }
        }

        [Test]
        public void Fury_AddsOnePerFailure_AtThatBoulderOnly()
        {
            BoulderShaftState state = new BoulderShaftState();
            Assert.AreEqual(0, state.FuryBonus(1));
            Assert.AreEqual(1, state.RecordFailure(1));
            Assert.AreEqual(2, state.RecordFailure(1));
            Assert.AreEqual(2, state.FuryBonus(1));
            Assert.AreEqual(0, state.FuryBonus(2));
            Assert.AreEqual(1, state.RecordFailure(2));
            Assert.AreEqual(0, RageMeterMath.FuryBonus(-3));
        }

        [Test]
        public void BackBoulder_WaitsForTheFrontTwo_AndTheThirdClearsTheShaft()
        {
            BoulderShaftState state = new BoulderShaftState();
            Assert.IsTrue(state.CanHeave(1));
            Assert.IsTrue(state.CanHeave(2));
            Assert.IsFalse(state.CanHeave(3));

            Assert.IsFalse(state.MarkMoved(2));
            Assert.IsFalse(state.CanHeave(2), "already moved");
            Assert.IsFalse(state.CanHeave(3));
            Assert.IsFalse(state.MarkMoved(1));
            Assert.IsTrue(state.CanHeave(3));
            Assert.IsFalse(state.AllMoved);
            Assert.IsTrue(state.MarkMoved(3));
            Assert.IsTrue(state.AllMoved);
            Assert.IsFalse(state.MarkMoved(3), "only once");
        }

        [Test]
        public void MovedBoulders_LoadFromStoryFlags()
        {
            StoryFlags.Set(BoulderShaftState.MovedFlag(1));
            BoulderShaftState state = new BoulderShaftState();
            state.LoadFromFlags();
            Assert.IsTrue(state.IsMoved(1));
            Assert.IsFalse(state.IsMoved(2));

            StoryFlags.Set(BoulderShaftState.ClearedFlag);
            state.LoadFromFlags();
            Assert.IsTrue(state.AllMoved);
            Assert.AreEqual("BarbarianShaftCleared", BoulderShaftState.ClearedFlag);
            Assert.AreEqual("BarbarianBoulderMoved_2", BoulderShaftState.MovedFlag(2));
        }
    }
}
