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

        /// <summary>Extra Attack's damage dice: 1d6 (+ STR and the blade's bonus).</summary>
        public const int ExtraAttackDiceSides = 6;

        private static bool Has(PlayerUnit hero, CharacterClassType type, int level)
        {
            return hero != null && hero.CharacterClass != null && hero.CharacterClass.ClassType == type && hero.Level >= level;
        }

        /// <summary>Roland's Action Surge, or the pirate's Quick Reload (the same extra action once per fight).</summary>
        public static bool HasActionSurge(PlayerUnit hero) => Has(hero, CharacterClassType.Warrior, ActionSurgeLevel) || Has(hero, CharacterClassType.Pirate, QuickReloadLevel);
        /// <summary>Roland's Improved Critical, or the pirate's Lucky Devil (crits on 19-20).</summary>
        public static bool HasImprovedCritical(PlayerUnit hero) => Has(hero, CharacterClassType.Warrior, ImprovedCriticalLevel) || Has(hero, CharacterClassType.Pirate, LuckyDevilLevel);
        public static bool HasExtraAttack(PlayerUnit hero) => Has(hero, CharacterClassType.Warrior, ExtraAttackLevel);

        public static bool HasArcaneRecovery(PlayerUnit hero) => Has(hero, CharacterClassType.Mage, ArcaneRecoveryLevel);
        public static bool HasPotentFrost(PlayerUnit hero) => Has(hero, CharacterClassType.Mage, PotentFrostLevel);
        public static bool HasEmpoweredSpells(PlayerUnit hero) => Has(hero, CharacterClassType.Mage, EmpoweredSpellsLevel);

        public static bool HasCunningAction(PlayerUnit hero) => Has(hero, CharacterClassType.Rogue, CunningActionLevel);
        public static bool HasAssassinate(PlayerUnit hero) => Has(hero, CharacterClassType.Rogue, AssassinateLevel);
        public static bool HasUncannyDodge(PlayerUnit hero) => Has(hero, CharacterClassType.Rogue, UncannyDodgeLevel);

        public static bool HasDoubleCharge(PlayerUnit hero) => Has(hero, CharacterClassType.Pirate, DoubleChargeLevel);

        /// <summary>Lowest natural d20 that is a critical hit for <paramref name="hero"/> (19 with Improved Critical).</summary>
        public static int CriticalThreshold(PlayerUnit hero) => HasImprovedCritical(hero) ? 19 : 20;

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
                string feature = hero.CharacterClass != null && hero.CharacterClass.ClassType == CharacterClassType.Pirate ? "Lucky Devil" : "Improved Critical";
                UI.CombatUIController.Instance?.LogCombatMessage($"{feature}! A natural {roll.rawRoll} is a critical hit.");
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
        /// Extra damage dice Empowered Spells adds to the mage's Frostbite (1d6 to 2d6) and Fireball (2d6 to 3d6).
        /// </summary>
        public static int RollEmpoweredSpellDice(CombatUnit caster, AbilitySO ability)
        {
            if (!(caster is PlayerUnit hero) || ability == null) return 0;
            bool empowered = HasEmpoweredSpells(hero) && (IsFrostbite(ability) || IsFireball(ability));
            bool doubleCharge = HasDoubleCharge(hero) && IsBlunderbussBlast(ability);
            if (!empowered && !doubleCharge) return 0;
            int sides = ability.DamageDiceSides > 0 ? ability.DamageDiceSides : 6;
            return DiceSystem.RollDamage(1, sides);
        }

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
