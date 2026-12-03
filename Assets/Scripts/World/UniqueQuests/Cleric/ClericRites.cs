using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Rules of the cleric's quest, The Restless Chapel Yard (2026-12-03): four graves, each epitaph hinting at the
    /// rite its dead man wants. Any rite can lay him (WIS + proficiency, DC 12); the right rite, or a second try after
    /// a failure at that grave, rolls with advantage. Plain C# so the EditMode tests can read it.
    /// </summary>
    public static class ClericRites
    {
        /// <summary>The four rites the cleric can speak.</summary>
        public enum Rite { Dawn, Waters, Hearth, Bells }

        /// <summary>One grave: who lies there, his epitaph and the rite he waits for.</summary>
        public readonly struct Grave
        {
            public readonly string Name;
            public readonly string Epitaph;
            public readonly Rite Wish;

            public Grave(string name, string epitaph, Rite wish)
            {
                Name = name;
                Epitaph = epitaph;
                Wish = wish;
            }
        }

        /// <summary>Set once all four graves are laid (the crypt opens).</summary>
        public const string BlessedFlag = "ClericGravesBlessed";

        /// <summary>DC of the rite check.</summary>
        public const int RiteDC = 12;

        /// <summary>Number of graves.</summary>
        public const int GraveCount = 4;

        /// <summary>Graves 1..4 (index 0..3), in the order of the anchors Grave_1..Grave_4.</summary>
        public static readonly Grave[] Graves =
        {
            new Grave("Sergeant Oswin Hale", "He held the gate until the dawn.", Rite.Dawn),
            new Grave("Tobias Reed, ferryman", "Drowned in the moat, never found.", Rite.Waters),
            new Grave("Old Marta Quill", "She feared nothing but fire, and kept the hearth all the same.", Rite.Hearth),
            new Grave("Brother Anselm", "He sang louder than the bells.", Rite.Bells)
        };

        /// <summary>"Rite of the Dawn" and so on.</summary>
        public static string RiteName(Rite rite)
        {
            switch (rite)
            {
                case Rite.Dawn: return "Rite of the Dawn";
                case Rite.Waters: return "Rite of Waters";
                case Rite.Hearth: return "Rite of the Hearth";
                default: return "Rite of Bells";
            }
        }

        /// <summary>Story flag of a laid grave (<paramref name="grave"/> 1..4).</summary>
        public static string LaidFlag(int grave) => "ClericGraveLaid_" + grave;

        /// <summary>Story flag of a grave whose spirit is "listening" after a failed rite (<paramref name="grave"/> 1..4).</summary>
        public static string ListeningFlag(int grave) => "ClericGraveListening_" + grave;

        /// <summary>XP key of a grave's rite check.</summary>
        public static string XpKey(int grave) => "UQ:Cleric:" + grave;

        /// <summary>Whether <paramref name="rite"/> is the one grave <paramref name="grave"/> (1..4) waits for.</summary>
        public static bool IsRightRite(int grave, Rite rite)
        {
            return grave >= 1 && grave <= GraveCount && Graves[grave - 1].Wish == rite;
        }

        /// <summary>The right rite or a try after a failure at that grave rolls with advantage; else a flat roll.</summary>
        public static AdvantageType AdvantageFor(int grave, Rite rite, bool failedBefore)
        {
            return IsRightRite(grave, rite) || failedBefore ? AdvantageType.Advantage : AdvantageType.None;
        }

        /// <summary>Whether grave <paramref name="grave"/> (1..4) is laid.</summary>
        public static bool IsLaid(int grave) => StoryFlags.Has(LaidFlag(grave));

        /// <summary>Whether all four graves are laid.</summary>
        public static bool AllLaid()
        {
            for (int g = 1; g <= GraveCount; g++)
            {
                if (!IsLaid(g)) return false;
            }
            return true;
        }
    }
}
