using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Who does a hero's own quest work for the hero in control (2026-12-03): that hero when the class matches,
    /// else a standing party member of the class (like LockpickInteraction.FindLockpicker), else nobody.
    /// </summary>
    public static class ClassQuestActor
    {
        /// <summary>The hero of class <paramref name="cls"/> who acts for <paramref name="player"/>, or null.</summary>
        public static PlayerUnit Find(PlayerUnit player, CharacterClassType cls)
        {
            if (Is(player, cls)) return player;
            PlayerUnit member = Party.Find(cls);
            return member != null && member.IsAlive && !member.IsDowned && !member.IsDead ? member : null;
        }

        /// <summary>Whether <paramref name="hero"/> is of class <paramref name="cls"/>.</summary>
        public static bool Is(PlayerUnit hero, CharacterClassType cls)
        {
            return hero != null && hero.CharacterClass != null && hero.CharacterClass.ClassType == cls;
        }

        /// <summary>Toast when a party member steps in for the hero in control ("Maren steps forward.").</summary>
        public static string StepsForwardMessage(PlayerUnit actor, string verb = "steps forward")
        {
            string name = actor != null && !string.IsNullOrEmpty(actor.UnitName) ? actor.UnitName : "Your companion";
            return name + " " + verb + ".";
        }

        /// <summary>
        /// Shows the "steps forward" toast when <paramref name="actor"/> is not <paramref name="player"/>.
        /// </summary>
        public static void AnnounceIfCompanion(PlayerUnit player, PlayerUnit actor, string verb = "steps forward")
        {
            if (actor != null && actor != player) UI.LockpickMinigameUI.ShowToast(StepsForwardMessage(actor, verb));
        }
    }
}
