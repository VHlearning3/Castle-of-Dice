using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// A swarm of bats (script v2, section 8; the Cave Bat Swarm of the Ironridge Mine is the same creature): 10 HP,
    /// AC 12, fast and flying, so it crosses the field in a straight line over anything in the way and gives nobody a
    /// reaction attack. Its bite is weak (1d4) but a hit leaves the hero Blinded for a round.
    /// </summary>
    public class BatSwarmUnit : EnemyUnit
    {
        public const int BlindRounds = 1;

        [SerializeField] private string displayName = "Bat Swarm";

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] BatSaves = { -2, 3, 0, -4, 1, -3 };

        protected override int[] SaveProfile => BatSaves;
        public override int ExperienceValue => ExperienceTable.VerminXP;
        protected override bool ProvokesReactions => false;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = displayName;
                maxHP = 10;
                currentHP = maxHP;
                armorClass = 12;
                movementRange = 6;
                attackBonus = 3;
                ConfigureDamageDice(1, 4, 0);
                ConfigureInitiative(2);
            }
            base.InitializeUnit();
        }

        /// <summary>Flies straight to the free tile next to the target that is nearest to the swarm, over obstacles.</summary>
        protected override void MoveTowardsTarget(Vector2Int targetPos, GridManager gridManager)
        {
            GridTile best = null;
            int bestScore = int.MaxValue;
            foreach (KeyValuePair<Vector2Int, GridTile> kvp in gridManager.Tiles)
            {
                GridTile t = kvp.Value;
                if (t == null || !t.IsWalkable || t.IsOccupied) continue;
                int flight = gridManager.GetDistance(gridPosition, t.GridPosition);
                if (flight > MovementRange) continue;
                // nearest to the prey first, then the shortest flight
                int score = gridManager.GetDistance(t.GridPosition, targetPos) * 100 + flight;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = t;
                }
            }
            if (best == null || best == currentTile) return;
            if (gridManager.GetDistance(best.GridPosition, targetPos) >= gridManager.GetDistance(gridPosition, targetPos)) return;

            Vector3 from = transform.position;
            MoveToTile(best);
            if (Application.isPlaying)
            {
                AbilityVfx.PlayPushSlide(this, from);
                HoldAsWalking(0.45f);
            }
        }

        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            PlayAttackAnimation();
            DiceResult bite = ResolveBasicAttack(target, "swarms over");
            if (bite.isSuccess && target.IsAlive)
            {
                target.StatusEffects?.ApplyEffect(StatusEffectType.Blind, BlindRounds);
                EnemyTactics.Log($"Wings beat round {target.UnitName}'s head: Blinded for a round!");
            }
        }
    }
}
