using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// Abstract base class for all combatants on the battlefield (Heroes, Minions, Bosses).
    /// Manages core combat statistics, health events, tile occupancy, status effects, and movement.
    /// </summary>
    [RequireComponent(typeof(StatusEffectController))]
    public abstract class CombatUnit : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Unit Identity")]
        [SerializeField] protected string unitName = "Combatant";

        [Header("Combat Statistics")]
        [SerializeField] protected int maxHP = 20;
        [SerializeField] protected int currentHP = 20;
        [SerializeField] protected int armorClass = 12;
        [SerializeField] protected int movementRange = 3;

        [Header("Components")]
        [SerializeField] protected StatusEffectController statusEffects;
        [SerializeField] protected Animator unitAnimator;

        [Header("Grid Walking")]
        [Tooltip("World units per second while walking tile by tile on the combat grid.")]
        [SerializeField] protected float gridWalkSpeed = 4.0f;
        [Tooltip("Degrees per second the unit turns toward the next tile while walking.")]
        [SerializeField] protected float gridWalkTurnSpeed = 720f;

        #endregion

        #region Protected / Private State

        protected Vector2Int gridPosition;
        protected GridTile currentTile;
        protected bool isDead = false;

        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        // Only animators with both a walk and a run (Elira) have it: grid steps walk, exploring runs
        private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
        private readonly List<Vector3> walkWaypoints = new List<Vector3>(8);
        private Coroutine walkRoutine;
        private Action walkArrivedCallback;
        private bool walkDisabledCharacterController;

        #endregion

        #region Public Properties

        /// <summary>Display name of the unit.</summary>
        public string UnitName => unitName;

        /// <summary>Maximum hit points.</summary>
        public int MaxHP => maxHP;

        /// <summary>Current remaining hit points.</summary>
        public int CurrentHP => currentHP;

        /// <summary>Armor Class determining attack DC for attackers.</summary>
        public virtual int ArmorClass => armorClass + (StatusEffects != null ? StatusEffects.GetArmorClassBonus() : 0);

        /// <summary>
        /// Movement distance in grid tiles per turn, modified by status effects like Frostbite.
        /// </summary>
        public virtual int MovementRange
        {
            get
            {
                if (statusEffects != null)
                {
                    return statusEffects.GetEffectiveMovementRange(movementRange);
                }
                return movementRange;
            }
        }

        /// <summary>Current grid coordinate (X, Y).</summary>
        public Vector2Int GridPosition => gridPosition;

        /// <summary>Reference to the GridTile currently occupied by this unit.</summary>
        public GridTile CurrentTile => currentTile;

        /// <summary>True while the unit is visibly walking along the grid toward its (already occupied) tile.</summary>
        public bool IsWalking => walkRoutine != null;

        /// <summary>Whether the unit is alive and able to participate in combat.</summary>
        public bool IsAlive => !isDead && currentHP > 0;

        /// <summary>Reference to the attached StatusEffectController component.</summary>
        public StatusEffectController StatusEffects
        {
            get
            {
                if (statusEffects == null)
                {
                    statusEffects = GetComponent<StatusEffectController>();
                }
                return statusEffects;
            }
        }

        /// <summary>Cached Animator component controlling unit animations.</summary>
        public Animator UnitAnimator
        {
            get
            {
                if (unitAnimator == null)
                {
                    unitAnimator = GetComponentInChildren<Animator>();
                }
                return unitAnimator;
            }
            set => unitAnimator = value;
        }

        #endregion

        #region Events

        /// <summary>Fired whenever health changes: (currentHP, maxHP).</summary>
        public event Action<int, int> OnHealthChanged;

        /// <summary>Fired when this unit dies.</summary>
        public event Action<CombatUnit> OnUnitDied;

        /// <summary>Global event fired when any combatant dies (e.g. quest kill counters).</summary>
        public static event Action<CombatUnit> OnAnyUnitDied;

        /// <summary>Global event fired when any combatant receives damage: (unit, damageAmount, isCritical).</summary>
        public static event Action<CombatUnit, int, bool> OnAnyUnitDamaged;

        #endregion

        #region Unity Lifecycle

        protected virtual void Awake()
        {
            if (statusEffects == null)
            {
                statusEffects = GetComponent<StatusEffectController>();
            }

            currentHP = maxHP;
        }

        protected virtual void Start()
        {
            EnsureInitialized();
        }

        private bool initializedOnce;

        /// <summary>
        /// Runs <see cref="InitializeUnit"/> once. A unit kept hidden until its fight (a mimic in its chest, the King)
        /// can join the turn order before its own Start runs: the fight calls this first, so its turn already has its
        /// name and stats ("Combatant's turn" in the playtest of 2026-12-01), and the late Start does not reset the
        /// health it has lost by then.
        /// </summary>
        public void EnsureInitialized()
        {
            if (initializedOnce) return;
            initializedOnce = true;
            InitializeUnit();
        }

        protected virtual void OnDisable()
        {
            // A unit hidden or knocked out mid-walk lands on its tile instead of freezing between tiles
            if (walkRoutine != null)
            {
                walkRoutine = null;
                walkArrivedCallback = null;
                SetWalkAnimation(false);
                RestoreWalkCharacterController();
                SnapToTile(currentTile);
            }
        }

        #endregion

        #region Combat Lifecycle

        /// <summary>
        /// Configures initial stats and registers the unit onto the grid at its starting position.
        /// </summary>
        public virtual void InitializeUnit()
        {
            currentHP = Mathf.Clamp(currentHP, 1, maxHP);
            isDead = false;

            // Only locate starting tile if combat is actively running and the unit is on the same floor as the grid
            if (GridManager.Instance != null && currentTile == null &&
                (GameManager.Instance != null && GameManager.Instance.CurrentMode == GamePlayMode.Combat))
            {
                float gridY = GridManager.Instance.transform.position.y;
                if (Mathf.Abs(transform.position.y - gridY) <= 3.5f)
                {
                    Vector2Int initialPos = GridManager.Instance.GetGridPosition(transform.position);
                    GridTile startingTile = GridManager.Instance.GetTileAt(initialPos);
                    if (startingTile != null)
                    {
                        MoveToTile(startingTile);
                    }
                }
            }
        }

        /// <summary>
        /// Ensures that currentTile and gridPosition are accurately synchronized with the unit's transform position on the grid.
        /// </summary>
        public virtual void EnsureTilePosition()
        {
            if (GridManager.Instance == null || GridManager.Instance.Tiles.Count == 0) return;

            // Do not snap units to the grid if not in Combat mode (e.g. during free village exploration)
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Combat) return;

            // Do not snap across different floor elevations (e.g. surface village at Y=1 vs cellar at Y=-15)
            float gridY = GridManager.Instance.transform.position.y;
            if (Mathf.Abs(transform.position.y - gridY) > 3.5f) return;

            // Mid-walk the transform lags behind the tile the unit already occupies
            if (IsWalking) return;

            Vector2Int currentPosOnGrid = GridManager.Instance.GetGridPosition(transform.position);
            if (currentTile == null || !currentTile.gameObject.activeInHierarchy || gridPosition != currentPosOnGrid)
            {
                GridTile pTile = GridManager.Instance.GetTileAt(currentPosOnGrid);
                if (pTile == null || !pTile.IsWalkable)
                {
                    pTile = GridManager.Instance.FindClosestWalkableTile(transform.position);
                }
                if (pTile != null)
                {
                    MoveToTile(pTile);
                }
            }
            else if (currentTile != null)
            {
                currentTile.OccupyingUnit = this;
                currentTile.IsOccupied = true;
            }
        }

        /// <summary>
        /// Applies incoming damage, checks Mana Shield absorption, reduces current HP, and evaluates death.
        /// </summary>
        /// <param name="amount">Amount of raw damage to deal.</param>
        /// <param name="isCritical">Whether the incoming hit was a Natural 20 critical strike.</param>
        public virtual void TakeDamage(int amount, bool isCritical = false)
        {
            if (!IsAlive || amount <= 0) return;

            // Check Mana Shield absorption
            if (statusEffects != null && statusEffects.ConsumeManaShield())
            {
                Debug.Log($"[CombatUnit] {unitName}'s Mana Shield completely absorbed {amount} damage!");
                return;
            }

            currentHP = Mathf.Max(0, currentHP - amount);
            // A blow wakes a sleeper (Mother Hollow's Sleep Gaze)
            if (statusEffects != null && statusEffects.HasEffect(StatusEffectType.Asleep)) statusEffects.RemoveEffect(StatusEffectType.Asleep);
            Debug.Log($"[CombatUnit] {unitName} took {amount} damage{(isCritical ? " (CRITICAL HIT!)" : "")}. Remaining HP: {currentHP}/{maxHP}");

            OnHealthChanged?.Invoke(currentHP, maxHP);
            OnAnyUnitDamaged?.Invoke(this, amount, isCritical);

            if (currentHP <= 0)
            {
                // Not every enemy controller has these triggers (playtest 2026-12-01: "Parameter 'TakeHit' does not exist")
                TrySetAnimatorTrigger("Die");
                Die();
            }
            else
            {
                TrySetAnimatorTrigger("TakeHit");
            }
        }

        /// <summary>
        /// Restores hit points up to maximum health.
        /// </summary>
        /// <param name="amount">Hit points restored.</param>
        public virtual void Heal(int amount)
        {
            if (!IsAlive || amount <= 0) return;

            // Mummy's Curse (Lord Aldous): healing is halved while it lasts
            if (statusEffects != null && statusEffects.HasEffect(StatusEffectType.MummyCurse)) amount = Mathf.Max(1, amount / 2);

            currentHP = Mathf.Min(maxHP, currentHP + amount);
            Debug.Log($"[CombatUnit] {unitName} healed for {amount} HP. Current HP: {currentHP}/{maxHP}");

            NotifyHealthChanged();
        }

        /// <summary>
        /// Turns the unit on the horizontal plane to look at <paramref name="worldPoint"/>.
        /// </summary>
        public void FaceTowards(Vector3 worldPoint)
        {
            Vector3 dir = worldPoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        /// <summary>
        /// Brings a fallen unit back for an encounter retry: reactivates it, restores full HP,
        /// clears lingering status effects and re-registers it on the grid.
        /// </summary>
        public virtual void Revive()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            isDead = false;
            currentHP = maxHP;
            if (StatusEffects != null) StatusEffects.ClearAllEffects();
            currentTile = null;
            EnsureTilePosition();
            NotifyHealthChanged();
        }

        /// <summary>
        /// Called when an attacker's melee attack against this unit misses. With Shield Wall active,
        /// strikes back at an adjacent attacker for 1d6 (+ permanent weapon bonus for heroes).
        /// </summary>
        public virtual void ResolveCounterAttack(CombatUnit attacker)
        {
            if (!IsAlive || attacker == null || !attacker.IsAlive || StatusEffects == null) return;
            if (!StatusEffects.HasEffect(StatusEffectType.ShieldWall)) return;

            GridManager grid = GridManager.Instance;
            if (grid != null && grid.GetDistance(gridPosition, attacker.GridPosition) > 1) return;

            int counterDamage = DiceSystem.RollD6() + (this is PlayerUnit hero ? hero.WeaponDamageBonus : 0);
            Debug.Log($"[CombatUnit] {unitName} counterattacks {attacker.UnitName} from behind the Shield Wall for {counterDamage} damage!");
            attacker.TakeDamage(counterDamage);
        }

        /// <summary>
        /// Invokes the OnHealthChanged event with current and max health values.
        /// </summary>
        public void NotifyHealthChanged()
        {
            OnHealthChanged?.Invoke(currentHP, maxHP);
        }

        /// <summary>
        /// Releases the currently occupied tile without moving to a new tile.
        /// Useful when transitioning to free-form exploration mode.
        /// </summary>
        public virtual void ClearTile()
        {
            if (currentTile != null && currentTile.OccupyingUnit == this)
            {
                currentTile.OccupyingUnit = null;
                currentTile.IsOccupied = false;
            }
            currentTile = null;
        }

        /// <summary>
        /// Moves this unit to an unoccupied grid tile and updates spatial coordinates.
        /// </summary>
        public virtual void MoveToTile(GridTile tile)
        {
            if (tile == null) return;

            StopWalking();

            // Release previous tile
            if (currentTile != null && currentTile.OccupyingUnit == this)
            {
                currentTile.OccupyingUnit = null;
                currentTile.IsOccupied = false;
            }

            // Assign new tile
            currentTile = tile;
            currentTile.OccupyingUnit = this;
            currentTile.IsOccupied = true;
            gridPosition = tile.GridPosition;

            SnapToTile(tile);
        }

        /// <summary>
        /// Occupies <paramref name="tile"/> right away (so game logic sees the move instantly) and then
        /// walks there tile by tile with the IsMoving animation, instead of teleporting.
        /// <paramref name="onArrived"/> runs once the unit reaches the tile; outside Play Mode the unit
        /// snaps and the callback runs immediately.
        /// </summary>
        public virtual void WalkToTile(GridTile tile, Action onArrived = null)
        {
            if (tile == null) return;

            Vector3 startWorldPos = transform.position;
            Vector2Int startGridPos = gridPosition;
            GridManager grid = GridManager.Instance;

            // Plan the route before occupancy changes, while the start tile is still ours
            List<GridTile> path = grid != null ? grid.FindPath(startGridPos, tile.GridPosition) : null;

            MoveToTile(tile);

            if (!Application.isPlaying || !isActiveAndEnabled || grid == null)
            {
                onArrived?.Invoke();
                return;
            }

            // MoveToTile placed us at the standing height for the destination; keep that height offset on every waypoint
            Vector3 finalWorldPos = transform.position;
            float standingOffsetY = finalWorldPos.y - grid.GetWorldPosition(tile.GridPosition).y;

            walkWaypoints.Clear();
            if (path != null)
            {
                for (int i = 0; i < path.Count - 1; i++)
                {
                    if (path[i] == null) continue;
                    Vector3 waypoint = grid.GetWorldPosition(path[i].GridPosition);
                    waypoint.y += standingOffsetY;
                    walkWaypoints.Add(waypoint);
                }
            }
            walkWaypoints.Add(finalWorldPos);

            SetTransformPosition(startWorldPos);
            walkArrivedCallback = onArrived;
            walkRoutine = StartCoroutine(WalkAlongWaypoints());
        }

        private IEnumerator WalkAlongWaypoints()
        {
            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null && cc.enabled)
            {
                cc.enabled = false;
                walkDisabledCharacterController = true;
            }

            SetWalkAnimation(true);

            for (int i = 0; i < walkWaypoints.Count; i++)
            {
                Vector3 waypoint = walkWaypoints[i];
                while (true)
                {
                    Vector3 toWaypoint = waypoint - transform.position;
                    toWaypoint.y = 0f;
                    if (toWaypoint.sqrMagnitude > 0.0001f)
                    {
                        Quaternion look = Quaternion.LookRotation(toWaypoint.normalized, Vector3.up);
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, gridWalkTurnSpeed * Time.deltaTime);
                    }

                    transform.position = Vector3.MoveTowards(transform.position, waypoint, gridWalkSpeed * Time.deltaTime);
                    if ((transform.position - waypoint).sqrMagnitude < 0.0001f) break;
                    yield return null;
                }
            }

            SetWalkAnimation(false);
            Physics.SyncTransforms();
            RestoreWalkCharacterController();

            walkRoutine = null;
            Action arrived = walkArrivedCallback;
            walkArrivedCallback = null;
            arrived?.Invoke();
        }

        /// <summary>
        /// Runs <paramref name="action"/> when the current walk ends, or right away if the unit is not walking.
        /// Dropped if the walk is cancelled.
        /// </summary>
        public void WhenWalkFinished(Action action)
        {
            if (action == null) return;
            if (walkRoutine == null)
            {
                action();
                return;
            }
            walkArrivedCallback += action;
        }

        /// <summary>
        /// Counts as walking for <paramref name="seconds"/> without moving (a teleport's appear effect), so the
        /// turn waits before the attack; outside Play Mode <paramref name="onArrived"/> runs at once.
        /// </summary>
        protected void HoldAsWalking(float seconds, Action onArrived = null)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || seconds <= 0f)
            {
                onArrived?.Invoke();
                return;
            }

            walkArrivedCallback = onArrived;
            walkRoutine = StartCoroutine(HoldRoutine(seconds));
        }

        private IEnumerator HoldRoutine(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            walkRoutine = null;
            Action arrived = walkArrivedCallback;
            walkArrivedCallback = null;
            arrived?.Invoke();
        }

        /// <summary>Cancels an in-progress walk and lands the unit on the tile it already occupies.</summary>
        public void StopWalking()
        {
            if (walkRoutine == null) return;

            StopCoroutine(walkRoutine);
            walkRoutine = null;
            walkArrivedCallback = null;
            SetWalkAnimation(false);
            RestoreWalkCharacterController();
        }

        private void RestoreWalkCharacterController()
        {
            if (!walkDisabledCharacterController) return;
            walkDisabledCharacterController = false;

            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = true;
        }

        private void SetWalkAnimation(bool moving)
        {
            Animator animator = UnitAnimator;
            if (animator == null || animator.runtimeAnimatorController == null) return;

            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].type != AnimatorControllerParameterType.Bool) continue;
                if (parameters[i].nameHash == IsWalkingHash) animator.SetBool(IsWalkingHash, moving);
                if (parameters[i].nameHash == IsMovingHash) animator.SetBool(IsMovingHash, moving);
            }
        }

        /// <summary>
        /// Fires <paramref name="trigger"/> on the unit's animator if its controller has that trigger
        /// (e.g. Elira's per-ability casts). Returns false when it does not, so the caller can fall back.
        /// </summary>
        public bool TrySetAnimatorTrigger(string trigger)
        {
            Animator animator = UnitAnimator;
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(trigger)) return false;

            int hash = Animator.StringToHash(trigger);
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].nameHash == hash && parameters[i].type == AnimatorControllerParameterType.Trigger)
                {
                    animator.SetTrigger(hash);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Places the unit's transform standing on top of <paramref name="tile"/>.</summary>
        private void SnapToTile(GridTile tile)
        {
            if (tile == null) return;

            Vector3 targetWorldPos = GridManager.Instance != null
                ? GridManager.Instance.GetWorldPosition(tile.GridPosition)
                : tile.transform.position;

            // Adjust vertical position so the unit stands cleanly on top of the tile surface
            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null)
            {
                float bottomOffset = (cc.height * 0.5f) - cc.center.y;
                if (bottomOffset > 0f)
                {
                    targetWorldPos.y += bottomOffset;
                }
            }
            else
            {
                Collider col = GetComponent<Collider>();
                if (col != null)
                {
                    targetWorldPos.y += col.bounds.extents.y;
                }
            }

            SetTransformPosition(targetWorldPos);
        }

        /// <summary>Moves the transform safely even when a CharacterController is present.</summary>
        private void SetTransformPosition(Vector3 worldPos)
        {
            CharacterController cc = GetComponent<CharacterController>();
            bool ccWasEnabled = cc != null && cc.enabled;
            if (ccWasEnabled) cc.enabled = false;

            try
            {
                transform.position = worldPos;
                Physics.SyncTransforms();
            }
            finally
            {
                if (ccWasEnabled) cc.enabled = true;
            }
        }

        /// <summary>
        /// Handles death cleanup, frees the occupied tile, and triggers death notifications.
        /// </summary>
        public virtual void Die()
        {
            if (isDead) return;

            isDead = true;
            currentHP = 0;

            if (currentTile != null && currentTile.OccupyingUnit == this)
            {
                currentTile.OccupyingUnit = null;
                currentTile.IsOccupied = false;
            }

            Debug.Log($"[CombatUnit] {unitName} has died.");
            OnUnitDied?.Invoke(this);
            OnAnyUnitDied?.Invoke(this);

            HideOnDeath();
        }

        /// <summary>
        /// Removes the fallen unit from the battlefield. Overridden by units that stay in the world
        /// after losing (e.g. a knocked-out villager).
        /// </summary>
        protected virtual void HideOnDeath()
        {
            gameObject.SetActive(false);
        }

        #endregion
    }
}
