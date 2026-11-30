using System;
using System.Text;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Class features the heroes gain with levels (Vili, 2026-10-12):
    /// - Sir Roland: Action Surge (L2, one extra action per fight), Improved Critical (L3, crits on 19-20),
    ///   Extra Attack (L5, a second 1d6 + STR hit after Sword Slash).
    /// - Scholar Elisa: Arcane Recovery (L2, bonus action, readies one ability on cooldown, once per fight),
    ///   Potent Frost (L3, Frostbite deals half damage on a miss), Empowered Spells (L5, Frostbite 2d6, Fireball 3d6).
    /// - Sylvaine: Cunning Action (L2, Dash and Disengage as a bonus action), Assassinate (L3, Advantage against
    ///   enemies that have not acted yet; a hit on a surprised enemy is a critical), Uncanny Dodge (L5, her
    ///   reaction halves one hit per round).
    /// - Captain Bram (pirate, 2026-11-30): Quick Reload (L2, one extra action per fight, works like Action Surge),
    ///   Lucky Devil (L3, crits on 19-20), Double Charge (L5, Blunderbuss Blast rolls one more die).
    /// The six heroes of 2026-11-30 (5e / BG3 flavour, built on the same mechanics):
    /// - Sister Maren (cleric): Channel Divinity (L2, readies a prayer like Arcane Recovery), Disciple of Life
    ///   (L3, her healing restores 3 more HP), Potent Spellcasting (L5, Sacred Flame rolls one more die).
    /// - Kestrel (ranger): Skirmisher (L2, Dash and Disengage as a bonus action), Hunter's Prey (L3, Aimed Shot
    ///   rolls one more die), Extra Attack (L5, Aimed Shot fires again for 1d8 + DEX).
    /// - Grisa (barbarian): Frenzy (L2, one extra action per fight), Brutal Critical (L3, crits on 19-20),
    ///   Extra Attack (L5, Cleaving Axe strikes again for 1d8 + STR).
    /// - Fennick (bard): Font of Inspiration (L2, readies a song), Cutting Words (L3, his reaction halves one hit
    ///   per round), Potent Mockery (L5, Vicious Mockery rolls one more die).
    /// - Wren (druid): Natural Recovery (L2, readies a spell), Grasping Thorns (L3, Thorn Whip deals half damage on
    ///   a miss), Storm's Fury (L5, Call Lightning rolls one more die).
    /// - Vesper (warlock): Pact Magic (L2, readies a spell), Hexblade's Curse (L3, crits on 19-20),
    ///   Agonizing Beams (L5, Eldritch Blast fires a second beam for 1d10 + CHA).
    /// The per-fight uses live on <see cref="PlayerUnit"/>.
    /// </summary>
    public static class ClassFeatures
    {
        public const int ActionSurgeLevel = 2;
        public const int ImprovedCriticalLevel = 3;
        public const int ExtraAttackLevel = 5;

        public const int ArcaneRecoveryLevel = 2;
        public const int PotentFrostLevel = 3;
        public const int EmpoweredSpellsLevel = 5;

        public const int CunningActionLevel = 2;
        public const int AssassinateLevel = 3;
        public const int UncannyDodgeLevel = 5;

        public const int QuickReloadLevel = 2;
        public const int LuckyDevilLevel = 3;
        public const int DoubleChargeLevel = 5;

        /// <summary>The 2026-11-30 heroes follow the same rhythm: their features come at levels 2, 3 and 5.</summary>
        public const int SecondLevelFeature = 2;
        public const int ThirdLevelFeature = 3;
        public const int FifthLevelFeature = 5;

        /// <summary>Extra Attack's damage dice: 1d6 (+ STR and the blade's bonus).</summary>
        public const int ExtraAttackDiceSides = 6;

        /// <summary>Disciple of Life (Maren, level 3): HP her healing restores on top of the roll.</summary>
        public const int DiscipleOfLifeBonus = 3;

        private static bool Has(PlayerUnit hero, CharacterClassType type, int level)
        {
            return hero != null && hero.CharacterClass != null && hero.CharacterClass.ClassType == type && hero.Level >= level;
        }

        private static CharacterClassType? TypeOf(PlayerUnit hero)
        {
            return hero != null && hero.CharacterClass != null ? hero.CharacterClass.ClassType : (CharacterClassType?)null;
        }

        /// <summary>
        /// One extra action per fight: Roland's Action Surge, the pirate's Quick Reload, Grisa's Frenzy.
        /// </summary>
        public static bool HasActionSurge(PlayerUnit hero) => Has(hero, CharacterClassType.Warrior, ActionSurgeLevel)
            || Has(hero, CharacterClassType.Pirate, QuickReloadLevel)
            || Has(hero, CharacterClassType.Barbarian, SecondLevelFeature);

        /// <summary>
        /// Critical hits on 19-20: Roland's Improved Critical, the pirate's Lucky Devil, Grisa's Brutal Critical,
        /// Vesper's Hexblade's Curse.
        /// </summary>
        public static bool HasImprovedCritical(PlayerUnit hero) => Has(hero, CharacterClassType.Warrior, ImprovedCriticalLevel)
            || Has(hero, CharacterClassType.Pirate, LuckyDevilLevel)
            || Has(hero, CharacterClassType.Barbarian, ThirdLevelFeature)
            || Has(hero, CharacterClassType.Warlock, ThirdLevelFeature);

        /// <summary>A second strike after the class's signature attack (Roland, Kestrel, Grisa, Vesper at level 5).</summary>
        public static bool HasExtraAttack(PlayerUnit hero) => Has(hero, CharacterClassType.Warrior, ExtraAttackLevel)
            || Has(hero, CharacterClassType.Ranger, FifthLevelFeature)
            || Has(hero, CharacterClassType.Barbarian, FifthLevelFeature)
            || Has(hero, CharacterClassType.Warlock, FifthLevelFeature);

        /// <summary>
        /// Readies the ability with the longest cooldown, bonus action, once per fight: Elisa's Arcane Recovery,
        /// Maren's Channel Divinity, Fennick's Font of Inspiration, Wren's Natural Recovery, Vesper's Pact Magic.
        /// </summary>
        public static bool HasArcaneRecovery(PlayerUnit hero) => Has(hero, CharacterClassType.Mage, ArcaneRecoveryLevel)
            || Has(hero, CharacterClassType.Cleric, SecondLevelFeature)
            || Has(hero, CharacterClassType.Bard, SecondLevelFeature)
            || Has(hero, CharacterClassType.Druid, SecondLevelFeature)
            || Has(hero, CharacterClassType.Warlock, SecondLevelFeature);

        public static bool HasPotentFrost(PlayerUnit hero) => Has(hero, CharacterClassType.Mage, PotentFrostLevel);
        public static bool HasEmpoweredSpells(PlayerUnit hero) => Has(hero, CharacterClassType.Mage, EmpoweredSpellsLevel);

        /// <summary>Dash and Disengage as a bonus action: Sylvaine's Cunning Action, Kestrel's Skirmisher.</summary>
        public static bool HasCunningAction(PlayerUnit hero) => Has(hero, CharacterClassType.Rogue, CunningActionLevel)
            || Has(hero, CharacterClassType.Ranger, SecondLevelFeature);
        public static bool HasAssassinate(PlayerUnit hero) => Has(hero, CharacterClassType.Rogue, AssassinateLevel);

        /// <summary>The reaction halves one hit per round: Sylvaine's Uncanny Dodge, Fennick's Cutting Words.</summary>
        public static bool HasUncannyDodge(PlayerUnit hero) => Has(hero, CharacterClassType.Rogue, UncannyDodgeLevel)
            || Has(hero, CharacterClassType.Bard, ThirdLevelFeature);

        public static bool HasDoubleCharge(PlayerUnit hero) => Has(hero, CharacterClassType.Pirate, DoubleChargeLevel);

        /// <summary>Maren's Disciple of Life (level 3).</summary>
        public static bool HasDiscipleOfLife(PlayerUnit hero) => Has(hero, CharacterClassType.Cleric, ThirdLevelFeature);

        /// <summary>Lowest natural d20 that is a critical hit for <paramref name="hero"/> (19 with Improved Critical).</summary>
        public static int CriticalThreshold(PlayerUnit hero) => HasImprovedCritical(hero) ? 19 : 20;

        #region Names shown in the log, the action row and the floating text

        /// <summary>This hero's name for the once-per-fight extra action.</summary>
        public static string ActionSurgeName(PlayerUnit hero)
        {
            switch (TypeOf(hero))
            {
                case CharacterClassType.Pirate: return "Quick Reload";
                case CharacterClassType.Barbarian: return "Frenzy";
                default: return "Action Surge";
            }
        }

        /// <summary>This hero's name for readying an ability once per fight.</summary>
        public static string RecoveryName(PlayerUnit hero)
        {
            switch (TypeOf(hero))
            {
                case CharacterClassType.Cleric: return "Channel Divinity";
                case CharacterClassType.Bard: return "Font of Inspiration";
                case CharacterClassType.Druid: return "Natural Recovery";
                case CharacterClassType.Warlock: return "Pact Magic";
                default: return "Arcane Recovery";
            }
        }

        /// <summary>This hero's name for a natural 19 that crits.</summary>
        public static string ImprovedCriticalName(PlayerUnit hero)
        {
            switch (TypeOf(hero))
            {
                case CharacterClassType.Pirate: return "Lucky Devil";
                case CharacterClassType.Barbarian: return "Brutal Critical";
                case CharacterClassType.Warlock: return "Hexblade's Curse";
                default: return "Improved Critical";
            }
        }

        /// <summary>This hero's name for the halved hit.</summary>
        public static string UncannyDodgeName(PlayerUnit hero) => TypeOf(hero) == CharacterClassType.Bard ? "Cutting Words" : "Uncanny Dodge";

        /// <summary>This hero's name for the bonus-action Dash and Disengage.</summary>
        public static string CunningActionName(PlayerUnit hero) => TypeOf(hero) == CharacterClassType.Ranger ? "Skirmisher" : "Cunning Action";

        /// <summary>This hero's name for the second strike.</summary>
        public static string ExtraAttackName(PlayerUnit hero) => TypeOf(hero) == CharacterClassType.Warlock ? "Agonizing Beams" : "Extra Attack";

        #endregion

        /// <summary>Whether Assassinate gives the hero Advantage against <paramref name="target"/>: it has not acted yet.</summary>
        public static bool AssassinateApplies(CombatUnit attacker, CombatUnit target)
        {
            if (!(attacker is PlayerUnit hero) || !(target is EnemyUnit) || !HasAssassinate(hero)) return false;
            TurnManager tm = TurnManager.Instance;
            return tm != null && tm.IsCombatActive && !tm.HasTakenTurn(target);
        }

        /// <summary>
        /// The hero's features applied to a hit roll that stands: Improved Critical turns a natural 19 into a
        /// critical hit, Assassinate turns any hit on a surprised enemy into one.
        /// </summary>
        public static DiceResult AdjustHit(CombatUnit caster, CombatUnit target, DiceResult roll)
        {
            if (!(caster is PlayerUnit hero) || roll.isCriticalSuccess) return roll;

            if (roll.rawRoll >= CriticalThreshold(hero))
            {
                roll.isSuccess = true;
                roll.isCriticalSuccess = true;
                roll.isCriticalFail = false;
                UI.CombatUIController.Instance?.LogCombatMessage($"{ImprovedCriticalName(hero)}! A natural {roll.rawRoll} is a critical hit.");
                return roll;
            }

            TurnManager tm = TurnManager.Instance;
            if (roll.isSuccess && HasAssassinate(hero) && target is EnemyUnit && tm != null && tm.IsSurprised(target))
            {
                roll.isCriticalSuccess = true;
                UI.CombatUIController.Instance?.LogCombatMessage($"Assassinate! {target.UnitName} never saw it coming: a critical hit.");
            }
            return roll;
        }

        /// <summary>
        /// Whether a feature adds a die to this ability: Elisa's Empowered Spells (Frostbite, Fireball), Bram's
        /// Double Charge (Blunderbuss Blast), Maren's Potent Spellcasting (Sacred Flame), Kestrel's Hunter's Prey
        /// (Aimed Shot), Fennick's Potent Mockery (Vicious Mockery), Wren's Storm's Fury (Call Lightning).
        /// </summary>
        public static bool AddsDie(PlayerUnit hero, AbilitySO ability)
        {
            if (hero == null || ability == null) return false;
            return (HasEmpoweredSpells(hero) && (IsFrostbite(ability) || IsFireball(ability)))
                || (HasDoubleCharge(hero) && IsBlunderbussBlast(ability))
                || (Has(hero, CharacterClassType.Cleric, FifthLevelFeature) && Is(ability, "sacred_flame"))
                || (Has(hero, CharacterClassType.Ranger, ThirdLevelFeature) && Is(ability, "aimed_shot"))
                || (Has(hero, CharacterClassType.Bard, FifthLevelFeature) && Is(ability, "vicious_mockery"))
                || (Has(hero, CharacterClassType.Druid, FifthLevelFeature) && Is(ability, "call_lightning"));
        }

        /// <summary>
        /// The extra damage die a feature adds to the ability (see <see cref="AddsDie"/>), or 0.
        /// </summary>
        public static int RollEmpoweredSpellDice(CombatUnit caster, AbilitySO ability)
        {
            if (!(caster is PlayerUnit hero) || !AddsDie(hero, ability)) return 0;
            int sides = ability.DamageDiceSides > 0 ? ability.DamageDiceSides : 6;
            return DiceSystem.RollDamage(1, sides);
        }

        /// <summary>
        /// Whether a miss with this ability still deals half damage: Elisa's Potent Frost (Frostbite), Wren's
        /// Grasping Thorns (Thorn Whip).
        /// </summary>
        public static bool GrazesOnMiss(PlayerUnit hero, AbilitySO ability)
        {
            return (HasPotentFrost(hero) && IsFrostbite(ability))
                || (Has(hero, CharacterClassType.Druid, ThirdLevelFeature) && Is(ability, "thorn_whip"));
        }

        /// <summary>The feature's name for a grazing miss.</summary>
        public static string GrazeName(PlayerUnit hero) => TypeOf(hero) == CharacterClassType.Druid ? "Grasping Thorns" : "Potent Frost";

        /// <summary>
        /// The damage die of the second strike after <paramref name="ability"/>, or 0 when there is none:
        /// Sword Slash 1d6 (Roland), Aimed Shot 1d8 (Kestrel), Cleaving Axe 1d8 (Grisa), Eldritch Blast 1d10 (Vesper).
        /// </summary>
        public static int ExtraAttackDie(PlayerUnit hero, AbilitySO ability)
        {
            if (!HasExtraAttack(hero) || ability == null) return 0;
            switch (TypeOf(hero))
            {
                case CharacterClassType.Warrior: return IsSwordSlash(ability) ? ExtraAttackDiceSides : 0;
                case CharacterClassType.Ranger: return Is(ability, "aimed_shot") ? 8 : 0;
                case CharacterClassType.Barbarian: return Is(ability, "cleaving_axe") ? 8 : 0;
                case CharacterClassType.Warlock: return Is(ability, "eldritch_blast") ? 10 : 0;
                default: return 0;
            }
        }

        /// <summary>HP a feature adds to the hero's healing (Maren's Disciple of Life), or 0.</summary>
        public static int HealingBonus(CombatUnit caster) => caster is PlayerUnit hero && HasDiscipleOfLife(hero) ? DiscipleOfLifeBonus : 0;

        private static bool Is(AbilitySO ability, string id) => ability != null && ability.BaseAbilityID.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0;

        public static bool IsFrostbite(AbilitySO ability) => ability != null && ability.BaseAbilityID.IndexOf("frost", StringComparison.OrdinalIgnoreCase) >= 0;
        public static bool IsFireball(AbilitySO ability) => ability != null && ability.BaseAbilityID.IndexOf("fireball", StringComparison.OrdinalIgnoreCase) >= 0;
        public static bool IsBlunderbussBlast(AbilitySO ability) => ability != null && ability.BaseAbilityID.IndexOf("blunderbuss_blast", StringComparison.OrdinalIgnoreCase) >= 0;
        public static bool IsSwordSlash(AbilitySO ability) => ability != null && ability.BaseAbilityID.IndexOf("sword_slash", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>The feature a class gains at <paramref name="level"/> ("" when none), for the level-up window.</summary>
        public static string FeatureAt(CharacterClassType type, int level)
        {
            switch (type)
            {
                case CharacterClassType.Warrior:
                    if (level == ActionSurgeLevel) return "Action Surge: one extra action per fight";
                    if (level == ImprovedCriticalLevel) return "Improved Critical: critical hits on 19-20";
                    if (level == ExtraAttackLevel) return "Extra Attack: Sword Slash strikes again for 1d6+STR";
                    break;
                case CharacterClassType.Mage:
                    if (level == ArcaneRecoveryLevel) return "Arcane Recovery: ready one ability again, once per fight";
                    if (level == PotentFrostLevel) return "Potent Frost: Frostbite deals half damage on a miss";
                    if (level == EmpoweredSpellsLevel) return "Empowered Spells: Frostbite 2d6, Fireball 3d6";
                    break;
                case CharacterClassType.Rogue:
                    if (level == CunningActionLevel) return "Cunning Action: Dash and Disengage as a bonus action";
                    if (level == AssassinateLevel) return "Assassinate: Advantage on foes yet to act; surprised foes take crits";
                    if (level == UncannyDodgeLevel) return "Uncanny Dodge: your reaction halves one hit per round";
                    break;
                case CharacterClassType.Pirate:
                    if (level == QuickReloadLevel) return "Quick Reload: one extra action per fight";
                    if (level == LuckyDevilLevel) return "Lucky Devil: critical hits on 19-20";
                    if (level == DoubleChargeLevel) return "Double Charge: Blunderbuss Blast 3d6";
                    break;
                case CharacterClassType.Cleric:
                    if (level == SecondLevelFeature) return "Channel Divinity: ready one prayer again, once per fight";
                    if (level == ThirdLevelFeature) return "Disciple of Life: your healing restores 3 more HP";
                    if (level == FifthLevelFeature) return "Potent Spellcasting: Sacred Flame 2d8";
                    break;
                case CharacterClassType.Ranger:
                    if (level == SecondLevelFeature) return "Skirmisher: Dash and Disengage as a bonus action";
                    if (level == ThirdLevelFeature) return "Hunter's Prey: Aimed Shot 2d8";
                    if (level == FifthLevelFeature) return "Extra Attack: Aimed Shot fires again for 1d8+DEX";
                    break;
                case CharacterClassType.Barbarian:
                    if (level == SecondLevelFeature) return "Frenzy: one extra action per fight";
                    if (level == ThirdLevelFeature) return "Brutal Critical: critical hits on 19-20";
                    if (level == FifthLevelFeature) return "Extra Attack: Cleaving Axe strikes again for 1d8+STR";
                    break;
                case CharacterClassType.Bard:
                    if (level == SecondLevelFeature) return "Font of Inspiration: ready one song again, once per fight";
                    if (level == ThirdLevelFeature) return "Cutting Words: your reaction halves one hit per round";
                    if (level == FifthLevelFeature) return "Potent Mockery: Vicious Mockery 2d6";
                    break;
                case CharacterClassType.Druid:
                    if (level == SecondLevelFeature) return "Natural Recovery: ready one spell again, once per fight";
                    if (level == ThirdLevelFeature) return "Grasping Thorns: Thorn Whip deals half damage on a miss";
                    if (level == FifthLevelFeature) return "Storm's Fury: Call Lightning 3d8";
                    break;
                case CharacterClassType.Warlock:
                    if (level == SecondLevelFeature) return "Pact Magic: ready one spell again, once per fight";
                    if (level == ThirdLevelFeature) return "Hexblade's Curse: critical hits on 19-20";
                    if (level == FifthLevelFeature) return "Agonizing Beams: Eldritch Blast fires a second beam for 1d10+CHA";
                    break;
            }
            return string.Empty;
        }

        /// <summary>The hero's features so far, one per line, for the character sheet.</summary>
        public static void AppendFeatures(PlayerUnit hero, StringBuilder sb, string nameColor, string descColor)
        {
            if (hero == null || hero.CharacterClass == null) return;
            CharacterClassType type = hero.CharacterClass.ClassType;
            for (int level = 2; level <= PlayerUnit.MaxLevel; level++)
            {
                string feature = FeatureAt(type, level);
                if (string.IsNullOrEmpty(feature)) continue;
                int colon = feature.IndexOf(':');
                string name = colon > 0 ? feature.Substring(0, colon) : feature;
                string desc = colon > 0 ? feature.Substring(colon + 1).Trim() : string.Empty;
                bool unlocked = hero.Level >= level;
                sb.Append(unlocked ? nameColor : "<color=#6B7280>").Append(name).Append("</color>  <size=15>")
                  .Append(unlocked ? descColor : "<color=#6B7280>").Append(unlocked ? desc : $"level {level}: {desc}")
                  .Append("</color></size>\n");
            }
        }
    }
}
