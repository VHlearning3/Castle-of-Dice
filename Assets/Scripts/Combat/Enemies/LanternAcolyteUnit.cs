using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// The Hollow Harvest's Lantern Acolyte (script v2, section 8): a cultist who keeps back and throws Lantern Flare
    /// (an attack roll, 1d6+2, 5 tiles). Every other turn it would rather light a pumpkin: an unlit Gourdling, Bomb Gourd or
    /// Pumpkin Brute within 5 tiles glows and bites for +1d4 for the rest of the fight. Like every cultist it mends a
    /// badly hurt ally and may lose its nerve.
    /// </summary>
    public class LanternAcolyteUnit : CultistCaster
    {
        public const int FlareRange = 5;
        public const int LitBonusDieSides = 4;

        private int turnsTaken;

        public override void InitializeUnit()
        {
            base.InitializeUnit();
            if (unitName == "Curse Cultist") unitName = "Lantern Acolyte";
            if (armorClass == 11) armorClass = 12;
            ConfigureAttackRange(FlareRange);
            ConfigureDamageDice(1, 6, 2);
            attackBonus = Mathf.Max(attackBonus, 4);
            turnsTaken = 0;
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            gridManager = gridManager != null ? gridManager : GridManager.Instance;
            if (IsAlive && gridManager != null)
            {
                turnsTaken++;
                if (turnsTaken % 2 == 1 && TryLightPumpkin(gridManager))
                {
                    OnTurnActionFinished();
                    return;
                }
            }
            base.ExecuteTurnAction(gridManager, abilityExecutor);
        }

        /// <summary>Lights the nearest unlit pumpkin within <see cref="FlareRange"/>. Returns true when it did.</summary>
        public bool TryLightPumpkin(GridManager grid)
        {
            TurnManager tm = TurnManager.Instance;
            if (grid == null || tm == null) return false;
            EnemyUnit pick = null;
            int best = int.MaxValue;
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (!(units[i] is EnemyUnit ally) || ally == this || !ally.IsAlive) continue;
                if (!EnemyTactics.IsPumpkin(ally) || ally.BonusDamageDieSides > 0) continue;
                int d = grid.GetDistance(gridPosition, ally.GridPosition);
                if (d <= FlareRange && d < best)
                {
                    best = d;
                    pick = ally;
                }
            }
            if (pick == null) return false;

            FaceTowards(pick.transform.position);
            TrySetAnimatorTrigger("CastSpell");
            pick.SetBonusDamageDie(LitBonusDieSides);
            if (Application.isPlaying)
            {
                AbilityVfx.PlayRangedBolt(this, pick, true);
                LitPumpkinGlow.Attach(pick);
            }
            EnemyTactics.Log($"{unitName} lights {pick.UnitName}: it burns from within and hits for +1d{LitBonusDieSides}!");
            return true;
        }

        /// <summary>Lantern Flare: an ordinary ranged attack roll.</summary>
        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            PlayAttackAnimation();
            FaceTowards(target.transform.position);
            ResolveBasicAttack(target, "hurls lantern fire at");
        }
    }
}
