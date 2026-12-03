using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Mother Hollow, mistress of the Hollow Harvest (script v2, act 6; 55 HP, AC 14, Lantern Bolt 2d6 at 5 tiles).
    /// Phase 1: Harvest Call, every other turn a new Gourdling climbs out of the pumpkins while fewer than 2 pumpkins
    /// stand. Phase 2 (half health): she drinks the stolen light. Her crown-lantern floats free (10 HP, AC 12) and
    /// heals her 1d8 a round until it is broken, and every other turn her Sleep Gaze (WIS DC 13) puts a hero to sleep
    /// for a turn (a blow wakes them). When she falls, her pumpkins go dark with her.
    /// The hero's words before the fight count: no lantern shield (-12 HP), a swapped crown (no healing), cowed
    /// pumpkins (no helper, the first Harvest Call fails). A freed Casimir helps every other round until dawn breaks
    /// on round 8. On the hunter's path (Casimir slain) she has his heart: +20 HP and phase 2 from the first turn.
    /// </summary>
    public class MotherHollowBoss : EnemyUnit
    {
        public const int HunterBonusHP = 20;
        public const int NoShieldHPCut = 12;
        public const int HarvestEveryTurns = 2;
        public const int MaxPumpkins = 2;
        public const int SleepSaveDC = 13;
        public const int SleepRange = 5;
        public const int HealDieSides = 8;
        public const int DawnRound = 8;
        public const int CasimirHelpEveryRounds = 2;

        // STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] HollowSaves = { 0, 1, 2, 3, 4, 3 };

        private readonly List<EnemyUnit> harvested = new List<EnemyUnit>();
        private int baseMaxHP = -1;
        private int turnsTaken;
        private bool phaseTwo;
        private bool dawnBroke;
        private bool firstCallSpent;
        private bool dying;
        private CrownLanternUnit crown;
        private GameObject casimirFigure;

        protected override int[] SaveProfile => HollowSaves;
        public override int ExperienceValue => ExperienceTable.MotherHollowXP;

        /// <summary>Whether she has drunk the stolen light.</summary>
        public bool IsPhaseTwo => phaseTwo;

        /// <summary>Her crown-lantern while it floats beside her in phase 2 (null before, and once it is broken).</summary>
        public CrownLanternUnit Crown => crown != null && crown.IsAlive ? crown : null;

        /// <summary>Whether dawn has broken through the stained glass (round 8).</summary>
        public bool DawnBroke => dawnBroke;

        /// <summary>Gourdlings her Harvest Call has raised in this fight.</summary>
        public int HarvestedCount => harvested.Count;

        /// <summary>The hunter's path: the hero killed Casimir, and the cult took his heart.</summary>
        public static bool HunterPath => StoryFlags.Has(VargraveQuest.CasimirSlainFlag);

        /// <summary>Whether a freed Casimir fights at the hero's side (until dawn).</summary>
        public static bool CasimirHelps => StoryFlags.Has(VargraveQuest.CasimirFreedFlag) && !HunterPath;

        public override void InitializeUnit()
        {
            if (unitName == "Combatant")
            {
                unitName = "Mother Hollow";
                maxHP = 55;
                armorClass = 14;
                movementRange = 3;
                attackBonus = 5;
                ConfigureAttackRange(5);
                ConfigureDamageDice(2, 6, 0);
            }
            if (baseMaxHP < 0) baseMaxHP = maxHP;
            PrepareForFight();
            base.InitializeUnit();
        }

        /// <summary>
        /// Sets her health from the story (called again right before the fight, after the hero has had their say) and
        /// clears what an earlier attempt left behind.
        /// </summary>
        public void PrepareForFight()
        {
            if (baseMaxHP < 0) baseMaxHP = maxHP;
            maxHP = Mathf.Max(1, baseMaxHP + (HunterPath ? HunterBonusHP : 0) - (StoryFlags.Has(VargraveQuest.HollowShieldBrokenFlag) ? NoShieldHPCut : 0));
            currentHP = maxHP;
            DismissSummons();
            turnsTaken = 0;
            phaseTwo = false;
            dawnBroke = false;
            firstCallSpent = false;
            dying = false;
            NotifyHealthChanged();
        }

        private void DismissSummons()
        {
            for (int i = 0; i < harvested.Count; i++) EnemyTactics.Dismiss(harvested[i]);
            harvested.Clear();
            if (crown != null) EnemyTactics.Dismiss(crown);
            crown = null;
            RemoveCasimirFigure(false);
        }

        public override void TakeDamage(int amount, bool isCritical = false)
        {
            base.TakeDamage(amount, isCritical);
            if (IsAlive && !phaseTwo && currentHP <= maxHP / 2) EnterPhaseTwo();
        }

        /// <summary>Phase 2: she drinks the stolen light, and her crown-lantern floats free unless it was swapped.</summary>
        public void EnterPhaseTwo()
        {
            if (phaseTwo || !IsAlive) return;
            phaseTwo = true;
            EnemyTactics.Log($"{unitName} lifts her crown-lantern and drinks the stolen light. Her eyes burn like harvest moons!");
            if (Application.isPlaying)
            {
                World.FloatingCombatText.Instance?.ShowText(transform.position + Vector3.up * 2.6f, "STOLEN LIGHT!", new Color(1f, 0.75f, 0.3f));
            }
            if (StoryFlags.Has(VargraveQuest.HollowNoHealFlag))
            {
                EnemyTactics.Log("The lantern in her crown is Tilda's empty one: it gives her nothing.");
                return;
            }

            GridManager grid = GridManager.Instance;
            GridTile tile = EnemyTactics.FreeTile(grid, gridPosition, 1, 2, gridPosition);
            if (tile == null) return;
            crown = EnemyTactics.Summon<CrownLanternUnit>(EnemyTactics.CrownLantern, tile, transform.position);
            if (crown != null) EnemyTactics.Log("Her crown-lantern floats free, feeding her. Break it to stop the healing!");
        }

        public override void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            gridManager = gridManager != null ? gridManager : GridManager.Instance;
            TurnManager tm = TurnManager.Instance;
            if (!IsAlive || gridManager == null || tm == null)
            {
                base.ExecuteTurnAction(gridManager, abilityExecutor);
                return;
            }

            turnsTaken++;
            int round = Mathf.Max(turnsTaken, tm.TurnCounter);
            if (HunterPath && !phaseTwo)
            {
                EnemyTactics.Log("Casimir Vargrave's heart beats in her lantern.");
                EnterPhaseTwo();
            }

            if (!dawnBroke && round >= DawnRound) BreakDawn();
            if (CasimirHelps && !dawnBroke && round % CasimirHelpEveryRounds == 0) CasimirHelp(gridManager);
            if (!IsAlive || !tm.IsCombatActive)
            {
                OnTurnActionFinished();
                return;
            }

            if (phaseTwo && Crown != null && currentHP < maxHP)
            {
                int heal = DiceSystem.RollDamage(1, HealDieSides);
                Heal(heal);
                if (Application.isPlaying) AbilityVfx.PlayPotionHeal(this);
                EnemyTactics.Log($"The crown-lantern pours light into {unitName}: she heals {heal}.");
            }

            if (turnsTaken % HarvestEveryTurns == 0) HarvestCall(gridManager);

            PlayerUnit target = FindClosestPlayer(gridManager);
            if (phaseTwo && turnsTaken % 2 == 1 && target != null && target.IsAlive
                && gridManager.GetDistance(gridPosition, target.GridPosition) <= SleepRange
                && (target.StatusEffects == null || !target.StatusEffects.HasEffect(StatusEffectType.Asleep)))
            {
                SleepGaze(target);
                OnTurnActionFinished();
                return;
            }
            base.ExecuteTurnAction(gridManager, abilityExecutor);
        }

        /// <summary>Harvest Call: a new Gourdling beside her while fewer than <see cref="MaxPumpkins"/> pumpkins stand. Returns it.</summary>
        public EnemyUnit HarvestCall(GridManager grid)
        {
            if (!IsAlive || grid == null) return null;
            if (StoryFlags.Has(VargraveQuest.HollowNoWaveFlag) && !firstCallSpent)
            {
                firstCallSpent = true;
                EnemyTactics.Log($"{unitName} calls the harvest, but her pumpkins hesitate and nothing stirs.");
                return null;
            }
            firstCallSpent = true;
            if (CountPumpkins() >= MaxPumpkins) return null;

            GridTile tile = EnemyTactics.FreeTile(grid, gridPosition, 1, 3, gridPosition);
            if (tile == null) return null;
            TrySetAnimatorTrigger("CastSpell");
            EnemyUnit gourd = EnemyTactics.Summon<EnemyUnit>(EnemyTactics.Gourdling, tile, transform.position + transform.forward,
                u => { if (u.UnitName == "Combatant") { u.ConfigureStats("Gourdling", 12, 11, 3, 3); u.ConfigureDamageDice(1, 6, 0); } });
            if (gourd == null) return null;
            harvested.Add(gourd);
            EnemyTactics.Log($"Harvest Call! {unitName} raps her staff, and a Gourdling claws its way out of the pumpkin pile.");
            return gourd;
        }

        private static int CountPumpkins()
        {
            TurnManager tm = TurnManager.Instance;
            if (tm == null) return 0;
            int n = 0;
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] is EnemyUnit e && e.IsAlive && EnemyTactics.IsPumpkin(e)) n++;
            }
            return n;
        }

        /// <summary>Sleep Gaze: WIS save (DC 13) or asleep for a turn; any blow wakes the sleeper.</summary>
        public void SleepGaze(PlayerUnit target)
        {
            if (target == null || !target.IsAlive) return;
            FaceTowards(target.transform.position);
            TrySetAnimatorTrigger("CastSpell");
            EnemyTactics.Log($"{unitName} turns her lantern eyes on {target.UnitName}: \"Sleep, little light.\" (WIS save, DC {SleepSaveDC})");
            CombatRules.RollHeroSave(target, HeroAttribute.Wisdom, SleepSaveDC, "Sleep Gaze / Wisdom save", save =>
            {
                if (target == null || !target.IsAlive) return;
                if (save.isSuccess)
                {
                    EnemyTactics.Log($"{target.UnitName} blinks the drowsiness away.");
                    return;
                }
                target.StatusEffects?.ApplyEffect(StatusEffectType.Asleep, 1);
                EnemyTactics.Log($"{target.UnitName} falls asleep on their feet: they lose their next turn unless a blow wakes them!");
            });
        }

        #region Casimir and the dawn

        /// <summary>
        /// Casimir's help (every other round until dawn): he blinds a pumpkin with his bats, or his Blood Lash tears
        /// 1d8+2 out of the crown-lantern or Mother Hollow herself.
        /// </summary>
        public void CasimirHelp(GridManager grid)
        {
            ShowCasimirFigure(grid);
            TurnManager tm = TurnManager.Instance;
            EnemyUnit pumpkin = null;
            if (tm != null)
            {
                IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i] is EnemyUnit e && e.IsAlive && EnemyTactics.IsPumpkin(e)
                        && (e.StatusEffects == null || !e.StatusEffects.HasEffect(StatusEffectType.Blind)))
                    {
                        pumpkin = e;
                        break;
                    }
                }
            }
            if (pumpkin != null && DiceSystem.RollDice(2) == 1)
            {
                pumpkin.StatusEffects?.ApplyEffect(StatusEffectType.Blind, 2);
                EnemyTactics.Log($"Casimir flicks his cloak and a flurry of bats blinds {pumpkin.UnitName}!");
                return;
            }

            EnemyUnit victim = Crown != null ? (EnemyUnit)Crown : this;
            int damage = DiceSystem.RollDamage(1, 8) + 2;
            EnemyTactics.Log($"Casimir: \"Madam, that is my grandfather's chair.\" His Blood Lash tears {damage} out of {victim.UnitName}!");
            if (Application.isPlaying)
            {
                World.FloatingCombatText.Instance?.ShowText(victim.transform.position + Vector3.up * 2.4f, "BLOOD LASH", new Color(0.85f, 0.1f, 0.15f));
            }
            victim.TakeDamage(damage);
        }

        /// <summary>Round 8: the sun comes through the stained glass and Casimir has to take to the shadows.</summary>
        public void BreakDawn()
        {
            if (dawnBroke) return;
            dawnBroke = true;
            if (CasimirHelps)
            {
                EnemyTactics.Log("Dawn breaks through the stained glass. Casimir hisses, wraps himself in his cloak and flees into the shadows: \"Finish it, hunter!\"");
                RemoveCasimirFigure(true);
            }
            else
            {
                EnemyTactics.Log("Dawn breaks through the stained glass, and the lanterns pale.");
            }
            if (Application.isPlaying) World.VargraveEncounters.ShowDawnLight(transform.position);
        }

        private void ShowCasimirFigure(GridManager grid)
        {
            if (casimirFigure != null || !Application.isPlaying || grid == null) return;
            PlayerUnit hero = Party.Leader;
            Vector2Int near = hero != null ? hero.GridPosition : gridPosition;
            GridTile tile = EnemyTactics.FreeTile(grid, near, 2, 4, gridPosition, random: true);
            if (tile == null) return;
            casimirFigure = World.VargraveEncounters.SpawnFigure(EnemyTactics.Casimir, grid.GetWorldPosition(tile.GridPosition), transform.position);
        }

        private void RemoveCasimirFigure(bool withSmoke)
        {
            if (casimirFigure == null) return;
            if (Application.isPlaying)
            {
                if (withSmoke) World.VargraveEncounters.Puff(casimirFigure.transform.position);
                Destroy(casimirFigure);
            }
            else DestroyImmediate(casimirFigure);
            casimirFigure = null;
        }

        #endregion

        /// <summary>When she falls her light goes out of everything she raised: the crown shatters and the pumpkins collapse.</summary>
        public override void Die()
        {
            if (isDead || dying) return;
            dying = true;
            currentHP = 0;
            TurnManager tm = TurnManager.Instance;
            if (tm != null && tm.IsCombatActive)
            {
                CombatUnit[] units = new CombatUnit[tm.ActiveUnits.Count];
                for (int i = 0; i < units.Length; i++) units[i] = tm.ActiveUnits[i];
                for (int i = 0; i < units.Length; i++)
                {
                    if (!(units[i] is EnemyUnit e) || e == this || !e.IsAlive) continue;
                    if (e is CrownLanternUnit) e.Flee("The crown-lantern shatters.", "SHATTERS!");
                    else if (EnemyTactics.IsPumpkin(e)) e.Flee($"{e.UnitName} goes dark and collapses.", "GOES DARK");
                }
            }
            RemoveCasimirFigure(true);
            base.Die();
        }
    }
}
