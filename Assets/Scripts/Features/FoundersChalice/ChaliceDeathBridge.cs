using System;
using CastleOfTheD20.Combat;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// The one place where the Founder's Vault touches death, revival and Game Over. Today it uses the game's current
    /// calls; the death and save overhaul (BG3 rules, its own thread) replaces only these bodies with its Dead state,
    /// revive and Game Over hooks, and the puzzle code stays as it is.
    /// </summary>
    public static class ChaliceDeathBridge
    {
        /// <summary>
        /// Raised when the vault asks for Game Over. A Game Over system that can reload the autosave subscribes and
        /// returns true when it took over; otherwise the defeat screen opens with the vault's message.
        /// </summary>
        public static Func<string, bool> GameOverOverride;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            GameOverOverride = null;
        }

        /// <summary>
        /// Kills the hero outright: no downed state, no Death's Door, no Mana Shield. Out of combat the body leaves the
        /// world (the vault leaves its remains in its place).
        /// </summary>
        public static void KillOutright(PlayerUnit hero)
        {
            if (hero == null || !hero.IsAlive) return;
            hero.Die();
        }

        /// <summary>Brings a hero who died in the vault back at full health, standing again.</summary>
        public static void Revive(PlayerUnit hero)
        {
            if (hero == null) return;
            hero.Revive();
        }

        /// <summary>Heals a living hero to full.</summary>
        public static void HealToFull(PlayerUnit hero)
        {
            if (hero == null || !hero.IsAlive) return;
            hero.SetCurrentHP(hero.MaxHP);
        }

        /// <summary>The whole party died in the vault: the game's Game Over.</summary>
        public static void GameOver(string message)
        {
            if (GameOverOverride != null && GameOverOverride(message)) return;
            if (DefeatUIController.Instance != null) DefeatUIController.Instance.Show(message);
        }
    }
}
