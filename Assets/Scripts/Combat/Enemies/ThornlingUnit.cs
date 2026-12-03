using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// A Thornling of the Elderwood: a walking bramble (14 HP, AC 12, move 4). Its lash (1d6+1) carries a thorn's poison:
    /// CON save (DC 11) or Poisoned for a turn. Dry wood: fire deals half again as much.
    /// </summary>
    public class ThornlingUnit : EnemyUnit
    {
        public const int PoisonSaveDC = 11;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] ThornSaves = { 0, 2, 1, -3, 0, -3 };

        protected override int[] SaveProfile => ThornSaves;
        public override int ExperienceValue => ExperienceTable.VerminXP;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Thornling";
                maxHP = 14;
                currentHP = maxHP;
                armorClass = 12;
                movementRange = 4;
                attackBonus = 4;
                ConfigureDamageDice(1, 6, 1);
            }
            base.InitializeUnit();
        }

        public override void TakeDamage(int amount, bool isCritical = false)
        {
            if (amount > 0 && IsAlive && CombatRules.IsFireDamage) amount = MummyLordUnit.FireDamage(amount);
            base.TakeDamage(amount, isCritical);
        }

        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            PlayAttackAnimation();
            DiceResult lash = ResolveBasicAttack(target, "lashes");
            if (!lash.isSuccess || !target.IsAlive) return;
            CombatRules.RollHeroSave(target, HeroAttribute.Constitution, PoisonSaveDC, "Thorn poison / Constitution save", save =>
            {
                if (target == null || !target.IsAlive || save.isSuccess) return;
                target.StatusEffects?.ApplyEffect(StatusEffectType.Poison, 1);
                EnemyTactics.Log($"A thorn breaks off in {target.UnitName}'s arm: Poisoned!");
            });
        }
    }
}
