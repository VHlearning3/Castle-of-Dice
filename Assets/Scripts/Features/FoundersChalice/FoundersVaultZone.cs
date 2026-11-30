namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// The Founder's Vault: the cellar under the castle, reached by stairs in the Great Hall's north-west corner
    /// (Vili 2026-11-30). Scene, spawn point and object names shared by the zone code and its editor setup.
    /// </summary>
    public static class FoundersVaultZone
    {
        public const string SceneName = "Zone_12_FoundersVault";
        public const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";
        public const string HallSceneName = "Zone_5_CastleHall";

        /// <summary>Arrival point in the vault, at the foot of the stairs.</summary>
        public const string SpawnFromHall = "Spawn_Vault_From_Hall";

        /// <summary>Arrival point in the Great Hall, in front of the stair head.</summary>
        public const string SpawnHallFromVault = "Spawn_Hall_From_Vault";

        /// <summary>Root of the stair head in the Great Hall (the only object this feature adds there).</summary>
        public const string HallEntranceRoot = "Founders_Vault_Entrance";

        /// <summary>Whether a scene name is the vault's (checked before "hall" and "cellar" when naming zones).</summary>
        public static bool IsVaultScene(string sceneName)
        {
            return !string.IsNullOrEmpty(sceneName)
                && sceneName.IndexOf("FoundersVault", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
