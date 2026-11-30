namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>Every player-facing line of the Founder's Vault, in English, in one place.</summary>
    public static class ChaliceVaultTexts
    {
        public const string ZoneName = "The Founder's Vault";
        public const string ZoneSubtitle = "Beneath the Great Hall";
        public const string GuardianName = "The Founder's Guardian";

        public const string GuardianIntro = "One brings salvation; the others bring the end. Choose wisely.";
        public const string GuardianPoorly = "You chose poorly.";
        public const string GuardianWisely = "You chose wisely. Yet take nothing past the Great Seal.";
        public const string GuardianSealWarning = "Take nothing past the Great Seal. Return what is not yours.";
        public const string GuardianHostile = "Then you will stay with it. Forever.";
        public const string GuardianCalm = "Wise again. Go in peace.";
        public const string GuardianAfterResolved = "The Founder drank water from clay. Remember it.";
        public const string GuardianAfterDefeat = "Take them, then. The Seal remembers.";

        public const string DoorSealedBehind = "The stone slab grinds shut behind you.";
        public const string DoorSealedLocked = "The slab will not move. The Guardian is watching.";

        public const string OptionInspect = "[Inspect Closer]";
        public const string OptionDrink = "[Drink from Chalice]";
        public const string OptionTake = "[Take the Chalice]";
        public const string OptionLeave = "[Leave]";
        public const string OptionConfirmDrink = "[Drink] Yes.";
        public const string OptionCancelDrink = "[Leave] Not yet.";
        public const string OptionReturn = "[Return the chalices]";
        public const string OptionKeep = "[Keep them]";

        public const string TestedNote = "\n\n<color=#B0A890>It stands empty now.</color>";

        /// <summary>The confirmation asked before anyone drinks.</summary>
        public static string ConfirmDrink(string heroName, string chaliceName)
        {
            return "Are you sure " + heroName + " should drink from the " + chaliceName + "?";
        }

        /// <summary>Combat log line for a passive check.</summary>
        public static string CheckLog(string heroName, string skill, int total, int dc, bool success)
        {
            return heroName + " (" + skill + " " + total + " vs DC " + dc + "): " + (success ? "notices something." : "sees nothing more.");
        }

        public const string GameOverMessage = "The Founder's Vault keeps all who choose poorly.\nYet fortune's dice may still turn in your favor.";

        /// <summary>How a wrong chalice ends a hero, shown in the combat log.</summary>
        public static string DeathLine(string heroName, ChaliceDeathType death)
        {
            switch (death)
            {
                case ChaliceDeathType.TurnToAsh: return heroName + " crumbles to grey ash.";
                case ChaliceDeathType.LethalPoison: return heroName + " clutches their throat and falls still.";
                case ChaliceDeathType.Petrify: return heroName + " turns to cold stone.";
                case ChaliceDeathType.InternalFire: return heroName + " burns from within.";
                default: return heroName + " falls.";
            }
        }
    }
}
