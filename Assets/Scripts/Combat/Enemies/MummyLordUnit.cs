using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Lord Aldous Vargrave, the mummy in the Skull Gate's tomb (script v2, section 8; elite, 50 HP, AC 13, 1d10+3).
    /// Mummy's Curse: his blow forces a WIS save (DC 12), and a hero who fails heals only half as much for 2 rounds.
    /// Wrappings: every third turn he throws his bandages at a hero up to 3 tiles away, STR save (DC 13) or held fast
    /// for their next turn. Dry linen burns: Fireball, the Scroll of Embers, burning ground and blasts deal half again as much.
    /// </summary>
    public class MummyLordUnit : EnemyUnit
    {
        public const int CurseSaveDC = 12;
        public const int CurseRounds = 2;
        public const int WrappingsSaveDC = 13;
        public const int WrappingsRange = 3;
        public const int WrappingsEveryTurns = 3;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] MummySaves = { 3, -1, 3, -2, 2, 1 };

        private int turnsTaken;

        protected override int[] SaveProfile => MummySaves;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Lord Aldous Vargrave";
                maxHP = 50;
                currentHP = maxHP;
                armorClass = 13;
                movementRange = 3;
                attackBonus = 5;
                ConfigureDamageDice(1, 10, 3);
            }
            turnsTaken = 0;
            base.InitializeUnit();
        }

        /// <summary>Fire deals half again as much (rounded up).</summary>
        public static int FireDamage(int amount) => amount + (amount + 1) / 2;

        public override void TakeDamage(int amount, bool isCritical = false)
        {
            if (amount > 0 && IsAlive && CombatRules.IsFireDamage)
            {
                amount = FireDamage(amount);
                EnemyTactics.Log($"{unitName}'s dry wrappings catch fire: {amount} damage!");
            }
            base.TakeDamage(amount, isCritical);
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            gridManager = gridManager != null ? gridManager : GridManager.Instance;
            if (IsAlive && gridManager != null)
            {
                turnsTaken++;
                PlayerUnit target = FindClosestPlayer(gridManager);
                if (target != null && target.IsAlive && turnsTaken % WrappingsEveryTurns == 1)
                {
                    int distance = gridManager.GetDistance(gridPosition, target.GridPosition);
                    if (distance >= 2 && distance <= WrappingsRange && CanAttackFrom(gridPosition, target.GridPosition, gridManager))
                    {
                        Wrappings(target);
                    }
                }
            }
            base.ExecuteTurnAction(gridManager, abilityExecutor);
        }

        /// <summary>Wrappings: STR save (DC 13) or Immobilized through the hero's next turn.</summary>
        public void Wrappings(PlayerUnit target)
        {
            if (target == null || !target.IsAlive) return;
            FaceTowards(target.transform.position);
            TrySetAnimatorTrigger("CastSpell");
            EnemyTactics.Log($"{unitName}'s wrappings snake out at {target.UnitName} (STR save, DC {WrappingsSaveDC})!");
            CombatRules.RollHeroSave(target, HeroAttribute.Strength, WrappingsSaveDC, "Wrappings / Strength save", save =>
            {
                if (target == null || !target.IsAlive) return;
                if (save.isSuccess)
                {
                    EnemyTactics.Log($"{target.UnitName} rips the bandages away.");
                    return;
                }
                target.StatusEffects?.ApplyEffect(StatusEffectType.Immobilized, 1);
                EnemyTactics.Log($"The bandages bind {target.UnitName}: no moving next turn!");
            });
        }

        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            PlayAttackAnimation();
            DiceResult blow = ResolveBasicAttack(target, "strikes");
            if (!blow.isSuccess || !target.IsAlive || !IsAlive) return;
            if (target.StatusEffects != null && target.StatusEffects.HasEffect(StatusEffectType.MummyCurse)) return;
            Curse(target);
        }

        /// <summary>Mummy's Curse: WIS save (DC 12) or healing is halved for 2 rounds.</summary>
        public void Curse(PlayerUnit target)
        {
            EnemyTactics.Log($"Grave dust clings to {target.UnitName}'s wound (WIS save, DC {CurseSaveDC})!");
            CombatRules.RollHeroSave(target, HeroAttribute.Wisdom, CurseSaveDC, "Mummy's Curse / Wisdom save", save =>
            {
                if (target == null || !target.IsAlive) return;
                if (save.isSuccess)
                {
                    EnemyTactics.Log($"{target.UnitName} shakes the curse off.");
                    return;
                }
                target.StatusEffects?.ApplyEffect(StatusEffectType.MummyCurse, CurseRounds);
                EnemyTactics.Log($"Mummy's Curse: {target.UnitName} heals only half as much for {CurseRounds} rounds!");
            });
        }
    }
}
