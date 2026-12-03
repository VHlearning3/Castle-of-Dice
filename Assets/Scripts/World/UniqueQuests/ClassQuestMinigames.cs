namespace CastleOfTheD20.World
{
    /// <summary>
    /// Open-state of the newer heroes' quest panels (2026-12-03), so PartySwitch and others can tell a quest
    /// panel is up. Each panel calls <see cref="Opened"/> / <see cref="Closed"/>.
    /// </summary>
    public static class ClassQuestMinigames
    {
        private static int openCount;

        /// <summary>Whether any quest panel is open.</summary>
        public static bool AnyOpen => openCount > 0;

        public static void Opened() => openCount++;

        public static void Closed()
        {
            if (openCount > 0) openCount--;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatics() => openCount = 0;
    }
}
