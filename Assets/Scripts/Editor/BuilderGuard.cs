using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Locks the CastleOfDice builders that rebuild or replace scenes and prefabs (zones, village, cellar, tavern,
    /// rigged enemies...): their menu items are greyed out and their methods, -executeMethod included, only log a
    /// warning unless the scripting define <see cref="Define"/> is on (Player Settings > Scripting Define Symbols).
    /// Analysis, export and screenshot tools are not locked.
    /// </summary>
    public static class BuilderGuard
    {
        public const string Define = "COD_ALLOW_BUILDERS";

        /// <summary>True when the builders may run.</summary>
        public static bool Allowed
        {
            get
            {
#if COD_ALLOW_BUILDERS
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>True (and a warning) when <paramref name="builder"/> must not run: call first and return.</summary>
        public static bool Refuse(string builder)
        {
            if (Allowed) return false;
            Debug.LogWarning("[BuilderGuard] " + builder + " is locked: it rebuilds scenes or prefabs and would overwrite hand edits. " +
                             "Add the scripting define " + Define + " to run it on purpose.");
            return true;
        }
    }
}
