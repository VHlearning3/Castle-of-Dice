using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// A Bound Tome of the Archive Cellars: a chained spellbook that floats and bites back with its own pages (16 HP,
    /// AC 14, move 3, no reaction attacks against it). Arcane Bolt: a ranged attack, 1d8 at 5 tiles. Every third turn
    /// Page Storm instead: razor pages whirl over the 3x3 around a hero, 1d6, DEX save (DC 12) halves; only heroes are cut.
    /// </summary>
    public class BoundTomeUnit : EnemyUnit
    {
        public const int BoltRange = 5;
        public const int PageStormEveryTurns = 3;
        public const int PageStormSaveDC = 12;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] TomeSaves = { -3, 2, 0, 4, 2, 0 };

        private int turnsTaken;

        protected override int[] SaveProfile => TomeSaves;
        protected override bool ProvokesReactions => false;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Bound Tome";
                maxHP = 16;
                currentHP = maxHP;
                armorClass = 14;
                movementRange = 3;
                attackBonus = 5;
                ConfigureAttackRange(BoltRange);
                ConfigureDamageDice(1, 8, 0);
                ConfigureInitiative(1);
            }
            turnsTaken = 0;
            base.InitializeUnit();
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            if (IsAlive) turnsTaken++;
            base.ExecuteTurnAction(gridManager, abilityExecutor);
        }

        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            FaceTowards(target.transform.position);
            if (turnsTaken % PageStormEveryTurns == 0)
            {
                TrySetAnimatorTrigger("CastSpell");
                EnemyTactics.Blast(target.GridPosition, this, 1, 6, PageStormSaveDC, unitName + " looses a Page Storm", heroesOnly: true, fire: false);
                return;
            }
            PlayAttackAnimation();
            ResolveBasicAttack(target, "hurls an arcane bolt at");
        }
    }
}
