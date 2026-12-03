using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>How well the ranger has read one fork of the White Hart's trail.</summary>
    public enum HartForkReading
    {
        /// <summary>Not read yet.</summary>
        Unread,

        /// <summary>Read cleanly: the true branch is lit.</summary>
        Sure,

        /// <summary>A failed Survival check: both branches lit as "uncertain".</summary>
        Uncertain
    }

    /// <summary>How a branch's hoofprints are tinted.</summary>
    public enum HartPrintTint
    {
        /// <summary>Dark mud prints (seen only near the ranger).</summary>
        Plain,

        /// <summary>The true branch of a fork read cleanly.</summary>
        True,

        /// <summary>Both branches of a fork read badly.</summary>
        Uncertain
    }

    /// <summary>
    /// The ranger's trail puzzle as plain logic (2026-12-03): three forks read in order, each with a fixed true
    /// branch (0 = left, 1 = right). A success makes a fork <see cref="HartForkReading.Sure"/>, a failure
    /// <see cref="HartForkReading.Uncertain"/>; walking into a false branch's snare settles an uncertain fork.
    /// Both outcomes count as read, so the cache can always be reached. State lives in story flags.
    /// </summary>
    public sealed class HartTrailState
    {
        /// <summary>Number of forks on the trail.</summary>
        public const int ForkCount = 3;

        /// <summary>Left branch.</summary>
        public const int Left = 0;

        /// <summary>Right branch.</summary>
        public const int Right = 1;

        /// <summary>Set once the rope is shot and the cache is on the ground.</summary>
        public const string CacheDroppedFlag = "RangerCacheDropped";

        private readonly HartForkReading[] readings = new HartForkReading[ForkCount];
        private readonly int[] trueBranches = new int[ForkCount];

        /// <param name="trueBranch">The true branch per fork (0 left, 1 right); missing entries default to left.</param>
        public HartTrailState(int[] trueBranch)
        {
            for (int i = 0; i < ForkCount; i++)
            {
                trueBranches[i] = trueBranch != null && i < trueBranch.Length && trueBranch[i] == Right ? Right : Left;
            }
        }

        /// <summary>Story flag set when fork <paramref name="fork"/> (0-based) has been read, either way.</summary>
        public static string ReadFlag(int fork) => "RangerForkRead_" + (fork + 1);

        /// <summary>Story flag kept while fork <paramref name="fork"/> (0-based) is only "uncertain".</summary>
        public static string UncertainFlag(int fork) => "RangerForkUncertain_" + (fork + 1);

        /// <summary>The reading of fork <paramref name="fork"/> (0-based).</summary>
        public HartForkReading Reading(int fork) => Valid(fork) ? readings[fork] : HartForkReading.Unread;

        /// <summary>The true branch of fork <paramref name="fork"/>.</summary>
        public int TrueBranch(int fork) => Valid(fork) ? trueBranches[fork] : Left;

        /// <summary>Whether fork <paramref name="fork"/> has been read (sure or uncertain).</summary>
        public bool IsRead(int fork) => Reading(fork) != HartForkReading.Unread;

        /// <summary>Whether every fork has been read, so the cache rope may be shot.</summary>
        public bool AllRead
        {
            get
            {
                for (int i = 0; i < ForkCount; i++)
                {
                    if (readings[i] == HartForkReading.Unread) return false;
                }
                return true;
            }
        }

        /// <summary>Whether the earlier forks are read but this one not yet.</summary>
        public bool CanRead(int fork)
        {
            if (!Valid(fork) || readings[fork] != HartForkReading.Unread) return false;
            return fork == 0 || readings[fork - 1] != HartForkReading.Unread;
        }

        /// <summary>Records a Survival roll at <paramref name="fork"/>. Returns false when the fork can't be read now.</summary>
        public bool ApplyRoll(int fork, bool success)
        {
            if (!CanRead(fork)) return false;
            readings[fork] = success ? HartForkReading.Sure : HartForkReading.Uncertain;
            return true;
        }

        /// <summary>A snare on the false branch settles an uncertain fork. Returns true when the reading changed.</summary>
        public bool LearnFromSnare(int fork)
        {
            if (Reading(fork) != HartForkReading.Uncertain) return false;
            readings[fork] = HartForkReading.Sure;
            return true;
        }

        /// <summary>The tint of branch <paramref name="branch"/> at fork <paramref name="fork"/>; -1 = the approach path.</summary>
        public HartPrintTint TintFor(int fork, int branch)
        {
            switch (Reading(fork))
            {
                case HartForkReading.Sure: return branch == TrueBranch(fork) ? HartPrintTint.True : HartPrintTint.Plain;
                case HartForkReading.Uncertain: return HartPrintTint.Uncertain;
                default: return HartPrintTint.Plain;
            }
        }

        /// <summary>Reads the forks from story flags.</summary>
        public void LoadFromFlags()
        {
            for (int i = 0; i < ForkCount; i++)
            {
                if (!StoryFlags.Has(ReadFlag(i))) readings[i] = HartForkReading.Unread;
                else readings[i] = StoryFlags.Has(UncertainFlag(i)) ? HartForkReading.Uncertain : HartForkReading.Sure;
            }
        }

        /// <summary>Writes fork <paramref name="fork"/>'s reading to story flags.</summary>
        public void SaveToFlags(int fork)
        {
            if (!Valid(fork)) return;
            if (readings[fork] == HartForkReading.Unread) return;
            StoryFlags.Set(ReadFlag(fork));
            if (readings[fork] == HartForkReading.Uncertain) StoryFlags.Set(UncertainFlag(fork));
            else StoryFlags.Remove(UncertainFlag(fork));
        }

        private static bool Valid(int fork) => fork >= 0 && fork < ForkCount;
    }
}
