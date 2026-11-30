using System;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// The one place where the Founder's Vault touches death, revival, autosave and Game Over. It uses the BG3 death
    /// rules (Vili 2026-11-30): a true Dead state that is saved and that the party code respects, revival from death,
    /// the separate autosave slot and the Game Over screen with Load Autosave / Load Game.
    /// </summary>
    public static class ChaliceDeathBridge
    {
        /// <summary>Tests and tools can take Game Over over; return true when handled.</summary>
        public static Func<string, bool> GameOverOverride;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            GameOverOverride = null;
        }

        /// <summary>
        /// Kills the hero outright: no downed state, no death saves, no Mana Shield. A dying leader hands control to a
        /// standing hero first. Returns the body that died (after a hand-over it is the companion body).
        /// </summary>
        public static PlayerUnit KillOutright(PlayerUnit hero, string cause = null)
        {
            if (hero == null || hero.IsDead) return hero;
            return hero.KillOutright(cause);
        }

        /// <summary>Brings a hero who died in the vault back, at full health.</summary>
        public static void Revive(PlayerUnit hero)
        {
            if (hero == null) return;
            if (hero.IsDead) hero.ReviveFromDeath(hero.MaxHP);
            else if (hero.IsDowned) hero.GetUpFromDowned(hero.MaxHP);
            HealToFull(hero);
        }

        /// <summary>Heals a standing hero to full.</summary>
        public static void HealToFull(PlayerUnit hero)
        {
            if (hero == null || !hero.IsAlive) return;
            hero.SetCurrentHP(hero.MaxHP);
        }

        /// <summary>The vault's autosave on entry, in the autosave slot (the player's own save is left alone).</summary>
        public static bool Autosave()
        {
            return SaveSystem.Autosave("Founder's Vault");
        }

        /// <summary>The whole party died in the vault: Game Over (Load Autosave / Load Game).</summary>
        public static void GameOver(string message)
        {
            if (GameOverOverride != null && GameOverOverride(message)) return;
            DefeatUIController.ShowGameOver(message);
        }
    }
}
