using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Adds each newer hero's quest mechanics to its station in the Unique quests test scene (2026-12-03).
    /// UniqueQuestsTestSceneBuilder builds the environments and the named anchors (UNIQUE_QUESTS_DESIGN.md,
    /// "Test scene contract"), then calls <see cref="All"/>. Each quest implements its partial method in its own
    /// file (UniqueQuestsWiring_<Class>.cs); a missing one is simply skipped.
    /// </summary>
    public static partial class UniqueQuestsWiring
    {
        static partial void Cleric(Transform station);
        static partial void Ranger(Transform station);
        static partial void Barbarian(Transform station);
        static partial void Bard(Transform station);
        static partial void Druid(Transform station);
        static partial void Warlock(Transform station);
        static partial void Pirate(Transform station);

        /// <summary>Root name of a class's station.</summary>
        public static string StationName(CharacterClassType cls) => "Station_" + cls;

        /// <summary>Wires every station found under <paramref name="root"/>.</summary>
        public static void All(Transform root)
        {
            if (root == null) return;
            Transform s;
            if ((s = root.Find(StationName(CharacterClassType.Cleric))) != null) Cleric(s);
            if ((s = root.Find(StationName(CharacterClassType.Ranger))) != null) Ranger(s);
            if ((s = root.Find(StationName(CharacterClassType.Barbarian))) != null) Barbarian(s);
            if ((s = root.Find(StationName(CharacterClassType.Bard))) != null) Bard(s);
            if ((s = root.Find(StationName(CharacterClassType.Druid))) != null) Druid(s);
            if ((s = root.Find(StationName(CharacterClassType.Warlock))) != null) Warlock(s);
            if ((s = root.Find(StationName(CharacterClassType.Pirate))) != null) Pirate(s);
        }

        /// <summary>The named child <paramref name="path"/> of a station, with a warning when it is missing.</summary>
        public static Transform Anchor(Transform station, string path)
        {
            Transform t = station != null ? station.Find(path) : null;
            if (t == null) Debug.LogWarning($"[UniqueQuestsWiring] '{(station != null ? station.name : "?")}' has no anchor '{path}'.");
            return t;
        }
    }
}
