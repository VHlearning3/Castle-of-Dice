using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Base class for all hostile combatants (Skeletons, Zombies, Minions, and Wing Bosses).
    /// Implements automated tactical grid AI: searches for the closest player hero,
    /// advances along the path within attack range, and rolls D20 hit checks vs Player AC.
    /// </summary>
    public class EnemyUnit : CombatUnit
    {
        #region Serialized Fields

        [Header("Enemy Attack Profile")]
        [Tooltip("Base damage dealt on a normal hit.")]
        [SerializeField] protected int attackDamage = 4;

        [Tooltip("Attack bonus added to D20 roll (+1 to +5).")]
        [SerializeField] protected int attackBonus = 2;

        [Tooltip("Maximum attack reach in grid tiles (1 for melee, 2+ for ranged).")]
        [SerializeField] protected int attackRange = 1;

        [Tooltip("Optional AbilitySO defining advanced attacks or boss skills.")]
        [SerializeField] protected AbilitySO specialAbility;

        [Header("Damage Dice (0 = flat Attack Damage)")]
        [Tooltip("Dice rolled for a hit, e.g. 2 for \"2d6\". When set, a hit deals the dice plus Damage Dice Bonus.")]
        [SerializeField] protected int damageDiceCount = 0;
        [SerializeField] protected int damageDiceSides = 0;
        [SerializeField] protected int damageDiceBonus = 0;

        [Header("Initiative")]
        [Tooltip("Added to this enemy's d20 initiative roll.")]
        [SerializeField] protected int initiativeBonus = 0;

        #endregion

        #region Public Properties

        /// <summary>
        /// Typical damage of a hit: the flat Attack Damage, or the average of the damage dice when the
        /// enemy rolls them (bosses).
        /// </summary>
        public int AttackDamage => HasDamageDice
            ? Mathf.FloorToInt(damageDiceCount * (damageDiceSides + 1) * 0.5f) + damageDiceBonus
            : attackDamage;

        /// <summary>Hit check modifier added to D20 (Hard difficulty adds +2).</summary>
        public int AttackBonus => attackBonus + DifficultySettings.EnemyHitBonus;

        /// <summary>Added to this enemy's initiative roll.</summary>
        public int InitiativeBonus => initiativeBonus;

        /// <summary>Whether hits roll damage dice instead of dealing flat damage.</summary>
        public bool HasDamageDice => damageDiceCount > 0 && damageDiceSides > 0;

        /// <summary>Damage shown on enemy cards, e.g. "2d6+2" or "4".</summary>
        public string DamageFormula
        {
            get
            {
                if (!HasDamageDice) return attackDamage.ToString();
                string dice = damageDiceCount + "d" + damageDiceSides;
                return damageDiceBonus > 0 ? dice + "+" + damageDiceBonus : dice;
            }
        }

        /// <summary>Rolls the damage of one hit (before a critical doubles it).</summary>
        public virtual int RollAttackDamage()
        {
            int extra = bonusDamageDieSides > 0 ? DiceSystem.RollDamage(1, bonusDamageDieSides) : 0;
            if (!HasDamageDice) return attackDamage + extra;
            return Mathf.Max(1, DiceSystem.RollDamage(damageDiceCount, damageDiceSides) + damageDiceBonus + extra);
        }

        private int bonusDamageDieSides;

        /// <summary>
        /// Sides of the extra damage die every hit rolls for the rest of the fight (0 = none): a pumpkin a Lantern
        /// Acolyte has lit bites for +1d4.
        /// </summary>
        public int BonusDamageDieSides => bonusDamageDieSides;

        /// <summary>Gives (or with 0 takes away) the extra damage die. A retry of the fight clears it.</summary>
        public void SetBonusDamageDie(int sides) => bonusDamageDieSides = Mathf.Max(0, sides);

        /// <summary>
        /// Damage of a natural-20 hit on the hero. With damage dice only the dice are doubled (a second roll of
        /// them), not the flat bonus, so the Shadow Witch tops out at 19 instead of one-shotting a 25 HP hero with
        /// 22 (audit 2026-10-06). Flat-damage enemies still deal double.
        /// </summary>
        public int RollCriticalDamage()
        {
            int damage = RollAttackDamage();
            if (!HasDamageDice) return damage * 2;
            return damage + DiceSystem.RollDamage(damageDiceCount, damageDiceSides);
        }

        /// <summary>Attack distance in grid tiles.</summary>
        public int AttackRange => attackRange;

        /// <summary>Assigned special ability or boss skill.</summary>
        public AbilitySO SpecialAbility => specialAbility;

        /// <summary>
        /// XP the hero earns for beating (or talking down) this enemy (Vili, 2026-10-12): rats 25, ordinary foes
        /// 50; the mimic, the wolves and the bosses set their own.
        /// </summary>
        public virtual int ExperienceValue => ExperienceTable.ForEnemyName(unitName);

        #endregion

        #region Saving Throws

        // Save bonuses in HeroAttribute order: STR, DEX, CON, INT, WIS, CHA
        private static readonly int[] DefaultSaves = { 1, 1, 1, -1, 0, -1 };
        private static readonly int[] RatSaves = { -1, 2, 0, -4, 0, -3 };
        private static readonly int[] ZombieSaves = { 1, -2, 3, -4, -2, -3 };
        private static readonly int[] SkeletonSaves = { 0, 2, 2, -2, -1, -3 };
        private static readonly int[] IllusionSaves = { -1, 2, 0, 2, 1, 1 };

        /// <summary>
        /// The creature's saving throw bonuses (STR, DEX, CON, INT, WIS, CHA). Rats are quick, zombies tough and
        /// slow, skeletons nimble but mindless; bosses and special enemies override this.
        /// </summary>
        protected virtual int[] SaveProfile
        {
            get
            {
                string n = unitName ?? string.Empty;
                if (n.IndexOf("Rat", StringComparison.Ordinal) >= 0) return RatSaves;
                if (n.IndexOf("Zombie", StringComparison.OrdinalIgnoreCase) >= 0) return ZombieSaves;
                if (n.IndexOf("Skeleton", StringComparison.OrdinalIgnoreCase) >= 0) return SkeletonSaves;
                if (n.IndexOf("Decoy", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Illusion", StringComparison.OrdinalIgnoreCase) >= 0) return IllusionSaves;
                return DefaultSaves;
            }
        }

        /// <summary>Bonus this enemy adds to a saving throw of <paramref name="attribute"/>.</summary>
        public virtual int GetSaveBonus(HeroAttribute attribute)
        {
            int[] profile = SaveProfile;
            int index = (int)attribute;
            return profile != null && index >= 0 && index < profile.Length ? profile[index] : 0;
        }

        /// <summary>Passive Perception: 10 + WIS. The DC of the hero's Stealth check against this enemy.</summary>
        public int PassivePerception => 10 + GetSaveBonus(HeroAttribute.Wisdom);

        #endregion

        #region Surrender

        private bool hasYielded;
        private bool moraleTested;

        /// <summary>
        /// Whether this enemy can lose its nerve and surrender (Vili, 2026-10-06: only the Shadow Witch and the
        /// curse cultists can).
        /// </summary>
        public virtual bool CanSurrender => false;

        /// <summary>True once the enemy surrendered (it left the fight; it did not die).</summary>
        public bool HasYielded => hasYielded;

        /// <summary>True once this fight's morale check was made.</summary>
        public bool MoraleTested => moraleTested;

        /// <summary>DC of the WIS save a hurt enemy makes to keep fighting.</summary>
        public const int MoraleDC = 12;

        /// <summary>Fired when an enemy surrenders: (enemy).</summary>
        public static event Action<EnemyUnit> OnEnemyYielded;

        /// <summary>
        /// Below <paramref name="hpFraction"/> of its health an enemy that can surrender makes one WIS save
        /// (DC 12) per fight; failing it, it yields. <paramref name="forceYield"/> skips the save.
        /// Returns true when the enemy yielded.
        /// </summary>
        protected bool CheckMorale(float hpFraction, bool forceYield = false, string yieldMessage = null)
        {
            if (!CanSurrender || hasYielded || moraleTested || !IsAlive) return false;
            if (currentHP > Mathf.FloorToInt(maxHP * hpFraction)) return false;
            if (TurnManager.Instance == null || !TurnManager.Instance.IsCombatActive) return false;

            moraleTested = true;
            if (!forceYield)
            {
                DiceResult nerve = CombatRules.RollEnemySave(this, HeroAttribute.Wisdom, MoraleDC, "losing its nerve");
                if (nerve.isSuccess) return false;
            }

            Yield(yieldMessage ?? $"{unitName} throws down their weapon and begs for mercy!");
            return true;
        }

        /// <summary>
        /// The enemy surrenders: it leaves the battle (counted as beaten, so the fight can be won), drops its
        /// purse and slips away instead of dying.
        /// </summary>
        public void Yield(string message)
        {
            if (hasYielded || !IsAlive) return;
            hasYielded = true;
            moraleTested = true;

            Debug.Log($"[EnemyUnit] {unitName} yields.");
            if (!string.IsNullOrEmpty(message)) UI.CombatUIController.Instance?.LogCombatMessage(message);
            if (Application.isPlaying)
            {
                World.FloatingCombatText.Instance?.ShowText(transform.position + Vector3.up * 2.2f, "SURRENDERS!", new Color(1f, 0.92f, 0.6f));
            }

            OnEnemyYielded?.Invoke(this);
            Die();
        }

        /// <summary>A retry starts the fight over: the enemy has its nerve back.</summary>
        protected void ResetMorale()
        {
            hasYielded = false;
            hasFled = false;
            moraleTested = false;
            bonusDamageDieSides = 0;
        }

        private bool hasFled;

        /// <summary>True once the enemy ran from the fight (<see cref="Flee"/>).</summary>
        public bool HasFled => hasFled;

        /// <summary>
        /// The enemy runs from the fight (the marsh cultists when Casimir's bats sweep in, pumpkins going dark with
        /// their mistress): like a surrender it leaves without dying and counts as beaten, but nobody stays to talk.
        /// </summary>
        public void Flee(string message, string floatingText = "FLEES!")
        {
            if (hasYielded || !IsAlive) return;
            hasYielded = true;
            hasFled = true;
            moraleTested = true;

            Debug.Log($"[EnemyUnit] {unitName} flees.");
            if (!string.IsNullOrEmpty(message)) UI.CombatUIController.Instance?.LogCombatMessage(message);
            if (Application.isPlaying && !string.IsNullOrEmpty(floatingText))
            {
                World.FloatingCombatText.Instance?.ShowText(transform.position + Vector3.up * 2.2f, floatingText, new Color(0.8f, 0.85f, 1f));
            }
            Die();
        }

        #endregion

        #region Opportunity Attacks Against Enemies

        /// <summary>False for enemies that fly or flicker out of reach (bat swarms, wisps, floating tomes): no reaction attacks.</summary>
        protected virtual bool ProvokesReactions => true;

        /// <summary>
        /// An enemy walking out of the hero's reach gives the hero a reaction attack (Vili, 2026-10-06), unless it
        /// teleports. It walks on only if it survives.
        /// </summary>
        public override void WalkToTile(GridTile tile, Action onArrived = null)
        {
            if (tile != null && ProvokesReactions)
            {
                PlayerUnit.ResolveReactionAgainst(this, tile.GridPosition);
                if (!IsAlive)
                {
                    onArrived?.Invoke();
                    return;
                }
            }
            base.WalkToTile(tile, onArrived);
        }

        #endregion

        #region Runtime Configuration

        /// <summary>
        /// Applies a combat profile to a unit created at runtime (boss summons), which would otherwise
        /// fight as a default "Combatant".
        /// </summary>
        public void ConfigureStats(string displayName, int hp, int ac, int damage, int bonus)
        {
            unitName = displayName;
            maxHP = Mathf.Max(1, hp);
            currentHP = maxHP;
            armorClass = ac;
            attackDamage = damage;
            attackBonus = bonus;
        }

        /// <summary>Lowers max (and current) HP before a fight (story choices that weaken a boss, e.g. Mother Hollow).</summary>
        public void WeakenBeforeFight(int hpLoss)
        {
            maxHP = Mathf.Max(1, maxHP - Mathf.Max(0, hpLoss));
            currentHP = Mathf.Min(currentHP, maxHP);
        }

        /// <summary>
        /// Makes hits roll <paramref name="count"/>d<paramref name="sides"/> + <paramref name="bonus"/> instead of
        /// flat damage (critical review B3: boss damage on dice).
        /// </summary>
        public void ConfigureDamageDice(int count, int sides, int bonus)
        {
            damageDiceCount = Mathf.Max(0, count);
            damageDiceSides = Mathf.Max(0, sides);
            damageDiceBonus = bonus;
        }

        /// <summary>Sets the enemy's reach in tiles (1 = melee, more = ranged attacks with line of sight).</summary>
        public void ConfigureAttackRange(int tiles)
        {
            attackRange = Mathf.Max(1, tiles);
        }

        /// <summary>Sets the enemy's initiative modifier.</summary>
        public void ConfigureInitiative(int bonus)
        {
            initiativeBonus = bonus;
        }

        /// <summary>Changes the name shown for this unit in combat (e.g. disguising an illusion).</summary>
        public void SetDisplayName(string displayName)
        {
            unitName = displayName;
        }

        #endregion

        #region Tactical AI Routine

        /// <summary>
        /// Executes the enemy's automated tactical turn:
        /// 1. Scans battlefield for closest living PlayerUnit.
        /// 2. If out of range, walks along the grid towards the target using BFS pathfinding.
        /// 3. Once the walk finishes, if within attack range, executes a D20 attack roll against the target's Armor Class.
        /// In Play Mode the attack waits for the walk (<see cref="CombatUnit.IsWalking"/>); callers wait on that too.
        /// </summary>
        public virtual void ExecuteTurnAction(GridManager gridManager, AbilityExecutor abilityExecutor = null)
        {
            if (!IsAlive)
            {
                OnTurnActionFinished();
                return;
            }

            if (gridManager == null)
            {
                gridManager = GridManager.Instance;
            }

            if (gridManager == null)
            {
                Debug.LogWarning($"[EnemyUnit] {unitName} cannot act: GridManager not found.");
                OnTurnActionFinished();
                return;
            }

            // 1. Find closest living PlayerUnit
            PlayerUnit target = FindClosestPlayer(gridManager);
            if (target == null || !target.IsAlive)
            {
                Debug.Log($"[EnemyUnit] {unitName} found no valid player target.");
                OnTurnActionFinished();
                return;
            }

            int distance = gridManager.GetDistance(gridPosition, target.GridPosition);

            // 2. If not within attack range (or a ranged attacker has no line of sight), walk along path.
            //    A ranged attacker the hero has closed in on steps back to a firing spot when it can.
            bool cornered = attackRange > 1 && distance <= 1;
            if (distance > attackRange || !CanAttackFrom(gridPosition, target.GridPosition, gridManager) || cornered)
            {
                MoveTowardsTarget(target.GridPosition, gridManager);
            }

            // 3. Attack once the unit has arrived (immediately when it did not walk)
            WhenWalkFinished(() => FinishTurnAction(target, gridManager, abilityExecutor));
        }

        private void FinishTurnAction(PlayerUnit target, GridManager gridManager, AbilityExecutor abilityExecutor)
        {
            if (IsAlive && target != null && target.IsAlive)
            {
                FaceTowards(target.transform.position);

                if (gridManager.GetDistance(gridPosition, target.GridPosition) <= attackRange
                    && CanAttackFrom(gridPosition, target.GridPosition, gridManager))
                {
                    PerformAttack(target, abilityExecutor);
                }
            }

            OnTurnActionFinished();
        }

        /// <summary>
        /// Runs at the end of this enemy's turn action, after any walk and attack have resolved.
        /// Bosses tick their per-round countdowns here.
        /// </summary>
        protected virtual void OnTurnActionFinished()
        {
        }

        /// <summary>
        /// Picks the hero to go after (party, Vili 2026-11-29). Alone, the only hero. With a party, the heroes in this
        /// fight are scored: distance in tiles, plus a pull towards the wounded and the lightly armoured, plus a little
        /// chance, so not every enemy always rushes Elisa.
        /// </summary>
        protected virtual PlayerUnit FindClosestPlayer(GridManager gridManager)
        {
            candidateBuffer.Clear();
            TurnManager tm = TurnManager.Instance;
            if (tm != null && tm.IsCombatActive)
            {
                IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i] is PlayerUnit hero && hero != null && hero.IsAlive && hero.gameObject.activeInHierarchy) candidateBuffer.Add(hero);
                }
            }
            if (candidateBuffer.Count == 0)
            {
                PlayerUnit[] players = FindObjectsByType<PlayerUnit>(FindObjectsSortMode.None);
                foreach (var player in players)
                {
                    if (player != null && player.IsAlive && !player.IsCompanion) candidateBuffer.Add(player);
                }
            }

            if (candidateBuffer.Count == 0) return null;
            if (candidateBuffer.Count == 1) return candidateBuffer[0];

            PlayerUnit best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < candidateBuffer.Count; i++)
            {
                PlayerUnit hero = candidateBuffer[i];
                float score = TargetScore(gridManager.GetDistance(gridPosition, hero.GridPosition), hero.CurrentHP, hero.MaxHP, hero.ArmorClass)
                    + UnityEngine.Random.Range(0f, TargetScoreJitter);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = hero;
                }
            }
            return best;
        }

        private readonly List<PlayerUnit> candidateBuffer = new List<PlayerUnit>(4);

        /// <summary>Random spread added to each hero's target score (in tiles).</summary>
        public const float TargetScoreJitter = 1.5f;

        /// <summary>
        /// Lower is likelier: the distance in tiles, up to 2 more for a hero at full health than a nearly dead one,
        /// and 0.3 per point of armour above 12.
        /// </summary>
        public static float TargetScore(int distanceTiles, int currentHP, int maxHP, int armorClass)
        {
            float healthShare = maxHP > 0 ? Mathf.Clamp01((float)currentHP / maxHP) : 1f;
            return distanceTiles + healthShare * 2f + (armorClass - 12) * 0.3f;
        }

        /// <summary>
        /// Whether an attack can reach from <paramref name="from"/>: melee always, ranged attacks only with a
        /// line of sight that full cover (pillars, bookshelves, walls) does not block.
        /// </summary>
        protected bool CanAttackFrom(Vector2Int from, Vector2Int targetPos, GridManager gridManager)
        {
            if (gridManager == null) return true;
            if (gridManager.GetDistance(from, targetPos) <= 1) return true;
            return gridManager.HasLineOfSight(from, targetPos);
        }

        /// <summary>
        /// Moves as far along the shortest path toward the target as movement range allows. Ranged attackers
        /// stop at the nearest reachable tile that has the target in range and in sight.
        /// </summary>
        protected virtual void MoveTowardsTarget(Vector2Int targetPos, GridManager gridManager)
        {
            if (attackRange > 1)
            {
                GridTile firingSpot = FindFiringPosition(targetPos, gridManager);
                if (firingSpot != null)
                {
                    if (firingSpot != currentTile)
                    {
                        Debug.Log($"[EnemyUnit] {unitName} moves to a firing position {firingSpot.GridPosition}.");
                        WalkToTile(firingSpot);
                    }
                    return;
                }

                // No firing spot this turn: a cornered caster stays and fights at close range
                if (gridManager.GetDistance(gridPosition, targetPos) <= 1) return;
            }

            List<GridTile> path = gridManager.FindPath(gridPosition, targetPos);
            if (path == null || path.Count == 0) return;

            // Travel up to MovementRange steps, stopping short of the actual occupied player tile
            int steps = Mathf.Min(MovementRange, path.Count - 1);

            // Find the furthest unoccupied tile along the path
            GridTile destinationTile = null;
            for (int i = steps - 1; i >= 0; i--)
            {
                if (!path[i].IsOccupied)
                {
                    destinationTile = path[i];
                    break;
                }
            }

            if (destinationTile != null && destinationTile != currentTile)
            {
                Debug.Log($"[EnemyUnit] {unitName} walks from {gridPosition} to {destinationTile.GridPosition}.");
                WalkToTile(destinationTile);
            }
        }

        /// <summary>
        /// The nearest tile this ranged attacker can reach that has the target within range and line of sight.
        /// Null when none is reachable this turn.
        /// </summary>
        protected GridTile FindFiringPosition(Vector2Int targetPos, GridManager gridManager)
        {
            if (gridManager == null) return null;
            int currentDistance = gridManager.GetDistance(gridPosition, targetPos);
            if (currentDistance > 1 && currentDistance <= attackRange && CanAttackFrom(gridPosition, targetPos, gridManager))
            {
                return currentTile;
            }

            List<GridTile> reachable = gridManager.GetReachableTiles(gridPosition, MovementRange);
            GridTile best = null;
            int bestMove = int.MaxValue;
            for (int i = 0; i < reachable.Count; i++)
            {
                GridTile tile = reachable[i];
                int dist = gridManager.GetDistance(tile.GridPosition, targetPos);
                if (dist > attackRange || dist <= 1) continue; // archers keep out of reach
                if (!CanAttackFrom(tile.GridPosition, targetPos, gridManager)) continue;

                int move = gridManager.GetDistance(gridPosition, tile.GridPosition);
                if (move < bestMove)
                {
                    bestMove = move;
                    best = tile;
                }
            }
            return best;
        }

        /// <summary>
        /// Performs an attack against the target player hero using D20 mechanics.
        /// </summary>
        protected virtual void PerformAttack(PlayerUnit target, AbilityExecutor abilityExecutor)
        {
            if (target == null || !target.IsAlive) return;

            // Check if special ability is configured
            if (specialAbility != null && abilityExecutor != null)
            {
                abilityExecutor.ExecuteAbility(this, specialAbility, target.GridPosition);
                return;
            }

            // Standard basic attack
            PlayAttackAnimation();
            ResolveBasicAttack(target, "attacks");
        }

        /// <summary>
        /// One d20 attack against the hero: AC plus half cover for ranged attacks, damage dice or flat damage,
        /// double on a natural 20, and the Shield Wall counterattack on a miss. Returns the roll.
        /// </summary>
        protected DiceResult ResolveBasicAttack(PlayerUnit target, string verb)
        {
            // Advantage and Disadvantage cancel out; a dodging hero is harder to hit (Vili, 2026-10-06)
            AdvantageType advantage = CombatRules.AttackAdvantage(this, target);
            GridManager grid = GridManager.Instance;
            int coverBonus = grid != null ? grid.GetCoverArmorBonus(gridPosition, target.GridPosition) : 0;
            DiceResult hitCheck = DiceSystem.RollD20(AttackBonus, target.ArmorClass + coverBonus, advantage, rolledByEnemy: true);

            Debug.Log($"[EnemyUnit] {unitName} {verb} {target.UnitName}: {hitCheck}");
            UI.CombatUIController.LogAttackRoll(unitName, target.UnitName, hitCheck);
            if (grid != null && grid.GetDistance(gridPosition, target.GridPosition) > 1)
            {
                AbilityVfx.PlayRangedBolt(this, target, hitCheck.isSuccess);
            }

            if (hitCheck.isSuccess)
            {
                // Natural 20: the damage dice are doubled
                int finalDamage = hitCheck.isCriticalSuccess ? RollCriticalDamage() : RollAttackDamage();
                target.TakeDamage(finalDamage, hitCheck.isCriticalSuccess);
            }
            else
            {
                Debug.Log($"[EnemyUnit] {unitName}'s attack missed {target.UnitName}!");

                // Shield Wall (spec): the defender strikes back only when the attack misses
                if (grid == null || grid.GetDistance(gridPosition, target.GridPosition) <= 1)
                {
                    target.ResolveCounterAttack(this);
                }
            }

            // Retaliation (warrior, level 4): every melee swing at him is answered, hit or miss
            if (IsAlive && target.IsAlive && (grid == null || grid.GetDistance(gridPosition, target.GridPosition) <= 1))
            {
                target.ResolveRetaliation(this);
            }
            return hitCheck;
        }

        /// <summary>
        /// Free attack against a hero who walks out of this enemy's reach (critical review B2).
        /// Blink and Shadow Step teleport, so they never provoke it.
        /// </summary>
        public virtual void MakeOpportunityAttack(PlayerUnit target)
        {
            if (!IsAlive || target == null || !target.IsAlive) return;
            FaceTowards(target.transform.position);
            PlayAttackAnimation();
            ResolveBasicAttack(target, "lashes out at the fleeing");
        }

        #endregion

        #region Death

        private static readonly int AttackTriggerHash = Animator.StringToHash("Attack");
        private static readonly int DieStateHash = Animator.StringToHash("Die");

        /// <summary>Rigged enemies swing their attack clip as the D20 attack roll resolves.</summary>
        protected void PlayAttackAnimation()
        {
            Animator animator = UnitAnimator;
            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
            {
                animator.SetTrigger(AttackTriggerHash);
            }
        }

        [Header("Death")]
        [Tooltip("Seconds the death clip plays before a rigged enemy is removed from the battlefield.")]
        [SerializeField] private float deathClipDuration = 2.2f;

        [Tooltip("Drops collectible gold (and maybe a potion) on death. Off for illusions and village brawlers.")]
        [SerializeField] private bool dropsLoot = true;

        /// <summary>Whether this enemy drops coin / potion pickups when it dies.</summary>
        public bool DropsLoot
        {
            get => dropsLoot;
            set => dropsLoot = value;
        }

        /// <summary>Raised when a loot-dropping enemy dies in play (World.LootDrops spawns the pickups).</summary>
        public static event Action<EnemyUnit> OnLootDropped;

        public override void Die()
        {
            bool wasAlive = !isDead;
            base.Die();
            if (wasAlive && dropsLoot && Application.isPlaying) OnLootDropped?.Invoke(this);
        }

        /// <summary>
        /// Rigged enemies with a Die clip stay visible while it plays; everyone else vanishes at once.
        /// </summary>
        protected override void HideOnDeath()
        {
            // A surrendering enemy slips away in a puff of smoke instead of playing its death clip
            if (hasYielded)
            {
                if (Application.isPlaying) AbilityVfx.PlayVanish(this);
                base.HideOnDeath();
                return;
            }

            Animator animator = UnitAnimator;
            bool hasDeathClip = animator != null && animator.isActiveAndEnabled
                && animator.runtimeAnimatorController != null && animator.HasState(0, DieStateHash);

            if (!hasDeathClip || !isActiveAndEnabled || !Application.isPlaying)
            {
                base.HideOnDeath();
                return;
            }

            // The corpse must not block clicks or grid raycasts while it falls
            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            hideAfterDeathRoutine = StartCoroutine(HideAfterDeathClip());
        }

        private Coroutine hideAfterDeathRoutine;

        /// <summary>
        /// Brings the enemy back for an encounter retry as it stood when the fight first began: full stats
        /// (a boss also leaves its second phase and forgets summons), a clickable collider again, and no
        /// pending death clip that would hide it a moment later.
        /// </summary>
        public override void Revive()
        {
            if (hideAfterDeathRoutine != null)
            {
                StopCoroutine(hideAfterDeathRoutine);
                hideAfterDeathRoutine = null;
            }

            Collider col = GetComponent<Collider>();
            if (col != null) col.enabled = true;

            ResetMorale();
            base.Revive();
            InitializeUnit();
            NotifyHealthChanged();
        }

        private System.Collections.IEnumerator HideAfterDeathClip()
        {
            yield return new WaitForSeconds(deathClipDuration);
            hideAfterDeathRoutine = null;
            base.HideOnDeath();
        }

        #endregion
    }
}
