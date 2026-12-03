using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// A Bog Wisp (script v2, section 8): a light over the marsh, 8 HP but AC 15. It never walks: each turn it flickers
    /// to a spot 3 to 4 tiles from a hero and lures them (WIS save, DC 11). A hero who fails stumbles 2 tiles towards
    /// it and its cold fire burns them for 1d4. Flickering gives nobody a reaction attack.
    /// </summary>
    public class BogWispUnit : EnemyUnit
    {
        public const int LureSaveDC = 11;
        public const int LureTiles = 2;
        public const int LureRange = 5;
        public const int MaxBlink = 6;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] WispSaves = { -3, 4, 0, 0, 2, 0 };

        protected override int[] SaveProfile => WispSaves;
        public override int ExperienceValue => ExperienceTable.VerminXP;
        protected override bool ProvokesReactions => false;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Bog Wisp";
                maxHP = 8;
                currentHP = maxHP;
                armorClass = 15;
                movementRange = 0;
                attackBonus = 4;
                ConfigureAttackRange(LureRange);
                ConfigureDamageDice(1, 4, 0);
                ConfigureInitiative(3);
            }
            base.InitializeUnit();
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            gridManager = gridManager != null ? gridManager : GridManager.Instance;
            PlayerUnit target = IsAlive && gridManager != null ? FindClosestPlayer(gridManager) : null;
            if (target == null || !target.IsAlive)
            {
                OnTurnActionFinished();
                return;
            }

            GridTile spot = EnemyTactics.FreeTile(gridManager, target.GridPosition, 3, 4, gridPosition, random: true, within: gridPosition, withinRange: MaxBlink);
            if (spot != null && spot != currentTile)
            {
                Vector3 from = transform.position;
                MoveToTile(spot);
                if (Application.isPlaying) AbilityVfx.PlayBlink(this, from);
            }
            FaceTowards(target.transform.position);

            if (gridManager.GetDistance(gridPosition, target.GridPosition) <= LureRange)
            {
                HoldAsWalking(0.5f, () => Lure(target, gridManager));
            }
            WhenWalkFinished(OnTurnActionFinished);
        }

        /// <summary>The lure: WIS save or stumble <see cref="LureTiles"/> tiles towards the wisp and burn for 1d4.</summary>
        public void Lure(PlayerUnit target, GridManager grid)
        {
            if (!IsAlive || target == null || !target.IsAlive || grid == null) return;
            PlayAttackAnimation();
            EnemyTactics.Log($"{unitName} dances before {target.UnitName}: \"this way... this way...\" (WIS save, DC {LureSaveDC})");
            CombatRules.RollHeroSave(target, HeroAttribute.Wisdom, LureSaveDC, "Bog Wisp's lure / Wisdom save", save =>
            {
                if (target == null || !target.IsAlive) return;
                if (save.isSuccess)
                {
                    EnemyTactics.Log($"{target.UnitName} looks away from the light.");
                    return;
                }
                int moved = PullTowards(target, grid);
                target.TakeDamage(RollAttackDamage());
                EnemyTactics.Log(moved > 0
                    ? $"{target.UnitName} stumbles {moved} {(moved == 1 ? "tile" : "tiles")} after the light, and its cold fire burns."
                    : $"The wisp's cold fire burns {target.UnitName}.");
            });
        }

        /// <summary>Moves the hero up to <see cref="LureTiles"/> free tiles along the path to the wisp. Returns the tiles moved.</summary>
        private int PullTowards(PlayerUnit target, GridManager grid)
        {
            System.Collections.Generic.List<GridTile> path = grid.FindPath(target.GridPosition, gridPosition);
            if (path == null || path.Count == 0) return 0;
            GridTile stop = null;
            int moved = 0;
            for (int i = 0; i < path.Count && i < LureTiles; i++)
            {
                if (path[i] == null || !path[i].IsWalkable || path[i].IsOccupied) break;
                stop = path[i];
                moved = i + 1;
            }
            if (stop == null) return 0;
            Vector3 from = target.transform.position;
            target.MoveToTile(stop);
            if (Application.isPlaying) AbilityVfx.PlayPushSlide(target, from);
            return moved;
        }
    }
}
