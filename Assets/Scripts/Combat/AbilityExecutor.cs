using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Core combat execution engine that resolves AbilitySO actions.
    /// Handles Warrior abilities (Sword Slash, Shield Block, War Cry, Iron Will),
    /// Mage spells (Fireball 3x3 AOE, Frostbite, Mana Shield, Blink),
    /// and Rogue skills (Backstab, Smoke Bomb, Poison Dagger, Shadow Step).
    /// Damage follows the spec's dice formulas (e.g. Sword Slash 2d6 + STR) via AbilitySO.RollDamage.
    /// Integrates directly with DiceSystem.RollD20 for hit checks vs Armor Class (AC). A hero's hit roll
    /// goes through <see cref="RerollableRoll"/>, so damage and effects come from the final roll even when
    /// the Rune of Reroll changes it.
    /// </summary>
    public class AbilityExecutor : MonoBehaviour
    {
        #region Singleton

        public static AbilityExecutor Instance { get; private set; }

        #endregion

        #region Constants

        /// <summary>Farthest a War Cry shockwave pushes an adjacent enemy (spec: 1-2 tiles).</summary>
        public const int WarCryMaxPushTiles = 2;

        /// <summary>Blink range used when the ability asset does not set one (spec: 5-7 tiles).</summary>
        public const int BlinkMaxRange = 7;

        /// <summary>Shadow Step range used when the ability asset does not set one (spec: 3 tiles).</summary>
        public const int ShadowStepRange = 3;

        /// <summary>Sneak Attack dice Backstab adds out of a Shadow Step or against a blinded target (2d6, Vili 2026-10-08).</summary>
        public const int SneakAttackDiceCount = 2;
        public const int SneakAttackDiceSides = 6;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        #endregion

        #region Primary Execution Entry Point

        /// <summary>
        /// Resolves an ability triggered by a caster targeting a grid position or unit.
        /// Evaluates range, D20 hit checks vs AC, damage calculation, status effects, and special mechanics.
        /// </summary>
        /// <param name="caster">The unit initiating the action.</param>
        /// <param name="ability">The AbilitySO data definition.</param>
        /// <param name="targetGridPos">Selected target coordinate on the grid.</param>
        /// <returns>True if the ability resolved (or its hit roll is waiting on the reroll choice), false if out of range or invalid.</returns>
        public bool ExecuteAbility(CombatUnit caster, AbilitySO ability, Vector2Int targetGridPos)
        {
            if (caster == null || ability == null) return false;

            GridManager grid = GridManager.Instance;
            if (grid == null)
            {
                Debug.LogError("[AbilityExecutor] GridManager instance not found.");
                return false;
            }

            // Verify range (Self abilities always have range 0)
            int distance = grid.GetDistance(caster.GridPosition, targetGridPos);
            if (ability.TargetType != AbilityTargetType.Self && distance > ability.Range)
            {
                Debug.Log($"[AbilityExecutor] Target out of range! Distance: {distance}, Max Range: {ability.Range}");
                return false;
            }

            // Identify special named abilities by ID or fallback to standard profile
            string id = ability.AbilityID.ToLowerInvariant();

            // Face the target before the swing/cast
            if (ability.TargetType != AbilityTargetType.Self && targetGridPos != caster.GridPosition)
            {
                caster.FaceTowards(grid.GetWorldPosition(targetGridPos));
            }

            // Trigger animation on caster: the ability's own clip when the model has one (Elira's
            // mage_fireball etc.), otherwise the generic cast or swing
            if (caster.UnitAnimator != null && !caster.TrySetAnimatorTrigger(ability.BaseAbilityID))
            {
                if (ability.TargetType == AbilityTargetType.Self || ability.TargetsAllies || ability.AnimationTriggerName == "CastSpell" || id.Contains("cast") || id.Contains("spell") || id.Contains("fireball") || id.Contains("frost") || id.Contains("shield") || id.Contains("blink") || id.Contains("mana") || id.Contains("chains"))
                {
                    caster.UnitAnimator.SetTrigger("CastSpell");
                }
                else
                {
                    caster.UnitAnimator.SetTrigger("Attack");
                }
            }

            // The ability's own sound and the hero's shout (recorded clips, silent when there is none)
            CastleOfTheD20.Audio.GameAudioHooks.AbilityUsed(caster, ability);

            // --- Warrior Class Abilities ---
            if (id.Contains("shield_block"))
            {
                return ExecuteShieldBlock(caster, ability);
            }
            if (id.Contains("war_cry"))
            {
                return ExecuteWarCry(caster, ability, targetGridPos, grid);
            }
            if (id.Contains("iron_will"))
            {
                return ExecuteIronWill(caster, ability);
            }

            // --- Mage Class Abilities ---
            if (id.Contains("mana_shield"))
            {
                return ExecuteManaShield(caster, ability);
            }
            if (id.Contains("blink") || id.Contains("misty_step"))
            {
                return ExecuteBlink(caster, ability, targetGridPos, grid);
            }

            // --- New heroes: heals and buffs on a friendly hero (Healing Word, Bardic Inspiration, Barkskin ...) ---
            if (ability.TargetsAllies)
            {
                return ExecuteAllyAbility(caster, ability, targetGridPos, grid);
            }
            if (id.Contains("smoke_bomb"))
            {
                return ExecuteSmokeBomb(caster, ability, targetGridPos, grid);
            }
            if (ability.TargetType == AbilityTargetType.Area3x3 || id.Contains("fireball"))
            {
                return ExecuteArea3x3Ability(caster, ability, targetGridPos, grid);
            }

            // --- Rogue Class Abilities ---
            if (id.Contains("backstab"))
            {
                return ExecuteBackstab(caster, ability, targetGridPos, grid);
            }
            if (id.Contains("shadow_step") || id.Contains("shadowstep"))
            {
                return ExecuteShadowStep(caster, targetGridPos, grid, ability.Range > 0 ? ability.Range : ShadowStepRange);
            }

            // --- Standard / Fallback Execution (Single Target, Self, etc.) ---
            if (ability.TargetType == AbilityTargetType.Self)
            {
                return ExecuteSelfAbility(caster, ability);
            }

            return ExecuteSingleTargetAbility(caster, ability, targetGridPos, grid);
        }

        #endregion

        #region Hit Rolls

        /// <summary>
        /// Rolls to hit. A hero's roll may stop on the Rune of Reroll choice; <paramref name="onResolved"/>
        /// always receives the result that stands. Enemy rolls resolve at once.
        /// </summary>
        public static void RollToHit(CombatUnit caster, int bonus, int targetArmorClass, AdvantageType advantage, Action<DiceResult> onResolved)
        {
            string attacker = caster != null ? caster.UnitName : "Someone";
            Action<DiceResult> logged = result =>
            {
                UI.CombatUIController.LogAttackRoll(attacker, null, result);
                onResolved(result);
            };

            if (caster is PlayerUnit)
            {
                RerollableRoll.Roll(bonus, targetArmorClass, advantage, logged);
            }
            else
            {
                logged(DiceSystem.RollD20(bonus, targetArmorClass, advantage));
            }
        }

        #endregion

        #region Warrior Abilities

        private bool ExecuteShieldBlock(CombatUnit caster, AbilitySO ability)
        {
            // Warrior Shield Wall: +4 AC (+6 at Rank 2) until the next turn; an adjacent attacker that misses takes a 1d6 counterattack
            int armorBonus = ability.IsRank2 ? StatusEffectController.ShieldWallRank2ArmorBonus : StatusEffectController.ShieldWallArmorBonus;
            Debug.Log($"[AbilityExecutor] {caster.UnitName} raises a Shield Wall! +{armorBonus} AC and counterattacks misses until next turn.");
            caster.StatusEffects?.ApplyShieldWall(Mathf.Max(1, ability.EffectDurationTurns), armorBonus);
            return true;
        }

        private bool ExecuteWarCry(CombatUnit caster, AbilitySO ability, Vector2Int targetGridPos, GridManager grid)
        {
            Debug.Log($"[AbilityExecutor] {caster.UnitName} roars with War Cry!");

            // Spec: 3x3 shockwave that pushes adjacent enemies back 1-2 tiles and deals 1d4 + STR damage.
            // D&D rules (Vili, 2026-10-06): each enemy makes a STR save against the hero's DC. A failure is pushed
            // and takes the damage, a success stands firm and takes half.
            int bonus = GetCasterAttributeBonus(caster);
            int damage = ability.RollDamage(bonus);
            AbilityVfx.PlayWarCry(caster);

            // Collect first: pushing units moves them between tiles while we iterate
            List<CombatUnit> targets = new List<CombatUnit>();
            List<GridTile> adjacent = grid.GetTilesInRadius(caster.GridPosition, radius: 1);
            foreach (var tile in adjacent)
            {
                if (tile.IsOccupied && tile.OccupyingUnit != null && tile.OccupyingUnit != caster && IsHostileTo(caster, tile.OccupyingUnit))
                {
                    targets.Add(tile.OccupyingUnit);
                }
            }

            ResolveWarCryTargets(caster, targets, 0, damage, bonus, grid);
            return true;
        }

        private void ResolveWarCryTargets(CombatUnit caster, List<CombatUnit> targets, int index, int damage, int bonus, GridManager grid)
        {
            // The hero's War Cry forces a STR saving throw on each enemy
            if (caster is PlayerUnit hero)
            {
                int dc = HeroAttributes.GetSaveDC(hero);
                for (int i = 0; i < targets.Count; i++)
                {
                    if (!(targets[i] is EnemyUnit enemy) || !enemy.IsAlive) continue;
                    DiceResult save = CombatRules.RollEnemySave(enemy, HeroAttribute.Strength, dc, "War Cry");
                    if (!enemy.IsAlive) continue;
                    if (save.isSuccess)
                    {
                        Debug.Log($"[AbilityExecutor] {enemy.UnitName} stands firm against the War Cry.");
                        enemy.TakeDamage(damage / 2);
                    }
                    else
                    {
                        PushAndDamage(caster, enemy, damage, grid);
                    }
                }
                return;
            }

            for (; index < targets.Count; index++)
            {
                CombatUnit target = targets[index];
                if (target == null || !target.IsAlive) continue;

                int next = index + 1;
                RollToHit(caster, bonus, target.ArmorClass, AdvantageType.None, hitCheck =>
                {
                    Debug.Log($"[AbilityExecutor] War Cry vs {target.UnitName}: {hitCheck}");
                    if (hitCheck.isSuccess && target.IsAlive)
                    {
                        PushAndDamage(caster, target, hitCheck.isCriticalSuccess ? damage * 2 : damage, grid);
                    }
                    else
                    {
                        Debug.Log($"[AbilityExecutor] {target.UnitName} stands firm against the War Cry.");
                    }
                    ResolveWarCryTargets(caster, targets, next, damage, bonus, grid);
                });
                return;
            }
        }

        private static void PushAndDamage(CombatUnit caster, CombatUnit target, int damage, GridManager grid)
        {
            Vector2Int pushDir = target.GridPosition - caster.GridPosition;
            Vector3 pushedFrom = target.transform.position;
            for (int step = 0; step < WarCryMaxPushTiles; step++)
            {
                GridTile pushTile = grid.GetTileAt(target.GridPosition + pushDir);
                if (pushTile == null || !pushTile.IsWalkable || pushTile.IsOccupied) break;
                target.MoveToTile(pushTile);
            }
            Debug.Log($"[AbilityExecutor] War Cry knocks {target.UnitName} back to {target.GridPosition}!");
            AbilityVfx.PlayPushSlide(target, pushedFrom);

            target.TakeDamage(damage);
        }

        private bool ExecuteIronWill(CombatUnit caster, AbilitySO ability)
        {
            // Iron Will: Restores 30% of maximum HP (+ Rank 2 potency) and removes all debuffs
            int healAmount = Mathf.Max(1, Mathf.RoundToInt(caster.MaxHP * 0.30f)) + Mathf.Max(0, ability.BaseValue);
            Debug.Log($"[AbilityExecutor] {caster.UnitName} activates Iron Will! Restoring {healAmount} HP and shaking off debuffs.");
            caster.Heal(healAmount);

            StatusEffectController effects = caster.StatusEffects;
            if (effects != null)
            {
                effects.RemoveEffect(StatusEffectType.Poison);
                effects.RemoveEffect(StatusEffectType.Frostbite);
                effects.RemoveEffect(StatusEffectType.Blind);
            }
            return true;
        }

        #endregion

        #region Mage Abilities

        private bool ExecuteManaShield(CombatUnit caster, AbilitySO ability)
        {
            // Rank 2 holds two hits instead of one
            int charges = ability.IsRank2 ? 2 : 1;
            Debug.Log($"[AbilityExecutor] {caster.UnitName} summons Mana Shield ({charges} hit(s))!");
            caster.StatusEffects?.ApplyManaShield(Mathf.Max(1, ability.EffectDurationTurns), charges);
            return true;
        }

        private bool ExecuteBlink(CombatUnit caster, AbilitySO ability, Vector2Int targetGridPos, GridManager grid)
        {
            GridTile targetTile = grid.GetTileAt(targetGridPos);
            if (targetTile == null || !targetTile.IsWalkable || targetTile.IsOccupied)
            {
                Debug.Log($"[AbilityExecutor] Blink failed: Tile at {targetGridPos} is obstructed or invalid.");
                return false;
            }

            // Spec: Blink carries the mage up to 7 tiles (Rank 2: 9)
            int maxRange = ability.Range > 0 ? ability.Range : BlinkMaxRange;
            int distance = grid.GetDistance(caster.GridPosition, targetGridPos);
            if (distance > maxRange)
            {
                Debug.Log($"[AbilityExecutor] Blink distance ({distance}) exceeds maximum range {maxRange}.");
                return false;
            }

            Debug.Log($"[AbilityExecutor] {caster.UnitName} blinks to {targetGridPos}!");
            Vector3 blinkedFrom = caster.transform.position;
            caster.MoveToTile(targetTile);
            AbilityVfx.PlayBlink(caster, blinkedFrom);

            // Rank 2: the mage reappears ready to strike (Advantage on the next attack)
            if (ability.IsRank2)
            {
                caster.StatusEffects?.ApplyEffect(StatusEffectType.AdvantageNextAttack, durationTurns: 1);
            }
            return true;
        }

        private bool ExecuteArea3x3Ability(CombatUnit caster, AbilitySO ability, Vector2Int targetGridPos, GridManager grid)
        {
            Debug.Log($"[AbilityExecutor] {caster.UnitName} casts {ability.AbilityName} on 3x3 area centered at {targetGridPos}!");

            int bonus = GetCasterAttributeBonus(caster);

            // One damage roll for the whole blast (e.g. Fireball 2d6, 3d6 with Empowered Spells); a natural 20
            // doubles it for that target
            int damage = ability.RollDamage(bonus) + ClassFeatures.RollEmpoweredSpellDice(caster, ability);

            bool isFireball = ability.AbilityID.IndexOf("fireball", StringComparison.OrdinalIgnoreCase) >= 0;
            if (isFireball)
            {
                AbilityVfx.PlayFireball(caster, grid.GetWorldPosition(targetGridPos));
            }

            List<CombatUnit> targets = CollectHostilesInArea3x3(caster, targetGridPos, grid);
            if (isFireball) CombatRules.BeginFire();

            // The hero's Fireball (DEX) and Poison Cloud (CON) force a saving throw: a success takes half and shrugs
            // off the poison (D&D rules, Vili 2026-10-06)
            if (caster is PlayerUnit hero && CombatRules.TryGetSave(ability, out HeroAttribute saveAttribute, out bool halfOnSave))
            {
                ResolveAreaSaves(hero, ability, targets, damage, saveAttribute, halfOnSave);
                ResolveFriendlyFire(hero, ability, CollectAlliesInArea3x3(hero, targetGridPos, grid), damage, saveAttribute, halfOnSave);
            }
            else
            {
                ResolveAreaTargets(caster, ability, targets, 0, damage, bonus);
            }

            // Fireball leaves the ground burning and sets off any barrel it catches (B6)
            if (isFireball)
            {
                CombatTerrain.IgniteArea(grid, targetGridPos, CombatTerrain.FireballBurnRounds);
                CombatRules.EndFire();
            }
            return true;
        }

        /// <summary>
        /// Each target rolls its saving throw against the hero's save DC: a failure takes the damage and the
        /// ability's condition, a success half the damage (or nothing) and no condition.
        /// </summary>
        private void ResolveAreaSaves(PlayerUnit hero, AbilitySO ability, List<CombatUnit> targets, int damage, HeroAttribute attribute, bool halfOnSave)
        {
            int dc = HeroAttributes.GetSaveDC(hero);
            for (int i = 0; i < targets.Count; i++)
            {
                if (!(targets[i] is EnemyUnit enemy) || !enemy.IsAlive) continue;
                DiceResult save = CombatRules.RollEnemySave(enemy, attribute, dc, ability.AbilityName);
                if (!enemy.IsAlive) continue;

                if (save.isSuccess)
                {
                    if (halfOnSave && damage / 2 > 0) enemy.TakeDamage(damage / 2);
                    continue;
                }

                if (damage > 0) enemy.TakeDamage(damage);
                if (enemy.IsAlive) ApplyAbilityStatusEffect(enemy, ability);
            }
        }

        /// <summary>
        /// Party (Vili, 2026-11-29; BG3): a hero's Fireball or Poison Cloud also catches the other heroes standing in it.
        /// Each makes the same saving throw against the caster's DC (rolled quietly, logged) and takes the damage or half.
        /// </summary>
        private void ResolveFriendlyFire(PlayerUnit caster, AbilitySO ability, List<PlayerUnit> allies, int damage, HeroAttribute attribute, bool halfOnSave)
        {
            if (allies == null || allies.Count == 0) return;
            int dc = HeroAttributes.GetSaveDC(caster);
            for (int i = 0; i < allies.Count; i++)
            {
                PlayerUnit ally = allies[i];
                if (ally == null || !ally.IsAlive) continue;
                DiceResult save = DiceSystem.RollD20(HeroAttributes.GetSaveBonus(ally, attribute), dc);
                string outcome = save.isSuccess ? "saves" : "fails the save";
                UI.CombatUIController.Instance?.LogCombatMessage(
                    $"<color=#FFB347>{ally.UnitName} is caught in {caster.UnitName}'s {ability.AbilityName}</color> and {outcome} ({save.finalTotal} vs DC {dc}).");
                if (save.isSuccess)
                {
                    if (halfOnSave && damage / 2 > 0) ally.TakeDamage(damage / 2);
                    continue;
                }
                if (damage > 0) ally.TakeDamage(damage);
                if (ally.IsAlive) ApplyAbilityStatusEffect(ally, ability);
            }
        }

        /// <summary>The other living heroes standing in the 3x3 square around <paramref name="center"/>.</summary>
        public static List<PlayerUnit> CollectAlliesInArea3x3(PlayerUnit caster, Vector2Int center, GridManager grid)
        {
            var allies = new List<PlayerUnit>();
            if (grid == null) return allies;
            foreach (GridTile tile in grid.GetArea3x3(center))
            {
                if (tile.OccupyingUnit is PlayerUnit ally && ally != caster && ally.IsAlive && !allies.Contains(ally)) allies.Add(ally);
            }
            TurnManager tm = TurnManager.Instance;
            if (tm != null)
            {
                foreach (CombatUnit unit in tm.ActiveUnits)
                {
                    if (unit is PlayerUnit ally && ally != caster && ally.IsAlive && !allies.Contains(ally)
                        && Mathf.Abs(ally.GridPosition.x - center.x) <= 1 && Mathf.Abs(ally.GridPosition.y - center.y) <= 1)
                    {
                        allies.Add(ally);
                    }
                }
            }
            return allies;
        }

        /// <summary>
        /// Rolls against each target in turn. A hero's roll may wait on the reroll choice, so the next
        /// target is only rolled once the previous result stands.
        /// </summary>
        private void ResolveAreaTargets(CombatUnit caster, AbilitySO ability, List<CombatUnit> targets, int index, int damage, int bonus)
        {
            for (; index < targets.Count; index++)
            {
                CombatUnit target = targets[index];
                if (target == null || !target.IsAlive) continue;

                if (!ability.RequiresCheck)
                {
                    target.TakeDamage(damage);
                    ApplyAbilityStatusEffect(target, ability);
                    continue;
                }

                int next = index + 1;
                RollToHit(caster, bonus, target.ArmorClass, AdvantageType.None, hitCheck =>
                {
                    Debug.Log($"[AbilityExecutor] {ability.AbilityName} vs {target.UnitName}: {hitCheck}");
                    if (hitCheck.isSuccess && target.IsAlive)
                    {
                        target.TakeDamage(hitCheck.isCriticalSuccess ? damage * 2 : damage, hitCheck.isCriticalSuccess);
                        ApplyAbilityStatusEffect(target, ability);
                    }
                    ResolveAreaTargets(caster, ability, targets, next, damage, bonus);
                });
                return;
            }
        }

        /// <summary>
        /// Living hostile units standing in the 3x3 square around <paramref name="center"/>. Reads unit positions
        /// as well as tile occupancy, because a tile's OccupyingUnit can lag behind a unit that just moved.
        /// </summary>
        private static List<CombatUnit> CollectHostilesInArea3x3(CombatUnit caster, Vector2Int center, GridManager grid)
        {
            List<CombatUnit> targets = new List<CombatUnit>();

            foreach (GridTile tile in grid.GetArea3x3(center))
            {
                CombatUnit unit = tile.OccupyingUnit;
                if (unit != null && unit != caster && unit.IsAlive && IsHostileTo(caster, unit) && !targets.Contains(unit))
                {
                    targets.Add(unit);
                }
            }

            if (TurnManager.Instance != null)
            {
                foreach (CombatUnit unit in TurnManager.Instance.ActiveUnits)
                {
                    if (unit == null || unit == caster || !unit.IsAlive || !IsHostileTo(caster, unit) || targets.Contains(unit)) continue;
                    if (grid.GetDistance(center, unit.GridPosition) <= 1)
                    {
                        targets.Add(unit);
                    }
                }
            }

            return targets;
        }

        #endregion

        #region Rogue Abilities

        private bool ExecuteBackstab(CombatUnit caster, AbilitySO ability, Vector2Int targetGridPos, GridManager grid)
        {
            CombatUnit target = FindTargetUnit(targetGridPos, grid);
            if (target == null)
            {
                Debug.Log("[AbilityExecutor] Backstab requires a living target unit at the selected position.");
                return false;
            }
            int bonus = GetCasterAttributeBonus(caster);

            // Backstab: 2d6 + AGI damage, and a Sneak Attack of +2d6 when the target is blinded or the rogue struck
            // out of a Shadow Step (Vili 2026-10-08: was doubled). A natural 20 doubles the whole hit.
            bool fromShadowStep = caster.StatusEffects != null && caster.StatusEffects.HasEffect(StatusEffectType.AdvantageNextAttack);
            bool targetBlinded = target.StatusEffects != null && target.StatusEffects.HasEffect(StatusEffectType.Blind);

            // Critical review B3: no free Advantage; it comes from Shadow Step (and Blind gives Disadvantage)
            AdvantageType advantage = CombatRules.AttackAdvantage(caster, target);
            caster.StatusEffects?.ConsumeAdvantageNextAttack();
            RollToHit(caster, GetCasterAttackBonus(caster), target.ArmorClass, advantage, hitCheck =>
            {
                hitCheck = ClassFeatures.AdjustHit(caster, target, hitCheck);
                Debug.Log($"[AbilityExecutor] {caster.UnitName} executes Backstab on {target.UnitName}: {hitCheck}");
                if (!hitCheck.isSuccess || !target.IsAlive) return;

                int weaponBonus = caster is PlayerUnit player ? player.WeaponDamageBonus + player.ConsumePoisonCoating() : 0;
                int damage = ability.RollDamage(bonus, weaponBonus);

                if (fromShadowStep || targetBlinded)
                {
                    damage += DiceSystem.RollDamage(SneakAttackDiceCount, SneakAttackDiceSides);
                }

                if (hitCheck.isCriticalSuccess)
                {
                    damage *= 2;
                }

                target.TakeDamage(damage, hitCheck.isCriticalSuccess);
                ApplyAbilityStatusEffect(target, ability);
            });

            return true;
        }

        private bool ExecuteSmokeBomb(CombatUnit caster, AbilitySO ability, Vector2Int targetGridPos, GridManager grid)
        {
            // Rank 2 widens the cloud to 5x5 (area radius 2) and blinds a turn longer
            int radius = Mathf.Max(1, ability.AreaOfEffectRadius);
            Debug.Log($"[AbilityExecutor] {caster.UnitName} throws a Smoke Bomb at {targetGridPos} (radius {radius})!");

            int duration = Mathf.Max(1, ability.EffectDurationTurns);
            List<GridTile> affected = grid.GetTilesInRadius(targetGridPos, radius);
            List<CombatUnit> blinded = new List<CombatUnit>();
            int dc = caster is PlayerUnit hero ? HeroAttributes.GetSaveDC(hero) : 0;
            foreach (var tile in affected)
            {
                CombatUnit unit = tile.IsOccupied ? tile.OccupyingUnit : null;
                if (unit == null || unit == caster) continue;

                // Enemies caught in the hero's smoke make a CON save to keep their eyes open (Vili, 2026-10-06)
                if (dc > 0 && unit is EnemyUnit enemy && CombatRules.RollEnemySave(enemy, HeroAttribute.Constitution, dc, ability.AbilityName).isSuccess)
                {
                    continue;
                }

                unit.StatusEffects?.ApplyEffect(StatusEffectType.Blind, durationTurns: duration);
                blinded.Add(unit);
            }

            AbilityVfx.PlaySmokeBomb(caster, affected, blinded, duration);
            return true;
        }

        /// <summary>
        /// Executes the Rogue's Shadow Step ability:
        /// Teleports the Rogue up to 3 tiles to an unoccupied walkable tile without triggering opportunity attacks,
        /// and applies a 1-turn AdvantageNextAttack status effect.
        /// </summary>
        public bool ExecuteShadowStep(CombatUnit caster, Vector2Int targetGridPos, GridManager grid)
        {
            return ExecuteShadowStep(caster, targetGridPos, grid, ShadowStepRange);
        }

        /// <summary>Shadow Step with an explicit range (Rank 2 reaches 5 tiles).</summary>
        public bool ExecuteShadowStep(CombatUnit caster, Vector2Int targetGridPos, GridManager grid, int maxRange)
        {
            if (caster == null || grid == null) return false;

            GridTile targetTile = grid.GetTileAt(targetGridPos);
            if (targetTile == null || !targetTile.IsWalkable || targetTile.IsOccupied)
            {
                Debug.Log($"[AbilityExecutor] Shadow Step failed: Tile at {targetGridPos} is obstructed or invalid.");
                return false;
            }

            int distance = grid.GetDistance(caster.GridPosition, targetGridPos);
            if (distance > maxRange)
            {
                Debug.Log($"[AbilityExecutor] Shadow Step distance ({distance}) exceeds maximum range {maxRange}.");
                return false;
            }

            Debug.Log($"[AbilityExecutor] {caster.UnitName} melts into shadows and emerges at {targetGridPos}! (Advantage applied to next attack)");
            Vector3 steppedFrom = caster.transform.position;
            caster.MoveToTile(targetTile);
            AbilityVfx.PlayShadowStep(caster, steppedFrom);
            caster.StatusEffects?.ApplyEffect(StatusEffectType.AdvantageNextAttack, durationTurns: 1);
            return true;
        }

        #endregion

        #region Standard Helpers

        private static CombatUnit FindTargetUnit(Vector2Int targetGridPos, GridManager grid)
        {
            GridTile targetTile = grid.GetTileAt(targetGridPos);
            CombatUnit target = targetTile != null ? targetTile.OccupyingUnit : null;
            if (target != null && !target.IsAlive) target = null;
            if (target == null && TurnManager.Instance != null)
            {
                foreach (var unit in TurnManager.Instance.ActiveUnits)
                {
                    if (unit != null && unit.IsAlive && unit.GridPosition == targetGridPos)
                    {
                        target = unit;
                        if (targetTile != null)
                        {
                            target.EnsureTilePosition(); // unit re-registers its own tile
                        }
                        break;
                    }
                }
            }
            return target;
        }

        private bool ExecuteSingleTargetAbility(CombatUnit caster, AbilitySO ability, Vector2Int targetGridPos, GridManager grid)
        {
            CombatUnit target = FindTargetUnit(targetGridPos, grid);
            if (target == null)
            {
                Debug.Log($"[AbilityExecutor] Ability {ability.AbilityName} requires a living target unit at {targetGridPos}.");
                return false;
            }
            int bonus = GetCasterAttributeBonus(caster);
            AdvantageType advantage = CombatRules.AttackAdvantage(caster, target);

            // Ranged attacks need a line of sight; half cover adds +2 AC (critical review B6)
            if (!grid.HasLineOfSight(caster.GridPosition, target.GridPosition))
            {
                Debug.Log($"[AbilityExecutor] {ability.AbilityName}: no line of sight to {target.UnitName} (full cover).");
                if (caster is PlayerUnit)
                {
                    UI.CombatUIController.Instance?.LogCombatMessage($"{target.UnitName} is behind full cover. Find a clear line of sight.");
                }
                return false;
            }
            int coverBonus = grid.GetCoverArmorBonus(caster.GridPosition, target.GridPosition);

            // The hero's Arcane Chains: a STR save instead of an attack roll (D&D rules, Vili 2026-10-06)
            if (caster is PlayerUnit chainer && target is EnemyUnit chained
                && CombatRules.TryGetSave(ability, out HeroAttribute saveAttribute, out bool halfOnSave))
            {
                DiceResult save = CombatRules.RollEnemySave(chained, saveAttribute, HeroAttributes.GetSaveDC(chainer), ability.AbilityName);
                if (ability.AppliedEffect == StatusEffectType.Immobilized) AbilityVfx.PlayRangedBolt(caster, target, !save.isSuccess);
                if (!chained.IsAlive) return true;

                int saveDamage = ability.DealsDamage ? ability.RollDamage(bonus, chainer.WeaponDamageBonus) + ClassFeatures.RollEmpoweredSpellDice(chainer, ability) : 0;
                if (save.isSuccess)
                {
                    if (halfOnSave && saveDamage / 2 > 0) chained.TakeDamage(saveDamage / 2);
                }
                else
                {
                    if (saveDamage > 0) chained.TakeDamage(saveDamage);
                    if (chained.IsAlive) ApplyAbilityStatusEffect(chained, ability);
                }
                return true;
            }

            if (ability.RequiresCheck)
            {
                caster.StatusEffects?.ConsumeAdvantageNextAttack();
                RollToHit(caster, GetCasterAttackBonus(caster), target.ArmorClass + coverBonus, advantage, hitCheck =>
                {
                    hitCheck = ClassFeatures.AdjustHit(caster, target, hitCheck);
                    Debug.Log($"[AbilityExecutor] {caster.UnitName} casts {ability.AbilityName} on {target.UnitName}: {hitCheck}");

                    if (ability.AppliedEffect == StatusEffectType.Frostbite)
                    {
                        AbilityVfx.PlayFrostbite(caster, target, hitCheck.isSuccess);
                    }
                    else if (ability.AppliedEffect == StatusEffectType.Immobilized)
                    {
                        AbilityVfx.PlayRangedBolt(caster, target, hitCheck.isSuccess); // Arcane Chains
                    }

                    if (!hitCheck.isSuccess || !target.IsAlive)
                    {
                        Debug.Log($"[AbilityExecutor] {ability.AbilityName} missed {target.UnitName}!");

                        // Potent Frost (Elisa, level 3) and Grasping Thorns (Wren, level 3): even a miss deals half damage
                        if (target.IsAlive && caster is PlayerUnit grazer && ClassFeatures.GrazesOnMiss(grazer, ability))
                        {
                            int grazed = (ability.RollDamage(bonus) + ClassFeatures.RollEmpoweredSpellDice(caster, ability)) / 2;
                            if (grazed > 0)
                            {
                                UI.CombatUIController.Instance?.LogCombatMessage($"{ClassFeatures.GrazeName(grazer)}: {ability.AbilityName} still bites {target.UnitName} for {grazed}.");
                                target.TakeDamage(grazed);
                            }
                        }

                        TryExtraAttack(caster, ability, target, bonus, grid);
                        return;
                    }

                    int weaponBonus = caster is PlayerUnit player ? player.WeaponDamageBonus + player.ConsumePoisonCoating() : 0;
                    int damage = ability.RollDamage(bonus, weaponBonus) + ClassFeatures.RollEmpoweredSpellDice(caster, ability);

                    if (hitCheck.isCriticalSuccess)
                    {
                        damage *= 2;
                    }

                    target.TakeDamage(damage, hitCheck.isCriticalSuccess);
                    ApplyAbilityStatusEffect(target, ability);

                    // Frostbite leaves slippery ice around the target (B6)
                    if (ability.AppliedEffect == StatusEffectType.Frostbite)
                    {
                        CombatTerrain.FreezePlus(grid, target.GridPosition, CombatTerrain.FrostIceRounds);
                    }

                    // Sword Slash (spec) and Grisa's Cleaving Axe: half of the damage also cleaves an enemy next to the hero
                    if (ability.AbilityID.IndexOf("sword_slash", StringComparison.OrdinalIgnoreCase) >= 0
                        || ability.AbilityID.IndexOf("cleaving_axe", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        CleaveAdjacentEnemy(caster, target, damage / 2, grid);
                    }

                    TryExtraAttack(caster, ability, target, bonus, grid);
                });
            }
            else
            {
                // Direct heal or guaranteed damage
                if (ability.DealsDamage)
                {
                    target.TakeDamage(ability.RollDamage(bonus));
                }
                ApplyAbilityStatusEffect(target, ability);
            }

            return true;
        }

        /// <summary>
        /// Extra Attack (level 5): after the class's signature attack, hit or miss, a second strike at the same foe
        /// (a melee hero turns on another foe next to them when it fell): Roland's Sword Slash 1d6 + STR, Kestrel's
        /// Aimed Shot 1d8 + DEX, Grisa's Cleaving Axe 1d8 + STR, Vesper's second Eldritch Blast beam 1d10 + CHA,
        /// each with the weapon's bonus.
        /// </summary>
        private void TryExtraAttack(CombatUnit caster, AbilitySO ability, CombatUnit firstTarget, int bonus, GridManager grid)
        {
            if (!(caster is PlayerUnit hero)) return;
            int die = ClassFeatures.ExtraAttackDie(hero, ability);
            if (die <= 0) return;
            string featureName = ClassFeatures.ExtraAttackName(hero);
            bool melee = ability.Range <= 1;

            CombatUnit target = firstTarget != null && firstTarget.IsAlive ? firstTarget : null;
            if (target == null && melee)
            {
                foreach (GridTile tile in grid.GetTilesInRadius(caster.GridPosition, radius: 1))
                {
                    CombatUnit other = tile.OccupyingUnit;
                    if (other != null && other != caster && other.IsAlive && IsHostileTo(caster, other))
                    {
                        target = other;
                        break;
                    }
                }
            }
            if (target == null || !hero.IsAlive) return;

            RollToHit(caster, GetCasterAttackBonus(caster), target.ArmorClass, CombatRules.AttackAdvantage(caster, target), hitCheck =>
            {
                hitCheck = ClassFeatures.AdjustHit(caster, target, hitCheck);
                if (!hitCheck.isSuccess || !target.IsAlive)
                {
                    UI.CombatUIController.Instance?.LogCombatMessage($"{featureName} misses {target.UnitName}.");
                    return;
                }

                int damage = DiceSystem.RollDamage(1, die) + bonus + hero.WeaponDamageBonus;
                if (hitCheck.isCriticalSuccess) damage *= 2;
                UI.CombatUIController.Instance?.LogCombatMessage($"{featureName} hits {target.UnitName} for {damage}!");
                caster.TrySetAnimatorTrigger("Attack");
                target.TakeDamage(damage, hitCheck.isCriticalSuccess);
            });
        }

        /// <summary>
        /// Heals or buffs a friendly hero within range (the caster counts): Base Value plus the dice (and the
        /// attribute bonus when the ability adds it) restore hit points, and the ability's effect lands on them.
        /// </summary>
        private bool ExecuteAllyAbility(CombatUnit caster, AbilitySO ability, Vector2Int targetGridPos, GridManager grid)
        {
            CombatUnit target = FindAllyUnit(caster, targetGridPos, grid);
            if (target == null)
            {
                Debug.Log($"[AbilityExecutor] {ability.AbilityName} needs a friendly hero at {targetGridPos}.");
                return false;
            }

            if (ability.HealsTarget)
            {
                // Disciple of Life (Maren, level 3): her healing restores a few HP more
                int healed = ability.RollDamage(GetCasterAttributeBonus(caster)) + ClassFeatures.HealingBonus(caster);
                Debug.Log($"[AbilityExecutor] {caster.UnitName}'s {ability.AbilityName} heals {target.UnitName} for {healed}.");
                UI.CombatUIController.Instance?.LogCombatMessage(target == caster
                    ? $"{caster.UnitName}'s {ability.AbilityName} restores {healed} HP."
                    : $"{caster.UnitName}'s {ability.AbilityName} restores {healed} HP to {target.UnitName}.");
                target.Heal(healed);
            }

            ApplyAbilityStatusEffect(target, ability);
            return true;
        }

        /// <summary>The living friendly hero (or the caster) standing on <paramref name="gridPos"/>, or null.</summary>
        public static CombatUnit FindAllyUnit(CombatUnit caster, Vector2Int gridPos, GridManager grid)
        {
            if (caster == null) return null;
            if (caster.GridPosition == gridPos) return caster;

            CombatUnit unit = grid != null ? grid.GetTileAt(gridPos)?.OccupyingUnit : null;
            if (unit != null && unit.IsAlive && !IsHostileTo(caster, unit)) return unit;

            if (TurnManager.Instance != null)
            {
                foreach (CombatUnit other in TurnManager.Instance.ActiveUnits)
                {
                    if (other != null && other.IsAlive && other.GridPosition == gridPos && !IsHostileTo(caster, other)) return other;
                }
            }
            return null;
        }

        private bool ExecuteSelfAbility(CombatUnit caster, AbilitySO ability)
        {
            Debug.Log($"[AbilityExecutor] {caster.UnitName} applies {ability.AbilityName} to self.");

            // Base Value heals only a self buff without damage dice (Retaliation's Rank 2 +3 is damage, not healing)
            if (ability.BaseValue > 0 && ability.DamageDiceCount <= 0)
            {
                caster.Heal(ability.BaseValue);
            }

            ApplyAbilityStatusEffect(caster, ability);
            return true;
        }

        /// <summary>
        /// Deals cleave damage to one other hostile unit standing next to the caster.
        /// </summary>
        private void CleaveAdjacentEnemy(CombatUnit caster, CombatUnit primaryTarget, int cleaveDamage, GridManager grid)
        {
            if (cleaveDamage <= 0) return;

            List<GridTile> adjacent = grid.GetTilesInRadius(caster.GridPosition, radius: 1);
            foreach (var tile in adjacent)
            {
                CombatUnit other = tile.OccupyingUnit;
                if (other == null || other == caster || other == primaryTarget || !other.IsAlive || !IsHostileTo(caster, other)) continue;

                Debug.Log($"[AbilityExecutor] {caster.UnitName}'s swing cleaves into {other.UnitName} for {cleaveDamage} damage!");
                other.TakeDamage(cleaveDamage);
                return;
            }
        }

        private static bool IsHostileTo(CombatUnit caster, CombatUnit other)
        {
            return (caster is EnemyUnit) != (other is EnemyUnit);
        }

        private void ApplyAbilityStatusEffect(CombatUnit target, AbilitySO ability)
        {
            if (target == null || ability.AppliedEffect == StatusEffectType.None) return;

            int duration = Mathf.Max(1, ability.EffectDurationTurns);
            target.StatusEffects?.ApplyEffect(ability.AppliedEffect, duration);
        }

        private int GetCasterAttributeBonus(CombatUnit caster)
        {
            if (caster is PlayerUnit player)
            {
                return player.PrimaryAttributeBonus;
            }
            if (caster is EnemyUnit enemy)
            {
                return enemy.AttackBonus;
            }
            return 2;
        }

        /// <summary>
        /// To-hit bonus: a hero adds their proficiency bonus to the attribute (D&D rules, Vili 2026-10-06), an
        /// enemy its own attack bonus.
        /// </summary>
        private static int GetCasterAttackBonus(CombatUnit caster)
        {
            if (caster is PlayerUnit player) return HeroAttributes.GetAttackBonus(player);
            if (caster is EnemyUnit enemy) return enemy.AttackBonus;
            return 2;
        }

        #endregion
    }
}
