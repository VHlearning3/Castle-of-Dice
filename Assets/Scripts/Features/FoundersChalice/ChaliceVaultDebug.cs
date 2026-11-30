using UnityEngine;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// QA hooks for the Founder's Vault (spec F), for the Editor and development builds only. Keys while in the vault
    /// with Shift held: F5 reset the vault (state and rolls), F6 cycle forced checks (none / pass / fail), F7 kill the
    /// leader as a wrong chalice would, F8 straight to Game Over. The same calls are on the component's context menu
    /// and in Tools/Castle of Dice Debug/Founder's Vault.
    /// </summary>
    public class ChaliceVaultDebug : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Update()
        {
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb.shiftKey.isPressed) return;
            if (kb.f5Key.wasPressedThisFrame) ResetVaultNow();
            else if (kb.f6Key.wasPressedThisFrame) CycleForcedChecksNow();
            else if (kb.f7Key.wasPressedThisFrame) KillLeaderNow();
            else if (kb.f8Key.wasPressedThisFrame) ForceGameOverNow();
        }
#endif

        /// <summary>F: reset the vault, its clues and every hero's rolls; everyone stands again.</summary>
        public static void ResetVaultNow()
        {
            ChaliceVaultController vault = ChaliceVaultController.Active;
            if (vault != null) vault.ForgetDeaths(true);
            else
            {
                ChaliceVaultState.ResetAll();
                Party.ReviveAll();
            }
            UI.LockpickMinigameUI.ShowToast("[Debug] Founder's Vault reset.");
        }

        /// <summary>F: none → every check passes → every check fails → none.</summary>
        public static void CycleForcedChecksNow()
        {
            ChalicePassiveChecks.Forced = (ChalicePassiveChecks.ForcedOutcome)(((int)ChalicePassiveChecks.Forced + 1) % 3);
            UI.LockpickMinigameUI.ShowToast("[Debug] Passive checks: " + ChalicePassiveChecks.Forced);
        }

        [ContextMenu("Reset Vault")] private void MenuReset() => ResetVaultNow();
        [ContextMenu("Cycle Forced Checks")] private void MenuCycle() => CycleForcedChecksNow();
        [ContextMenu("Kill Leader (wrong chalice)")] private void MenuKill() => KillLeaderNow();
        [ContextMenu("Force Game Over")] private void MenuGameOver() => ForceGameOverNow();

        public static void SetForcedChecks(ChalicePassiveChecks.ForcedOutcome outcome)
        {
            ChalicePassiveChecks.Forced = outcome;
        }

        /// <summary>F: the leader drinks the first wrong chalice at once (death, hand-over or Game Over).</summary>
        public static void KillLeaderNow()
        {
            ChaliceVaultController vault = ChaliceVaultController.Active;
            if (vault == null) return;
            if (!ChaliceVaultState.CanDrink) ChaliceVaultState.MarkEntered();
            float before = vault.DrinkSeconds;
            vault.DrinkSeconds = 0.05f;
            var all = ChaliceCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || all[i].IsCorrect) continue;
                ChaliceInteractable chalice = vault.FindChalice(all[i].ChaliceId);
                if (chalice == null) continue;
                vault.Drink(chalice);
                break;
            }
            vault.DrinkSeconds = before;
        }

        /// <summary>F: the Game Over the vault would raise when the last hero falls.</summary>
        public static void ForceGameOverNow()
        {
            ChaliceDeathBridge.GameOver(ChaliceVaultTexts.GameOverMessage);
        }
    }
}
