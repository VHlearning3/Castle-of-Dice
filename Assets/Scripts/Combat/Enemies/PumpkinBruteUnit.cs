using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// The Pumpkin Brute, the cult's scarecrow tank (script v2, section 8): a heavy blow (2d6+2) and Vine Grab: every
    /// other turn it whips a vine at a hero 2 to 3 tiles away, who makes a STR save (DC 12) or cannot move on their
    /// next turn. The grab is thrown before it lumbers forward.
    /// </summary>
    public class PumpkinBruteUnit : EnemyUnit
    {
        public const int VineSaveDC = 12;
        public const int VineRange = 3;
        public const int VineCooldownTurns = 2;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] BruteSaves = { 3, -1, 3, -3, 0, -2 };

        private int vineCooldown;

        protected override int[] SaveProfile => BruteSaves;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Pumpkin Brute";
                maxHP = 38;
                currentHP = maxHP;
                armorClass = 13;
                movementRange = 3;
                attackBonus = 5;
                ConfigureDamageDice(2, 6, 2);
            }
            vineCooldown = 0;
            base.InitializeUnit();
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            gridManager = gridManager != null ? gridManager : GridManager.Instance;
            if (IsAlive && gridManager != null)
            {
                if (vineCooldown > 0) vineCooldown--;
                PlayerUnit target = FindClosestPlayer(gridManager);
                if (target != null && target.IsAlive && vineCooldown <= 0)
                {
                    int distance = gridManager.GetDistance(gridPosition, target.GridPosition);
                    if (distance >= 2 && distance <= VineRange && CanAttackFrom(gridPosition, target.GridPosition, gridManager))
                    {
                        VineGrab(target);
                    }
                }
            }
            base.ExecuteTurnAction(gridManager, abilityExecutor);
        }

        /// <summary>Vine Grab: STR save (DC 12) or Immobilized through the hero's next turn.</summary>
        public void VineGrab(PlayerUnit target)
        {
            if (target == null || !target.IsAlive) return;
            vineCooldown = VineCooldownTurns;
            FaceTowards(target.transform.position);
            TrySetAnimatorTrigger("CastSpell");
            EnemyTactics.Log($"{unitName} lashes a vine round {target.UnitName}'s legs (STR save, DC {VineSaveDC})!");
            CombatRules.RollHeroSave(target, HeroAttribute.Strength, VineSaveDC, "Vine Grab / Strength save", save =>
            {
                if (target == null || !target.IsAlive) return;
                if (save.isSuccess)
                {
                    EnemyTactics.Log($"{target.UnitName} tears free of the vine.");
                    return;
                }
                target.StatusEffects?.ApplyEffect(StatusEffectType.Immobilized, 1);
                EnemyTactics.Log($"The vine holds {target.UnitName} fast: no moving next turn!");
            });
        }
    }
}
