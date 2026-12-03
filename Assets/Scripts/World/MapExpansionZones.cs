using System;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The four zones of the map expansion (Vili 2026-12-03), where the seven newer heroes' own quests live:
    /// Elderwood north of the Whispering Woods (Kestrel's trail and Fennick's singing stones), Ironridge Mine beyond
    /// it (Grisa's collapsed shaft), the Archive Cellars under the Grand Archives (Vesper's bargain) and Smugglers'
    /// Grotto, a sea cave on Blackfen Marsh's south shore (Bram's hoard). Scene and display names shared by the zone
    /// code, the map, the HUD and the tests.
    /// </summary>
    public static class MapExpansionZones
    {
        public const string ElderwoodScene = "Zone_13_Elderwood";
        public const string MineScene = "Zone_14_IronridgeMine";
        public const string CellarsScene = "Zone_15_ArchiveCellars";
        public const string GrottoScene = "Zone_16_SmugglersGrotto";

        public const string ElderwoodName = "Elderwood";
        public const string MineName = "Ironridge Mine";
        public const string CellarsName = "Archive Cellars";
        public const string GrottoName = "Smugglers' Grotto";

        /// <summary>The four scenes, in build order.</summary>
        public static readonly string[] Scenes = { ElderwoodScene, MineScene, CellarsScene, GrottoScene };

        /// <summary>The four zones, in the same order as <see cref="Scenes"/>.</summary>
        public static readonly GameLocation[] Locations =
        {
            GameLocation.Elderwood, GameLocation.IronridgeMine, GameLocation.ArchiveCellars, GameLocation.SmugglersGrotto
        };

        public static bool IsExpansionLocation(GameLocation location)
        {
            return location == GameLocation.Elderwood || location == GameLocation.IronridgeMine
                || location == GameLocation.ArchiveCellars || location == GameLocation.SmugglersGrotto;
        }

        /// <summary>
        /// The zone a scene name belongs to (only the expansion's scenes). Checked before the older rules that read
        /// "cellar" as the village and "tower"/"hall" as castle rooms.
        /// </summary>
        public static bool TryGetLocation(string sceneName, out GameLocation location)
        {
            location = GameLocation.Village;
            if (string.IsNullOrEmpty(sceneName)) return false;
            if (Has(sceneName, "Elderwood")) { location = GameLocation.Elderwood; return true; }
            if (Has(sceneName, "IronridgeMine")) { location = GameLocation.IronridgeMine; return true; }
            if (Has(sceneName, "ArchiveCellar")) { location = GameLocation.ArchiveCellars; return true; }
            if (Has(sceneName, "SmugglersGrotto")) { location = GameLocation.SmugglersGrotto; return true; }
            return false;
        }

        /// <summary>The scene of an expansion zone, or null.</summary>
        public static string SceneOf(GameLocation location)
        {
            switch (location)
            {
                case GameLocation.Elderwood: return ElderwoodScene;
                case GameLocation.IronridgeMine: return MineScene;
                case GameLocation.ArchiveCellars: return CellarsScene;
                case GameLocation.SmugglersGrotto: return GrottoScene;
                default: return null;
            }
        }

        /// <summary>Name on the zone banner, the map and the door signs; null for other zones.</summary>
        public static string DisplayName(GameLocation location)
        {
            switch (location)
            {
                case GameLocation.Elderwood: return ElderwoodName;
                case GameLocation.IronridgeMine: return MineName;
                case GameLocation.ArchiveCellars: return CellarsName;
                case GameLocation.SmugglersGrotto: return GrottoName;
                default: return null;
            }
        }

        /// <summary>Second line of the zone banner.</summary>
        public static string Subtitle(GameLocation location)
        {
            switch (location)
            {
                case GameLocation.Elderwood: return "North of the Woods • Moonlit Glade";
                case GameLocation.IronridgeMine: return "Beyond Elderwood • The Collapsed Shaft";
                case GameLocation.ArchiveCellars: return "Under the Grand Archives";
                case GameLocation.SmugglersGrotto: return "Sea Cave • South Shore of the Marsh";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// The older zone whose exploration music an expansion zone borrows until it has a song of its own
        /// (Resources/Music/Explore_[Zone]).
        /// </summary>
        public static GameLocation MusicParent(GameLocation location)
        {
            switch (location)
            {
                case GameLocation.ArchiveCellars: return GameLocation.Library;
                case GameLocation.SmugglersGrotto: return GameLocation.Swamp;
                default: return GameLocation.Forest; // Elderwood and the mine are outdoors past the woods
            }
        }

        private static bool Has(string sceneName, string part)
        {
            return sceneName.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
