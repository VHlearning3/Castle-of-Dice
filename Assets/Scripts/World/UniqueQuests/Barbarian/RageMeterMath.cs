using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Numbers of the barbarian's rage meter (2026-12-03): the bar rises faster and faster while HEAVE is held,
    /// then wobbles just under the top once full. Letting go inside the green band gives advantage on the
    /// Athletics check. Boulders are numbered 1..3: DC 12 / 13 / 14, band 30 % / 22 % / 15 %.
    /// </summary>
    public static class RageMeterMath
    {
        /// <summary>Number of boulders in front of the shaft.</summary>
        public const int BoulderCount = 3;

        /// <summary>Middle of the green band (fraction of the bar).</summary>
        public const float BandCentre = 0.72f;

        /// <summary>Seconds of holding until the bar is full.</summary>
        public const float SecondsToFull = 1.4f;

        /// <summary>How far the full bar sags in its wobble.</summary>
        public const float WobbleDepth = 0.22f;

        /// <summary>Seconds per wobble once full.</summary>
        public const float WobblePeriod = 0.9f;

        private const float RiseExponent = 1.6f;

        private static readonly float[] BandSizes = { 0.30f, 0.22f, 0.15f };
        private static readonly int[] DCs = { 12, 13, 14 };

        /// <summary>Green band size (fraction of the bar) of boulder <paramref name="boulder"/> (1..3).</summary>
        public static float BandSize(int boulder) => BandSizes[Index(boulder)];

        /// <summary>Athletics DC of boulder <paramref name="boulder"/> (1..3).</summary>
        public static int DC(int boulder) => DCs[Index(boulder)];

        /// <summary>Bottom of the green band.</summary>
        public static float BandMin(int boulder) => BandCentre - BandSize(boulder) * 0.5f;

        /// <summary>Top of the green band.</summary>
        public static float BandMax(int boulder) => BandCentre + BandSize(boulder) * 0.5f;

        /// <summary>Whether a bar at <paramref name="value"/> is inside boulder <paramref name="boulder"/>'s band.</summary>
        public static bool InBand(float value, int boulder) => value >= BandMin(boulder) && value <= BandMax(boulder);

        /// <summary>Fury bonus after <paramref name="failures"/> failed heaves at one boulder (+1 each).</summary>
        public static int FuryBonus(int failures) => failures > 0 ? failures : 0;

        /// <summary>The bar (0..1) after holding HEAVE for <paramref name="heldSeconds"/>.</summary>
        public static float Value(float heldSeconds)
        {
            if (heldSeconds <= 0f) return 0f;
            if (heldSeconds < SecondsToFull) return Mathf.Pow(heldSeconds / SecondsToFull, RiseExponent);
            float phase = (heldSeconds - SecondsToFull) / WobblePeriod * Mathf.PI * 2f;
            return 1f - WobbleDepth * (0.5f - 0.5f * Mathf.Cos(phase));
        }

        private static int Index(int boulder) => Mathf.Clamp(boulder, 1, BoulderCount) - 1;
    }

    /// <summary>
    /// Which boulders in front of the collapsed shaft have moved and how much Fury each has built up
    /// (2026-12-03). The back boulder (3) can only be heaved once the front two are gone. Plain logic; the
    /// moved state is kept in story flags by <see cref="BoulderShaft"/>.
    /// </summary>
    public sealed class BoulderShaftState
    {
        private readonly bool[] moved = new bool[RageMeterMath.BoulderCount];
        private readonly int[] failures = new int[RageMeterMath.BoulderCount];

        /// <summary>Story flag of boulder <paramref name="boulder"/> (1..3).</summary>
        public static string MovedFlag(int boulder) => "BarbarianBoulderMoved_" + boulder;

        /// <summary>Set once all three boulders have moved.</summary>
        public const string ClearedFlag = "BarbarianShaftCleared";

        /// <summary>Whether boulder <paramref name="boulder"/> (1..3) has moved.</summary>
        public bool IsMoved(int boulder) => Valid(boulder) && moved[boulder - 1];

        /// <summary>Whether all three have moved.</summary>
        public bool AllMoved
        {
            get
            {
                for (int i = 0; i < moved.Length; i++)
                {
                    if (!moved[i]) return false;
                }
                return true;
            }
        }

        /// <summary>Whether boulder <paramref name="boulder"/> can be heaved now (still there; the back one needs the front two gone).</summary>
        public bool CanHeave(int boulder)
        {
            if (!Valid(boulder) || moved[boulder - 1]) return false;
            if (boulder == RageMeterMath.BoulderCount)
            {
                for (int i = 0; i < RageMeterMath.BoulderCount - 1; i++)
                {
                    if (!moved[i]) return false;
                }
            }
            return true;
        }

        /// <summary>Failed heaves at boulder <paramref name="boulder"/>.</summary>
        public int Failures(int boulder) => Valid(boulder) ? failures[boulder - 1] : 0;

        /// <summary>The Fury bonus at boulder <paramref name="boulder"/>.</summary>
        public int FuryBonus(int boulder) => RageMeterMath.FuryBonus(Failures(boulder));

        /// <summary>A failed heave: +1 Fury at that boulder. Returns the new bonus.</summary>
        public int RecordFailure(int boulder)
        {
            if (!Valid(boulder)) return 0;
            failures[boulder - 1]++;
            return FuryBonus(boulder);
        }

        /// <summary>Marks boulder <paramref name="boulder"/> moved. Returns true when that cleared the shaft.</summary>
        public bool MarkMoved(int boulder)
        {
            if (!Valid(boulder) || moved[boulder - 1]) return false;
            moved[boulder - 1] = true;
            return AllMoved;
        }

        /// <summary>Reads the moved boulders from story flags.</summary>
        public void LoadFromFlags()
        {
            bool cleared = StoryFlags.Has(ClearedFlag);
            for (int b = 1; b <= RageMeterMath.BoulderCount; b++)
            {
                moved[b - 1] = cleared || StoryFlags.Has(MovedFlag(b));
            }
        }

        private static bool Valid(int boulder) => boulder >= 1 && boulder <= RageMeterMath.BoulderCount;
    }
}
