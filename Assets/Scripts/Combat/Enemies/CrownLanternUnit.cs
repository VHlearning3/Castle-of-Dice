using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Mother Hollow's crown-lantern in phase 2: it floats beside her, does nothing but feed her, and can be attacked
    /// like any enemy (10 HP, AC 12). Breaking it stops her healing.
    /// </summary>
    public class CrownLanternUnit : EnemyUnit
    {
        // STR, DEX, CON, INT, WIS, CHA: an object, it fails what it must roll
        private static readonly int[] LanternSaves = { -5, -5, 0, -5, -5, -5 };

        protected override int[] SaveProfile => LanternSaves;
        public override int ExperienceValue => 0;
        protected override bool ProvokesReactions => false;

        public override void InitializeUnit()
        {
            unitName = "Crown-Lantern";
            if (maxHP == 20) maxHP = 10;
            currentHP = maxHP;
            armorClass = 12;
            movementRange = 0;
            DropsLoot = false;
            base.InitializeUnit();
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            OnTurnActionFinished();
        }

        public override void MakeOpportunityAttack(PlayerUnit target)
        {
        }

        public override void Die()
        {
            bool wasAlive = !isDead;
            base.Die();
            if (wasAlive && !HasFled) EnemyTactics.Log("The crown-lantern bursts in a shower of sparks. Mother Hollow's stolen light is gone!");
        }
    }
}
