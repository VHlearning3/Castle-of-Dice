using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Lord Casimir Vargrave as an enemy, only on the hunter's path (script v2, sections 7.4 and 8; 60 HP, AC 15).
    /// Bite: 1d8+3, and he heals half of what it drains. Mist Step: every other turn he dissolves into mist and
    /// reappears beside his prey (a teleport, like the Shadow Witch: no reaction attack). At half health he calls a
    /// Bat Swarm (one, once). In the first fight, in the marsh, he does not stay to die: at half health he breaks
    /// into bats and flies off; in his own hall he fights to the end.
    /// </summary>
    public class CasimirBoss : EnemyUnit
    {
        public const int MistStepRange = 6;
        public const int MistStepEveryTurns = 2;
        public const int MarshDuelXP = 100;
        private const float MistSettleSeconds = 0.55f;

        [Tooltip("The marsh duel: at half health he flies off instead of calling his bats.")]
        [SerializeField] private bool fleesAtHalfHealth;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] VampireSaves = { 3, 4, 2, 2, 3, 4 };

        private int turnsTaken;
        private bool calledBats;
        private BatSwarmUnit bats;

        protected override int[] SaveProfile => VampireSaves;
        public override int ExperienceValue => fleesAtHalfHealth ? MarshDuelXP : ExperienceTable.CasimirXP;

        /// <summary>True for the marsh duel he flies away from.</summary>
        public bool FleesAtHalfHealth
        {
            get => fleesAtHalfHealth;
            set => fleesAtHalfHealth = value;
        }

        /// <summary>Whether he has called his bats in this fight.</summary>
        public bool CalledBats => calledBats;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant" || maxHP == 20)
            {
                unitName = "Lord Casimir Vargrave";
                maxHP = 60;
                armorClass = 15;
                movementRange = 4;
                attackBonus = 6;
                ConfigureDamageDice(1, 8, 3);
                ConfigureInitiative(3);
            }
            currentHP = maxHP;
            turnsTaken = 0;
            calledBats = false;
            if (bats != null) EnemyTactics.Dismiss(bats);
            bats = null;
            base.InitializeUnit();
        }

        public override void TakeDamage(int amount, bool isCritical = false)
        {
            base.TakeDamage(amount, isCritical);
            if (!IsAlive || calledBats || currentHP > maxHP / 2) return;
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive) return;
            calledBats = true;

            if (fleesAtHalfHealth)
            {
                Flee("Casimir sighs, folds into a cloud of bats and swirls away over the water: \"The invitation stands, hunter!\"", "BATS!");
                return;
            }

            GridManager grid = GridManager.Instance;
            GridTile tile = EnemyTactics.FreeTile(grid, gridPosition, 1, 2, gridPosition);
            if (tile == null) return;
            bats = EnemyTactics.Summon<BatSwarmUnit>(EnemyTactics.BatSwarm, tile, transform.position + transform.forward);
            if (bats != null) EnemyTactics.Log("Casimir flings his cloak wide: \"Children of the night, do be useful.\" A swarm of bats pours from the rafters!");
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            if (IsAlive) turnsTaken++;
            base.ExecuteTurnAction(gridManager, abilityExecutor);
        }

        /// <summary>
        /// Every other turn his move is Mist Step: straight to the free tile beside his prey, up to
        /// <see cref="MistStepRange"/> tiles away, with no reaction attack. Otherwise he walks like anyone.
        /// </summary>
        protected override void MoveTowardsTarget(Vector2Int targetPos, GridManager gridManager)
        {
            if (turnsTaken % MistStepEveryTurns == 1 && MistStep(targetPos, gridManager)) return;
            base.MoveTowardsTarget(targetPos, gridManager);
        }

        /// <summary>Mist Step to a free tile next to <paramref name="targetPos"/>. Returns false when none is in range.</summary>
        public bool MistStep(Vector2Int targetPos, GridManager grid)
        {
            GridTile tile = EnemyTactics.FreeTile(grid, targetPos, 1, 1, gridPosition, within: gridPosition, withinRange: MistStepRange);
            if (tile == null || tile == currentTile) return false;
            Vector3 from = transform.position;
            int tiles = grid.GetDistance(gridPosition, tile.GridPosition);
            MoveToTile(tile);
            EnemyTactics.Log($"Casimir dissolves into mist and steps out of it {tiles} {(tiles == 1 ? "tile" : "tiles")} away (Mist Step).");
            if (Application.isPlaying)
            {
                AbilityVfx.PlayMalakorTeleport(this, from);
                HoldAsWalking(MistSettleSeconds);
            }
            return true;
        }

        /// <summary>Bite: he heals half of the damage it deals.</summary>
        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            PlayAttackAnimation();
            int before = target.CurrentHP;
            DiceResult bite = ResolveBasicAttack(target, "bites");
            int drained = Mathf.Max(0, before - target.CurrentHP);
            if (bite.isSuccess && drained > 1 && IsAlive && currentHP < maxHP)
            {
                int heal = drained / 2;
                Heal(heal);
                if (Application.isPlaying) AbilityVfx.PlayPotionHeal(this);
                EnemyTactics.Log($"Casimir drinks deep and heals {heal}.");
            }
        }
    }
}
