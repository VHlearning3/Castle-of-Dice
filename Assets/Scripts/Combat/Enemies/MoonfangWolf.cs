using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// The Moonfang Wolf of the Elderwood (map expansion, 2026-12-03): an elite, silver-pale pack leader. 34 HP, AC 13,
    /// move 6, bite 2d6+2 with the pack's Advantage. Pounce: a bitten hero makes a STR save (DC 12) or is knocked down
    /// and cannot move on their next turn. At half health it howls at the moon once: every hero within 4 tiles makes a
    /// WIS save (DC 12) or is shaken (Blinded for a round).
    /// </summary>
    public class MoonfangWolf : WolfUnit
    {
        public const int PounceSaveDC = 12;
        public const int HowlSaveDC = 12;
        public const int HowlRange = 4;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] MoonfangSaves = { 3, 3, 2, -3, 2, 0 };

        private bool hasHowled;

        protected override int[] SaveProfile => MoonfangSaves;
        public override int ExperienceValue => ExperienceTable.MoonfangXP;

        /// <summary>Whether the howl at half health has been used in this fight.</summary>
        public bool HasHowled => hasHowled;

        public override void InitializeUnit()
        {
            base.InitializeUnit();
            if (unitName == "Grey Wolf") unitName = "Moonfang Wolf";
            if (maxHP <= 20) maxHP = 34;
            currentHP = maxHP;
            if (armorClass == 12) armorClass = 13;
            attackBonus = Mathf.Max(attackBonus, 5);
            ConfigureDamageDice(2, 6, 2);
            ConfigureInitiative(3);
            hasHowled = false;
        }

        public override void TakeDamage(int amount, bool isCritical = false)
        {
            base.TakeDamage(amount, isCritical);
            if (IsAlive && !hasHowled && currentHP <= maxHP / 2) Howl();
        }

        /// <summary>The howl: heroes within <see cref="HowlRange"/> make a WIS save (DC 12) or are Blinded for a round.</summary>
        public void Howl()
        {
            TurnManager tm = TurnManager.Instance;
            GridManager grid = GridManager.Instance;
            if (hasHowled || tm == null || !tm.IsCombatActive || grid == null) return;
            hasHowled = true;
            EnemyTactics.Log($"{unitName} throws back its head and howls. The moonlight seems to bend (WIS save, DC {HowlSaveDC})!");
            if (Application.isPlaying) Audio.GameAudioHooks.Play("WolfHowl", transform.position);
            CombatUnit[] units = new CombatUnit[tm.ActiveUnits.Count];
            for (int i = 0; i < units.Length; i++) units[i] = tm.ActiveUnits[i];
            for (int i = 0; i < units.Length; i++)
            {
                if (!(units[i] is PlayerUnit hero) || !hero.IsAlive) continue;
                if (grid.GetDistance(gridPosition, hero.GridPosition) > HowlRange) continue;
                CombatRules.RollHeroSave(hero, HeroAttribute.Wisdom, HowlSaveDC, "Moonfang's howl / Wisdom save", save =>
                {
                    if (hero == null || !hero.IsAlive || save.isSuccess) return;
                    hero.StatusEffects?.ApplyEffect(StatusEffectType.Blind, 1);
                    EnemyTactics.Log($"The howl shakes {hero.UnitName}: Blinded for a round!");
                });
            }
        }

        protected override void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;
            int before = target.CurrentHP;
            base.PerformAttack(target, abilityExecutor);
            if (!IsAlive || !target.IsAlive || target.CurrentHP >= before) return;
            CombatRules.RollHeroSave(target, HeroAttribute.Strength, PounceSaveDC, "Pounce / Strength save", save =>
            {
                if (target == null || !target.IsAlive || save.isSuccess) return;
                target.StatusEffects?.ApplyEffect(StatusEffectType.Immobilized, 1);
                EnemyTactics.Log($"{unitName} bears {target.UnitName} to the ground: no moving next turn!");
            });
        }
    }
}
