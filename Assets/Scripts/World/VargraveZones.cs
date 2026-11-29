using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The five zones of the vampire subplot "A Rose for Vargrave" (Vili 2026-10-27), built from his Blender scenes in
    /// D:\Unity\Blender_Scenes by NewZonesSceneSetup: Blackfen Marsh (Swamp), Vargrave Manor (Manor), Elowen's Tower
    /// (AlchemistTower), the Skull Gate (SkullCave, the existing Skull_Cave_Entrance_area) and Vargrave Undercroft
    /// (Dungeon). Story order: marsh -> manor -> tower -> skull gate -> undercroft, all reached from the marsh, which is
    /// entered through a gate on the Whispering Woods' west edge.
    /// </summary>
    public static class VargraveZones
    {
        public const string SwampScene = "Zone_8_BlackfenMarsh";
        public const string ManorScene = "Zone_9_VargraveManor";
        public const string TowerScene = "Zone_10_ElowensTower";
        public const string SkullScene = "Skull_Cave_Entrance_area";
        public const string UndercroftScene = "Zone_11_VargraveUndercroft";
        public const string ForestScene = "Zone_2_ForestPath";

        public const string SwampName = "Blackfen Marsh";
        public const string ManorName = "Vargrave Manor";
        public const string TowerName = "Elowen's Tower";
        public const string SkullName = "The Skull Gate";
        public const string UndercroftName = "Vargrave Undercroft";

        // Spawn points (scene objects made by NewZonesSceneSetup; the Forest's is made at runtime by ForestMarshGate)
        public const string SpawnForestFromMarsh = "Spawn_From_Marsh";
        public const string SpawnMarshFromForest = "Spawn_Marsh_From_Forest";
        public const string SpawnMarshFromManor = "Spawn_Marsh_From_Manor";
        public const string SpawnMarshFromTower = "Spawn_Marsh_From_Tower";
        public const string SpawnMarshFromSkull = "Spawn_Marsh_From_Skull";
        public const string SpawnManorFromMarsh = "Spawn_Manor_From_Marsh";
        public const string SpawnManorFromUndercroft = "Spawn_Manor_From_Undercroft";
        public const string SpawnTowerFromMarsh = "Spawn_Tower_From_Marsh";
        public const string SpawnSkullFromMarsh = "Spawn_SkullCave_Arrival";
        public const string SpawnSkullFromUndercroft = "Spawn_Skull_From_Undercroft";
        public const string SpawnUndercroftFromSkull = "Spawn_Undercroft_From_Skull";

        public static bool IsVargraveLocation(GameLocation location)
        {
            return location == GameLocation.Swamp || location == GameLocation.Manor || location == GameLocation.AlchemistTower
                || location == GameLocation.SkullCave || location == GameLocation.Undercroft;
        }

        /// <summary>The zone a scene name belongs to (only this subplot's scenes).</summary>
        public static bool TryGetLocation(string sceneName, out GameLocation location)
        {
            switch (sceneName)
            {
                case SwampScene: location = GameLocation.Swamp; return true;
                case ManorScene: location = GameLocation.Manor; return true;
                case TowerScene: location = GameLocation.AlchemistTower; return true;
                case SkullScene: location = GameLocation.SkullCave; return true;
                case UndercroftScene: location = GameLocation.Undercroft; return true;
                default: location = GameLocation.Village; return false;
            }
        }

        /// <summary>
        /// Whether a scene is one of the game's zones. Most are named Zone_*, but the Skull Gate kept the name of
        /// the Blender scene it was built from, so a check on the prefix alone leaves it out.
        /// </summary>
        public static bool IsZoneScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            return sceneName.StartsWith("Zone_", System.StringComparison.Ordinal) || sceneName == SkullScene;
        }

        /// <summary>The zone a map marker of the subplot stands for (DungeonMapUIController keys).</summary>
        public static GameLocation LocationForMapKey(string key)
        {
            switch (key)
            {
                case "Manor": return GameLocation.Manor;
                case "ElowenTower": return GameLocation.AlchemistTower;
                case "SkullGate": return GameLocation.SkullCave;
                case "Undercroft": return GameLocation.Undercroft;
                default: return GameLocation.Swamp;
            }
        }

        /// <summary>Second line of the zone banner.</summary>
        public static string Subtitle(GameLocation location)
        {
            switch (location)
            {
                case GameLocation.Swamp: return "West of the Woods • Fog and Lanterns";
                case GameLocation.Manor: return "House of Lord Casimir • Safe Haven";
                case GameLocation.AlchemistTower: return "Elowen's Laboratory";
                case GameLocation.SkullCave: return "Tomb of House Vargrave";
                case GameLocation.Undercroft: return "Lair of the Hollow Harvest";
                default: return string.Empty;
            }
        }
    }
}
