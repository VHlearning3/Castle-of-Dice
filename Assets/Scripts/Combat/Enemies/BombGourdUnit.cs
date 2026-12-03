using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// The Hollow Harvest's Bomb Gourd (script v2, section 8): it runs at the nearest hero and goes off when it gets next
    /// to them, and it also goes off when it is killed: 2d6 in the 3x3 around it, halved by a DEX save (DC 12), to
    /// friend and foe alike, so one bursting gourd can set off the next. A gourd that flees with its masters does not blow.
    /// </summary>
    public class BombGourdUnit : EnemyUnit
    {
        public const int BlastDiceCount = 2;
        public const int BlastDiceSides = 6;
        public const int BlastSaveDC = 12;

        private bool hasExploded;

        /// <summary>Whether this gourd already went off in this fight.</summary>
        public bool HasExploded => hasExploded;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Bomb Gourd";
                maxHP = 10;
                currentHP = maxHP;
                armorClass = 10;
                movementRange = 4;
                attackBonus = 3;
                ConfigureDamageDice(BlastDiceCount, BlastDiceSides, 0);
            }
            hasExploded = false;
            base.InitializeUnit();
        }

        /// <summary>Next to a hero it does not bite: it bursts.</summary>
        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            EnemyTactics.Log($"{unitName} swells, hisses and bursts beside {target.UnitName}!");
            Detonate();
        }

        /// <summary>A fleeing hero gets no parting bite: the gourd saves itself for the blast.</summary>
        public override void MakeOpportunityAttack(PlayerUnit target)
        {
        }

        /// <summary>Blows the gourd up where it stands (it dies in its own blast).</summary>
        public void Detonate()
        {
            if (!IsAlive) return;
            currentHP = 0;
            NotifyHealthChanged();
            Die();
        }

        public override void Die()
        {
            if (isDead) return;
            TurnManager tm = TurnManager.Instance;
            if (!hasExploded && !HasYielded && tm != null && tm.IsCombatActive && GridManager.Instance != null)
            {
                hasExploded = true;
                currentHP = 0; // already gone as far as its own and its neighbours' blasts are concerned
                EnemyTactics.Blast(gridPosition, this, BlastDiceCount, BlastDiceSides, BlastSaveDC, unitName + " explodes");
            }
            base.Die();
        }
    }
}
