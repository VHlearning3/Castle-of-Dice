using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// A Smuggler Cutthroat of the Smugglers' Grotto (22 HP, AC 13, move 4, sabre 1d8+2). Dirty Fighting: with another
    /// enemy next to the hero the cut goes for the back, +1d6.
    /// </summary>
    public class SmugglerCutthroat : EnemyUnit
    {
        public const int DirtyFightingDieSides = 6;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] CutthroatSaves = { 1, 3, 1, 0, 0, 1 };

        protected override int[] SaveProfile => CutthroatSaves;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Smuggler Cutthroat";
                maxHP = 22;
                currentHP = maxHP;
                armorClass = 13;
                movementRange = 4;
                attackBonus = 4;
                ConfigureDamageDice(1, 8, 2);
                ConfigureInitiative(2);
            }
            base.InitializeUnit();
        }

        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            bool dirty = EnemyTactics.AllyNextTo(this, target);
            int lit = BonusDamageDieSides;
            if (dirty)
            {
                SetBonusDamageDie(DirtyFightingDieSides);
                EnemyTactics.Log($"{unitName} slips behind {target.UnitName} while they are busy: Dirty Fighting, +1d{DirtyFightingDieSides}!");
            }
            PlayAttackAnimation();
            ResolveBasicAttack(target, "slashes at");
            if (dirty) SetBonusDamageDie(lit);
        }
    }
}
