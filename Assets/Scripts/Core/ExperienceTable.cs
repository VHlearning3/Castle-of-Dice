using System;

namespace CastleOfTheD20.Core
{
    /// <summary>
    /// Experience points (Vili, 2026-10-12): every won fight, finished quest and passed skill check gives XP,
    /// and the hero levels up at fixed totals. Each source pays once (story flags remember it); a fight the
    /// hero sneaks past gives nothing, a peaceful end (an enemy that surrenders) gives the full amount.
    /// </summary>
    public static class ExperienceTable
    {
        /// <summary>Total XP that reaches each level: index = level (level 1 starts at 0).</summary>
        private static readonly int[] LevelThresholds = { 0, 0, 50, 400, 800, 1300 };

        // Enemies
        public const int VerminXP = 25;      // giant rats, wolves
        public const int RegularXP = 50;     // zombies, skeletons, archers, cultists
        public const int MimicXP = 150;
        public const int CommanderXP = 300;
        public const int WitchXP = 400;
        public const int MirrorTwinXP = 500;
        public const int KingXP = 600;       // the adventure ends; it only shows on the stats
        // The vampire subplot (A Rose for Vargrave): pumpkins, the mummy and the cult's mistress
        public const int GourdXP = 25;       // Gourdling, Bomb Gourd
        public const int PumpkinBruteXP = 75;
        public const int AldousXP = 200;
        public const int MotherHollowXP = 450;
        public const int CasimirXP = 400;        // only on the hunter's path
        // The map expansion (Elderwood, Ironridge Mine, Archive Cellars, Smugglers' Grotto)
        public const int MoonfangXP = 100;
        public const int DeadMinerXP = 50;

        // Quests
        public const int CellarPestsXP = 25;
        public const int HerbsXP = 50;
        public const int ScrapXP = 50;
        public const int SignetXP = 100;
        public const int ClassQuestXP = 150;
        public const int TowerChallengeXP = 200;

        /// <summary>A passed investigation, lockpick or dialogue skill check.</summary>
        public const int SkillCheckXP = 10;

        /// <summary>Highest level (same as <see cref="Combat.PlayerUnit.MaxLevel"/>).</summary>
        public const int MaxLevel = 5;

        /// <summary>Total XP needed to reach <paramref name="level"/> (0 for level 1, 1300 for level 5).</summary>
        public static int XpForLevel(int level)
        {
            if (level <= 1) return 0;
            if (level >= MaxLevel) return LevelThresholds[MaxLevel];
            return LevelThresholds[level];
        }

        /// <summary>The level a total of <paramref name="xp"/> reaches.</summary>
        public static int LevelForXp(int xp)
        {
            int level = 1;
            while (level < MaxLevel && xp >= XpForLevel(level + 1)) level++;
            return level;
        }

        /// <summary>XP a finished side quest gives (0 for the main quest and unknown quests).</summary>
        public static int ForQuest(string questID)
        {
            switch (questID)
            {
                case "quest_cellar_pests": return CellarPestsXP;
                case "quest_swamp_herbs": return HerbsXP;
                case "quest_scrap_metal": return ScrapXP;
                case "quest_lost_signet_ring": return SignetXP;
                case Economy.VargraveQuest.QuestId: return Economy.VargraveQuest.RewardXP;
                default: return 0;
            }
        }

        /// <summary>
        /// XP of an ordinary enemy by its name: rats and wolves 25, the Witch's mirror images nothing, the rest 50.
        /// Bosses, the mimic and the wolves set their own value.
        /// </summary>
        public static int ForEnemyName(string unitName)
        {
            string n = unitName ?? string.Empty;
            if (n.IndexOf("Decoy", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Illusion", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Mirror Image", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
            if (n.IndexOf("Moonfang", StringComparison.OrdinalIgnoreCase) >= 0) return MoonfangXP;
            if (n.IndexOf("Rat", StringComparison.Ordinal) >= 0 || n.IndexOf("Wolf", StringComparison.OrdinalIgnoreCase) >= 0) return VerminXP;
            if (n.IndexOf("Bat Swarm", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Wisp", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Thornling", StringComparison.OrdinalIgnoreCase) >= 0) return VerminXP;
            if (n.IndexOf("Casimir", StringComparison.OrdinalIgnoreCase) >= 0) return CasimirXP;
            if (n.IndexOf("Mimic", StringComparison.OrdinalIgnoreCase) >= 0) return MimicXP;
            if (n.IndexOf("Gourd", StringComparison.OrdinalIgnoreCase) >= 0) return GourdXP;
            if (n.IndexOf("Pumpkin Brute", StringComparison.OrdinalIgnoreCase) >= 0) return PumpkinBruteXP;
            if (n.IndexOf("Aldous", StringComparison.OrdinalIgnoreCase) >= 0) return AldousXP;
            if (n.IndexOf("Mother Hollow", StringComparison.OrdinalIgnoreCase) >= 0) return MotherHollowXP;
            return RegularXP;
        }
    }
}
