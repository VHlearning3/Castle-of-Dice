using System;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Rules of the warlock's quest, The Ghost's Bargain (2026-12-03): at each of three sigil stones the patron offers two
    /// pacts; exactly one is honest, the other hides a lie a careful reader can spot. [Deception DC 13] reveals the
    /// small print. The lie costs 2 HP (never below 1) and draws a new pair. Plain C# so the EditMode tests can read it.
    /// </summary>
    public static class WarlockPacts
    {
        /// <summary>Two offers, the index (0 or 1) of the honest one, and the small print that gives the lie away.</summary>
        public readonly struct Pair
        {
            public readonly string First;
            public readonly string Second;
            public readonly int TrueIndex;
            public readonly string SmallPrint;

            public Pair(string first, string second, int trueIndex, string smallPrint)
            {
                First = first;
                Second = second;
                TrueIndex = trueIndex;
                SmallPrint = smallPrint;
            }

            /// <summary>Offer 0 or 1.</summary>
            public string Offer(int index) => index == 0 ? First : Second;

            /// <summary>Whether offer <paramref name="index"/> is the honest one.</summary>
            public bool IsTrue(int index) => index == TrueIndex;

            /// <summary>Index of the lying offer.</summary>
            public int LieIndex => 1 - TrueIndex;
        }

        /// <summary>Set once all three stones are lit (the chest appears).</summary>
        public const string SealedFlag = "WarlockPactsSealed";

        /// <summary>DC of reading the small print.</summary>
        public const int SmallPrintDC = 13;

        /// <summary>HP a lie costs.</summary>
        public const int LieCost = 2;

        /// <summary>Number of sigil stones.</summary>
        public const int StoneCount = 3;

        /// <summary>The patron's bargains.</summary>
        public static readonly Pair[] Pairs =
        {
            new Pair(
                "Give me one memory you will never miss, and I will light your way through any darkness for a year and a day.",
                "Lend me your shadow for a single night, and I will return it whole and unharmed at the dawn of my choosing.",
                0,
                "\"At the dawn of my choosing.\" The patron never has to choose one. The shadow would never come back."),
            new Pair(
                "Lend me your voice, and I will give it back the moment you no longer need it.",
                "Speak my name once at every crossroads you pass this month, and your words will weigh more than iron.",
                1,
                "\"The moment you no longer need it\" is the moment you die. The voice is gone for good."),
            new Pair(
                "Carry my mark for seven days. On the eighth it fades, and I take nothing more.",
                "Carry my mark for seven days, and on the eighth I will lift it along with every debt between us, save those you do not know you owe.",
                0,
                "\"Save those you do not know you owe.\" The debts you cannot name stay, and the patron decides what they are."),
            new Pair(
                "Feed this candle one hair from your head each night of the moon, and no ghost in this yard will lay a hand on you.",
                "Give me the name you were born with, and I will give you a finer one. You will not even notice the difference.",
                0,
                "Whoever holds your true name holds you. \"You will not even notice\" is the hook, not the comfort."),
            new Pair(
                "Let me look through your eyes, only while you sleep, and only for as long as you allow it.",
                "Let me hear what you hear for one hour, at an hour you name, and you will understand the speech of birds.",
                1,
                "\"For as long as you allow it\" - but no one can refuse anything in their sleep. The patron watches every night."),
            new Pair(
                "Bury a coin of your own beneath this stone, and its luck is yours for your next three throws of the dice.",
                "Pour every coin in your purse onto this stone, and tomorrow I will pay it back twice over.",
                0,
                "\"Tomorrow\" never arrives: when it comes, it is today. The patron never has to pay."),
            new Pair(
                "Promise me a trifle, your firstborn's first laugh, and I will make you the hero of a hundred songs.",
                "Promise me one song, sung at this stone each midwinter, and I will make your aim truer.",
                1,
                "A child's first laugh is no trifle. The patron prices it low because it will cost you dearly.")
        };

        /// <summary>Story flag of a lit stone (<paramref name="stone"/> 1..3).</summary>
        public static string StoneFlag(int stone) => "WarlockPactSealed_" + stone;

        /// <summary>XP key of a stone's small-print check.</summary>
        public static string XpKey(int stone) => "UQ:Warlock:" + stone;

        /// <summary>The pair a stone (1..3) offers first.</summary>
        public static int FirstPair(int stone) => Math.Max(0, stone - 1) % Pairs.Length;

        /// <summary>The pair drawn after the lie in pair <paramref name="current"/> was chosen (cycles through all pairs).</summary>
        public static int NextPair(int current) => ((current < 0 ? 0 : current) + StoneCount) % Pairs.Length;

        /// <summary>HP left after a lie: <see cref="LieCost"/> less, never below 1 (and never raised).</summary>
        public static int HpAfterLie(int currentHp) => currentHp <= 1 ? currentHp : Math.Max(1, currentHp - LieCost);

        /// <summary>Whether stone <paramref name="stone"/> (1..3) is lit.</summary>
        public static bool IsLit(int stone) => StoryFlags.Has(StoneFlag(stone));

        /// <summary>Whether all three stones are lit.</summary>
        public static bool AllLit()
        {
            for (int s = 1; s <= StoneCount; s++)
            {
                if (!IsLit(s)) return false;
            }
            return true;
        }
    }
}
