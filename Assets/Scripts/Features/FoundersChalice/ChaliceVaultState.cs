using System.Collections.Generic;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>Where the Founder's Vault puzzle stands (saved through its story flags).</summary>
    public enum VaultPhase
    {
        /// <summary>The party has not been inside yet.</summary>
        Sealed,

        /// <summary>The Guardian has spoken; the chalices can be inspected and drunk from.</summary>
        Active,

        /// <summary>The right chalice was drunk: chest and secret exit open.</summary>
        Resolved,

        /// <summary>The party tried to carry a chalice past the Great Seal and refused to give it back.</summary>
        GuardianHostile,

        /// <summary>The Guardian fell; the chalices are the party's to keep.</summary>
        GuardianDefeated
    }

    /// <summary>
    /// The Founder's Vault's saved state, all in <see cref="StoryFlags"/> ("Chalice:*"), so the save format does not
    /// change. Keyed by hero class, never by GameObject: <c>PartySwitch</c> trades identities between bodies.
    /// </summary>
    public static class ChaliceVaultState
    {
        public const string Prefix = "Chalice:";
        public const string EnteredFlag = Prefix + "Entered";
        public const string ResolvedFlag = Prefix + "Resolved";
        public const string GuardianHostileFlag = Prefix + "GuardianHostile";
        public const string GuardianDefeatedFlag = Prefix + "GuardianDefeated";

        public static string ClueFlag(string chaliceId) => Prefix + "Clue:" + chaliceId;
        public static string RolledFlag(string chaliceId, CharacterClassType hero) => Prefix + "Rolled:" + chaliceId + ":" + hero;
        public static string TestedFlag(string chaliceId) => Prefix + "Tested:" + chaliceId;
        public static string TakenFlag(string chaliceId) => Prefix + "Taken:" + chaliceId;
        public static string FallenFlag(CharacterClassType hero) => Prefix + "Fallen:" + hero;
        private const string FallenPrefix = Prefix + "Fallen:";

        /// <summary>The puzzle's phase, read from the flags.</summary>
        public static VaultPhase Phase
        {
            get
            {
                if (StoryFlags.Has(GuardianDefeatedFlag)) return VaultPhase.GuardianDefeated;
                if (StoryFlags.Has(GuardianHostileFlag)) return VaultPhase.GuardianHostile;
                if (StoryFlags.Has(ResolvedFlag)) return VaultPhase.Resolved;
                if (StoryFlags.Has(EnteredFlag)) return VaultPhase.Active;
                return VaultPhase.Sealed;
            }
        }

        /// <summary>Whether the chalices may be drunk from (only before the puzzle is solved).</summary>
        public static bool CanDrink => Phase == VaultPhase.Active;

        /// <summary>Whether a chalice may be taken from the altar (after the puzzle is solved).</summary>
        public static bool CanTake => Phase == VaultPhase.Resolved || Phase == VaultPhase.GuardianDefeated;

        /// <summary>Whether the Great Seal still guards the threshold.</summary>
        public static bool SealGuards => Phase == VaultPhase.Resolved;

        public static void MarkEntered() => StoryFlags.Set(EnteredFlag);
        public static void MarkResolved() => StoryFlags.Set(ResolvedFlag);
        public static void MarkGuardianHostile() => StoryFlags.Set(GuardianHostileFlag);

        /// <summary>The Guardian is beaten: the hostility ends and the chalices are free to take.</summary>
        public static void MarkGuardianDefeated()
        {
            StoryFlags.Set(GuardianDefeatedFlag);
            StoryFlags.Remove(GuardianHostileFlag);
        }

        /// <summary>The party gave the chalices back: the Guardian calms down.</summary>
        public static void ClearGuardianHostile() => StoryFlags.Remove(GuardianHostileFlag);

        public static bool HasClue(string chaliceId) => StoryFlags.Has(ClueFlag(chaliceId));
        public static void RevealClue(string chaliceId) => StoryFlags.Set(ClueFlag(chaliceId));

        public static bool HasRolled(string chaliceId, CharacterClassType hero) => StoryFlags.Has(RolledFlag(chaliceId, hero));
        public static void MarkRolled(string chaliceId, CharacterClassType hero) => StoryFlags.Set(RolledFlag(chaliceId, hero));

        public static bool IsTested(string chaliceId) => StoryFlags.Has(TestedFlag(chaliceId));
        public static void MarkTested(string chaliceId) => StoryFlags.Set(TestedFlag(chaliceId));

        public static bool IsTaken(string chaliceId) => StoryFlags.Has(TakenFlag(chaliceId));
        public static void MarkTaken(string chaliceId) => StoryFlags.Set(TakenFlag(chaliceId));
        public static void MarkReturned(string chaliceId) => StoryFlags.Remove(TakenFlag(chaliceId));

        /// <summary>
        /// Whether this hero died in the vault and has not been brought back. Kept until the right chalice is drunk or
        /// the vault is left through Game Over, so a save made mid-puzzle restores the death.
        /// </summary>
        public static bool IsFallen(CharacterClassType hero) => StoryFlags.Has(FallenFlag(hero));
        public static void MarkFallen(CharacterClassType hero) => StoryFlags.Set(FallenFlag(hero));

        /// <summary>The heroes who died in the vault.</summary>
        public static void GetFallen(List<CharacterClassType> buffer)
        {
            buffer.Clear();
            foreach (string flag in StoryFlags.All)
            {
                if (!flag.StartsWith(FallenPrefix, System.StringComparison.OrdinalIgnoreCase)) continue;
                if (System.Enum.TryParse(flag.Substring(FallenPrefix.Length), true, out CharacterClassType hero)) buffer.Add(hero);
            }
        }

        /// <summary>Forgets every vault death (the right chalice, Game Over).</summary>
        public static void ClearFallen() => RemoveWithPrefix(FallenPrefix);

        /// <summary>
        /// Wipes the whole puzzle (debug reset): phase, clues, rolls, tested and taken chalices and deaths.
        /// </summary>
        public static void ResetAll() => RemoveWithPrefix(Prefix);

        private static readonly List<string> removeBuffer = new List<string>(32);

        private static void RemoveWithPrefix(string prefix)
        {
            removeBuffer.Clear();
            foreach (string flag in StoryFlags.All)
            {
                if (flag.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) removeBuffer.Add(flag);
            }
            for (int i = 0; i < removeBuffer.Count; i++) StoryFlags.Remove(removeBuffer[i]);
            removeBuffer.Clear();
        }
    }
}
