using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// A Smuggler Powderman (18 HP, AC 12, move 3): he keeps 2 to 4 tiles away. Every other turn he lobs a powder bomb
    /// at a hero: 2d6 in the 3x3, DEX save (DC 12) halves, the same blast as a Bomb Gourd (it would hurt his mates too,
    /// so he holds it while one of them stands next to the target). Between bombs he throws knives (1d4+2).
    /// </summary>
    public class SmugglerPowderman : EnemyUnit
    {
        public const int ThrowRange = 4;
        public const int BombEveryTurns = 2;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] PowdermanSaves = { 0, 2, 1, 1, 0, 0 };

        private int turnsTaken;

        protected override int[] SaveProfile => PowdermanSaves;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Smuggler Powderman";
                maxHP = 18;
                currentHP = maxHP;
                armorClass = 12;
                movementRange = 3;
                attackBonus = 4;
                ConfigureAttackRange(ThrowRange);
                ConfigureDamageDice(1, 4, 2);
            }
            turnsTaken = 0;
            base.InitializeUnit();
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            if (IsAlive) turnsTaken++;
            base.ExecuteTurnAction(gridManager, abilityExecutor);
        }

        /// <summary>Whether this turn's throw is a bomb: every other turn, from 2+ tiles, with no mate in the blast.</summary>
        public bool WouldThrowBomb(PlayerUnit target)
        {
            GridManager grid = GridManager.Instance;
            if (target == null || grid == null || turnsTaken % BombEveryTurns != 1) return false;
            if (grid.GetDistance(gridPosition, target.GridPosition) < 2) return false;
            return !EnemyTactics.AllyNextTo(this, target);
        }

        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            FaceTowards(target.transform.position);
            PlayAttackAnimation();
            if (WouldThrowBomb(target))
            {
                if (Application.isPlaying) AbilityVfx.PlayRangedBolt(this, target, true);
                EnemyTactics.Blast(target.GridPosition, this, BombGourdUnit.BlastDiceCount, BombGourdUnit.BlastDiceSides, BombGourdUnit.BlastSaveDC,
                    unitName + " lobs a powder bomb");
                return;
            }
            ResolveBasicAttack(target, "throws a knife at");
        }
    }
}
