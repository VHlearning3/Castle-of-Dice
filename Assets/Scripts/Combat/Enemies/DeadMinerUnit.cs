using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// A Dead Miner of the Ironridge Mine: slow and hard to put down (26 HP, AC 11, move 3, pickaxe 1d10+2).
    /// Undead Fortitude: the first blow that would destroy it forces a CON save (DC 5 + the damage, at most 18); on a
    /// success it stays up with 1 HP. A critical hit or fire gives it no such chance.
    /// </summary>
    public class DeadMinerUnit : EnemyUnit
    {
        public const int FortitudeBaseDC = 5;
        public const int FortitudeMaxDC = 18;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] MinerSaves = { 2, -2, 3, -4, -2, -3 };

        private bool fortitudeUsed;

        protected override int[] SaveProfile => MinerSaves;
        public override int ExperienceValue => ExperienceTable.DeadMinerXP;

        /// <summary>Whether Undead Fortitude has been tested in this fight.</summary>
        public bool FortitudeUsed => fortitudeUsed;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Dead Miner";
                maxHP = 26;
                currentHP = maxHP;
                armorClass = 11;
                movementRange = 3;
                attackBonus = 4;
                ConfigureDamageDice(1, 10, 2);
                ConfigureInitiative(-1);
            }
            fortitudeUsed = false;
            base.InitializeUnit();
        }

        public override void TakeDamage(int amount, bool isCritical = false)
        {
            if (IsAlive && amount >= currentHP && !fortitudeUsed && !isCritical && !CombatRules.IsFireDamage && currentHP > 1)
            {
                fortitudeUsed = true;
                int dc = Mathf.Min(FortitudeMaxDC, FortitudeBaseDC + amount);
                DiceResult save = CombatRules.RollEnemySave(this, HeroAttribute.Constitution, dc, "being destroyed (Undead Fortitude)");
                if (save.isSuccess)
                {
                    amount = currentHP - 1;
                    EnemyTactics.Log($"{unitName} should have fallen, but it shambles on (1 HP)!");
                }
            }
            base.TakeDamage(amount, isCritical);
        }
    }
}
