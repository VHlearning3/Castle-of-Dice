using UnityEditor;
using CastleOfTheD20.Features.FoundersChalice;

namespace CastleOfTheD20.Editor
{
    /// <summary>Founder's Vault QA in Play mode (spec F). Not a builder: it changes nothing on disk.</summary>
    public static class ChaliceVaultDebugMenu
    {
        private const string Root = "Tools/Castle of Dice Debug/Founder's Vault/";

        [MenuItem(Root + "Reset Vault State and Rolls")]
        private static void Reset() => ChaliceVaultDebug.ResetVaultNow();

        [MenuItem(Root + "Passive Checks: Normal")]
        private static void Normal() => ChaliceVaultDebug.SetForcedChecks(ChalicePassiveChecks.ForcedOutcome.None);

        [MenuItem(Root + "Passive Checks: Force Pass")]
        private static void Pass() => ChaliceVaultDebug.SetForcedChecks(ChalicePassiveChecks.ForcedOutcome.Pass);

        [MenuItem(Root + "Passive Checks: Force Fail")]
        private static void Fail() => ChaliceVaultDebug.SetForcedChecks(ChalicePassiveChecks.ForcedOutcome.Fail);

        [MenuItem(Root + "Kill Leader (wrong chalice)")]
        private static void Kill() => ChaliceVaultDebug.KillLeaderNow();

        [MenuItem(Root + "Force Game Over")]
        private static void GameOver() => ChaliceVaultDebug.ForceGameOverNow();

        [MenuItem(Root + "Reset Vault State and Rolls", true)]
        [MenuItem(Root + "Kill Leader (wrong chalice)", true)]
        [MenuItem(Root + "Force Game Over", true)]
        private static bool PlayingOnly() => EditorApplication.isPlaying;
    }
}
