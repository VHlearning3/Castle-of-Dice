using System;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Real-time 3D exploration character controller for Castle of the D20.
    /// Walks the hero to clicked spots along runtime NavMesh paths (Baldur's Gate 3 controls; WASD pans the camera),
    /// with gamepad stick steering relative to the main camera,
    /// smooth rotational steering, gravity and slope grounding via CharacterController.
    /// Yields control and automatically snaps to the nearest grid tile when transitioning into turn-based combat.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerExplorationMovement : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Movement Settings")]
        [Tooltip("Forward and lateral movement speed during free exploration in units per second.")]
        [SerializeField] private float moveSpeed = 5.5f;

        [Tooltip("Turning and orientation smoothing speed in degrees/radians per second.")]
        [SerializeField] private float rotationSpeed = 14.0f;

        [Header("Gravity & Physics")]
        [Tooltip("Downward gravitational acceleration applied when not grounded.")]
        [SerializeField] private float gravity = -20.0f;

        [Tooltip("Slight downward velocity applied while grounded to stick firmly to terrain slopes.")]
        [SerializeField] private float groundedStickForce = -2.0f;

        [Header("Camera Alignment")]
        [Tooltip("Camera used to calculate horizontal movement vectors. Defaults to Camera.main.")]
        [SerializeField] private Camera explorationCamera;

        [Header("Combat Transition")]
        [Tooltip("Automatically snap to the nearest tactical GridTile when entering Combat mode.")]
        [SerializeField] private bool autoSnapOnCombat = true;

        [Header("Diagnostics")]
        [Tooltip("Enables verbose runtime diagnostic logging for input and component states.")]
        [SerializeField] private bool debugLogging = true;

        [Header("Animation")]
        [Tooltip("Animator driving character movement locomotion.")]
        [SerializeField] private Animator animator;

        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

        #endregion

        #region Private State

        private CharacterController characterController;
        private PlayerUnit playerUnit;
        private float verticalVelocity = 0f;
        private bool hasLoggedMissingCamera = false;
        private float lastBlockedInputLogTime = -10f;

        #endregion

        #region Public Properties

        /// <summary>Whether the player is currently actively moving via input.</summary>
        public bool IsMoving { get; private set; }

        /// <summary>Drives locomotion on a different model (the hero's class model was swapped).</summary>
        public void SetAnimator(Animator newAnimator)
        {
            animator = newAnimator;
            if (animator != null) animator.SetBool(IsMovingHash, IsMoving);
        }

        /// <summary>Current normalized world-space horizontal movement direction.</summary>
        public Vector3 CurrentMoveDirection { get; private set; } = Vector3.zero;

        /// <summary>Current movement speed setting.</summary>
        public float MoveSpeed
        {
            get => moveSpeed;
            set => moveSpeed = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Party (Vili, 2026-11-29): a companion walks only where <see cref="CompanionFollower"/> sends it. It reads
        /// no input, never moves the camera or the click marker and never snaps to the spawn point.
        /// </summary>
        public bool IsCompanion { get; set; }

        /// <summary>Multiplies the walking speed (a companion jogs to catch up). 1 = normal.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        #endregion

        #region Sneaking

        /// <summary>Key that toggles sneaking while exploring.</summary>
        public const KeyCode SneakKey = KeyCode.V;

        /// <summary>Walking speed while sneaking, as a share of the normal speed.</summary>
        public const float SneakSpeedFactor = 0.5f;

        /// <summary>
        /// Whether the hero is sneaking (V): walking slowly and quietly, so walking into a fight calls for a
        /// Stealth check that can surprise the enemies (Vili, 2026-10-06).
        /// </summary>
        public static bool IsSneaking { get; private set; }

        /// <summary>Fired when sneaking starts or stops.</summary>
        public static event Action<bool> OnSneakChanged;

        /// <summary>Starts or stops sneaking.</summary>
        public static void SetSneaking(bool sneaking)
        {
            if (IsSneaking == sneaking) return;
            IsSneaking = sneaking;
            OnSneakChanged?.Invoke(sneaking);
        }

        private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
        private Animator walkParamAnimator;
        private bool animatorHasWalk;

        // Models with a separate walk clip (the mage) walk while sneaking instead of running
        private void SetSneakWalk(bool walking)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (walkParamAnimator != animator)
            {
                walkParamAnimator = animator;
                animatorHasWalk = false;
                AnimatorControllerParameter[] parameters = animator.parameters;
                for (int i = 0; i < parameters.Length; i++)
                {
                    if (parameters[i].nameHash == IsWalkingHash && parameters[i].type == AnimatorControllerParameterType.Bool) animatorHasWalk = true;
                }
            }
            if (animatorHasWalk) animator.SetBool(IsWalkingHash, walking);
        }

        private void HandleSneakToggle()
        {
            if (!GameInput.GetKeyDown(SneakKey)) return;
            if (UI.InventoryUI.IsOpen || UI.StoryPanelUI.IsOpen) return;

            SetSneaking(!IsSneaking);
            UI.LockpickMinigameUI.ShowToast(IsSneaking
                ? "Sneaking (V): walk quietly and catch enemies off guard."
                : "You stop sneaking.");
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            // 1. Remove redundant static CapsuleCollider that conflicts with CharacterController physics sweeps
            CapsuleCollider redundantCapsule = GetComponent<CapsuleCollider>();
            if (redundantCapsule != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(redundantCapsule);
                }
                else
                {
                    DestroyImmediate(redundantCapsule);
                }
                Debug.Log($"[PlayerExplorationMovement] Removed redundant static CapsuleCollider from {name}.");
            }

            characterController = GetComponent<CharacterController>();
            if (characterController == null)
            {
                characterController = gameObject.AddComponent<CharacterController>();
                Debug.LogWarning($"[PlayerExplorationMovement] CharacterController missing on {name}; automatically attached.");
            }

            // Ensure CharacterController is enabled and configured with valid dimensions
            if (!characterController.enabled)
            {
                characterController.enabled = true;
                Debug.Log($"[PlayerExplorationMovement] Explicitly enabled CharacterController on {name}.");
            }

            if (characterController.height < 0.2f)
            {
                characterController.height = 2.0f;
            }

            // The controller rests a skin width above whatever it stands on, so its capsule starts one skin width
            // above local y = 0: that way the hero's feet (the pivot) touch the floor instead of hovering 8 cm over
            // it (Vili, 2026-10-11)
            characterController.center = new Vector3(0f, characterController.height * 0.5f + characterController.skinWidth, 0f);

            playerUnit = GetComponent<PlayerUnit>();
            EnsureCameraReference();

            if (debugLogging)
            {
                string camName = explorationCamera != null ? explorationCamera.name : "None";
                Debug.Log($"[PlayerExplorationMovement] Awake on '{name}'. CC Enabled: {characterController.enabled}, Center: {characterController.center}, Camera: '{camName}', MoveSpeed: {moveSpeed}.");
            }
        }

        private void Start()
        {
            EnsureCameraReference();

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (IsCompanion) return;

            // Guarantee exploration input is active and not suspended
            GameInput.SetExplorationInputEnabled(true);

            if (!characterController.enabled)
            {
                characterController.enabled = true;
                Debug.LogWarning($"[PlayerExplorationMovement] CharacterController was disabled at Start on {name}; re-enabled.");
            }

            if (debugLogging)
            {
                GamePlayMode currentMode = GameManager.Instance != null ? GameManager.Instance.CurrentMode : GamePlayMode.Exploration;
                Debug.Log($"[PlayerExplorationMovement] Start: Active GamePlayMode is '{currentMode}'. Ready for click-to-move.");
            }

            // Check for StartSpawnPoint in scene and spawn here on initial game launch
            StartSpawnPoint spawnPoint = StartSpawnPoint.GetSpawnPoint();
            if (spawnPoint != null && spawnPoint.SnapPlayerOnStart)
            {
                spawnPoint.SpawnPlayer(this);
            }
        }

        private void OnEnable()
        {
            GameManager.OnPlayModeChanged += HandlePlayModeChanged;
        }

        private void OnDisable()
        {
            GameManager.OnPlayModeChanged -= HandlePlayModeChanged;
        }

        private void Update()
        {
            // Verify CharacterController remains enabled
            if (characterController != null && !characterController.enabled)
            {
                // Only re-enable if we are not actively in turn-based combat
                if (GameManager.Instance == null || GameManager.Instance.CurrentMode == GamePlayMode.Exploration)
                {
                    characterController.enabled = true;
                }
            }

            // Mode Guard: Movement is only active in Exploration mode
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Exploration)
            {
                // If the player attempts to move during Combat or Dialogue, log diagnostic warning
                Vector3 attemptedInput = PollRawInput();
                if (debugLogging && attemptedInput.sqrMagnitude > 0.001f && (Time.time - lastBlockedInputLogTime > 2.0f))
                {
                    lastBlockedInputLogTime = Time.time;
                    Debug.Log("[PlayerExplorationMovement] Gamepad movement ignored outside Exploration mode.");
                }

                // Stop the run cycle too, otherwise the knight keeps running through combat/dialogue
                // (but not while the hero walks between combat grid tiles, which drives IsMoving itself)
                bool walkingOnGrid = playerUnit != null && playerUnit.IsWalking;
                if (!walkingOnGrid && animator != null && animator.GetBool(IsMovingHash))
                {
                    animator.SetBool(IsMovingHash, false);
                }

                if (IsMoving)
                {
                    IsMoving = false;
                    CurrentMoveDirection = Vector3.zero;
                    if (debugLogging) Debug.Log("[PlayerExplorationMovement] Locomotion halted due to mode transition.");
                }

                if (HasDestination) StopMoving();
                ApplyGravityOnly();
                return;
            }

            if (!IsCompanion) HandleSneakToggle();
            HandleLocomotion();
        }

        #endregion

        #region Camera Management

        private Camera EnsureCameraReference()
        {
            if (explorationCamera == null)
            {
                explorationCamera = Camera.main;

                if (explorationCamera == null)
                {
                    explorationCamera = FindAnyObjectByType<Camera>();
                }

                if (explorationCamera == null && !hasLoggedMissingCamera)
                {
                    hasLoggedMissingCamera = true;
                    Debug.LogError("[PlayerExplorationMovement] No Camera found in scene! Movement direction will default to world coordinates.");
                }
            }

            return explorationCamera;
        }

        #endregion

        #region Locomotion & Steering

        /// <summary>
        /// Reads player input through cross-compatible GameInput bridge
        /// (supporting both New Input System and Legacy Input Manager).
        /// </summary>
        private Vector3 PollRawInput()
        {
            // WASD pans the camera now (Baldur's Gate 3 controls); the hero walks by mouse click or gamepad stick
            if (IsCompanion) return Vector3.zero;
            Vector2 move2D = GameInput.GetGamepadMoveVector();
            return new Vector3(move2D.x, 0f, move2D.y);
        }

        private void HandleLocomotion()
        {
            Vector3 inputDirection = PollRawInput();
            Camera cam = EnsureCameraReference();
            Vector3 moveDirection = Vector3.zero;

            bool wasMoving = IsMoving;
            IsSteeredDirectly = inputDirection.sqrMagnitude > 0.001f;
            if (IsSteeredDirectly && HasDestination) StopMoving();
            if (HasDestination && !GameInput.IsExplorationInputEnabled) StopMoving();

            Vector3 clickDirection = HasDestination ? SteerAlongPath() : Vector3.zero;

            if (clickDirection.sqrMagnitude > 0.001f)
            {
                moveDirection = clickDirection;
                CurrentMoveDirection = moveDirection;
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

                IsMoving = true;
                if (animator != null) animator.SetBool(IsMovingHash, true);
                SetSneakWalk(IsSneaking);
            }
            else if (inputDirection.sqrMagnitude > 0.001f)
            {
                // Project camera orientation onto horizontal XZ plane
                Vector3 camForward = cam != null ? cam.transform.forward : Vector3.forward;
                Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;

                camForward.y = 0f;
                camRight.y = 0f;
                camForward.Normalize();
                camRight.Normalize();

                moveDirection = (camForward * inputDirection.z + camRight * inputDirection.x).normalized;
                CurrentMoveDirection = moveDirection;

                // Smooth rotational steering towards movement vector
                if (moveDirection.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
                }

                IsMoving = true;
                if (animator != null) animator.SetBool(IsMovingHash, true);
                SetSneakWalk(IsSneaking);

                if (!wasMoving && debugLogging)
                {
                    Debug.Log($"[PlayerExplorationMovement] Locomotion started (Input: {inputDirection}).");
                }
            }
            else
            {
                IsMoving = false;
                CurrentMoveDirection = Vector3.zero;
                if (animator != null) animator.SetBool(IsMovingHash, false);

                if (wasMoving && debugLogging)
                {
                    Debug.Log("[PlayerExplorationMovement] Locomotion stopped.");
                }
            }

            // Gravity & Vertical Ground Sticking
            if (characterController != null && characterController.enabled)
            {
                if (characterController.isGrounded)
                {
                    if (verticalVelocity < 0f)
                    {
                        verticalVelocity = groundedStickForce;
                    }
                }
                else
                {
                    verticalVelocity += gravity * Time.deltaTime;
                }

                float speed = (IsSneaking ? moveSpeed * SneakSpeedFactor : moveSpeed) * Mathf.Max(0f, SpeedMultiplier);
                Vector3 motion = moveDirection * speed + Vector3.up * verticalVelocity;
                characterController.Move(motion * Time.deltaTime);
            }
        }

        #endregion

        #region Click To Move

        private const int MaxPathCorners = 64;
        private const float CornerReachDistance = 0.25f;
        private const float StuckCheckInterval = 0.5f;
        private const float StuckMinProgress = 0.12f;

        private readonly Vector3[] pathCorners = new Vector3[MaxPathCorners];
        private int pathCornerCount;
        private int pathCornerIndex;
        private Interactable pendingInteraction;
        private float nextStuckCheckTime;
        private Vector3 stuckCheckPosition;

        /// <summary>Whether the hero is walking to a clicked spot.</summary>
        public bool HasDestination { get; private set; }

        /// <summary>
        /// Whether the current walk found no NavMesh path and heads straight for the spot, sliding along whatever
        /// is in the way (it can get stuck on a lantern or a barrel).
        /// </summary>
        public bool WalkingStraight { get; private set; }

        /// <summary>Whether a gamepad stick is steering the hero this frame.</summary>
        public bool IsSteeredDirectly { get; private set; }

        /// <summary>Goes up by one every time the hero is sent somewhere new (the camera re-centres on it).</summary>
        public int DestinationVersion { get; private set; }

        /// <summary>
        /// Walks the hero to <paramref name="point"/> along a NavMesh path (straight when there is none),
        /// as a click on the ground does in Baldur's Gate 3. Returns false outside exploration.
        /// </summary>
        public bool MoveTo(Vector3 point, bool showMarker = true)
        {
            return BeginMove(point, null, showMarker);
        }

        /// <summary>
        /// Walks the hero up to <paramref name="target"/> and uses it on arrival (talk, open, pick up).
        /// </summary>
        public bool WalkToInteract(Interactable target)
        {
            if (target == null) return false;
            if (playerUnit != null && target.CanInteract(playerUnit))
            {
                target.TriggerInteraction(playerUnit);
                return true;
            }

            Vector3 goal = target.transform.position;
            Collider col = target.GetComponent<Collider>();
            if (col == null) col = target.GetComponentInChildren<Collider>();
            if (col != null && col.enabled && !(col is MeshCollider mesh && !mesh.convex))
            {
                Vector3 probe = transform.position;
                probe.y = col.bounds.center.y;
                goal = col.ClosestPoint(probe);
                goal.y = transform.position.y;
            }
            return BeginMove(goal, target, false);
        }

        /// <summary>Stops a click-to-move walk where the hero stands.</summary>
        public void StopMoving()
        {
            HasDestination = false;
            pendingInteraction = null;
            pathCornerCount = 0;
            pathCornerIndex = 0;
            if (!IsCompanion) ClickMoveMarker.Hide();
        }

        private bool BeginMove(Vector3 point, Interactable interaction, bool showMarker)
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Exploration) return false;
            if (!GameInput.IsExplorationInputEnabled) return false;

            Vector3 from = transform.position;
            pathCornerCount = 0;
            if (RuntimeNavMesh.EnsureCovers(from, point, transform))
            {
                pathCornerCount = RuntimeNavMesh.FindPath(from, point, pathCorners, out bool complete);
                if (interaction != null && complete && pathCornerCount >= 2
                    && interaction.DistanceTo(pathCorners[pathCornerCount - 1]) > interaction.InteractionRadius)
                {
                    complete = false; // gets somewhere, but not within reach of it
                }
                if (interaction != null && !complete)
                {
                    // The spot beside it is off the NavMesh (a gate's pivot up in its arch, a chest boxed in by
                    // crates): walk to the nearest floor round it that a path really reaches (2026-12-01)
                    Bounds around = ApproachBounds(interaction, out float standOff);
                    int approach = RuntimeNavMesh.FindApproachPath(from, around, standOff, pathCorners);
                    if (approach >= 2) pathCornerCount = approach;
                }
            }

            WalkingStraight = pathCornerCount < 2;
            if (pathCornerCount < 2)
            {
                // No path found: walk straight and let the CharacterController slide along what is in the way
                pathCorners[0] = from;
                pathCorners[1] = point;
                pathCornerCount = 2;
            }
            else if (interaction == null)
            {
                // A click just off the NavMesh (a rug, a step) still ends where the player clicked
                Vector3 last = pathCorners[pathCornerCount - 1];
                if (pathCornerCount < MaxPathCorners && FlatDistance(last, point) > 0.3f && FlatDistance(last, point) < 1.5f)
                {
                    pathCorners[pathCornerCount++] = point;
                }
            }

            pathCornerIndex = 1;
            pendingInteraction = interaction;
            HasDestination = true;
            DestinationVersion++;
            nextStuckCheckTime = Time.time + StuckCheckInterval;
            stuckCheckPosition = from;

            if (showMarker && !IsCompanion) ClickMoveMarker.Show(pathCorners[pathCornerCount - 1]);
            return true;
        }

        /// <summary>
        /// What the hero walks round to find a spot in reach of <paramref name="target"/>: its own collider (reach
        /// is measured to its side), else a point at its pivot; either way standing on the floor below it.
        /// </summary>
        private static Bounds ApproachBounds(Interactable target, out float standOff)
        {
            Collider col = target.GetComponent<Collider>();
            Bounds around;
            if (col != null && col.enabled && col.gameObject.activeInHierarchy && !(col is MeshCollider mesh && !mesh.convex))
            {
                around = col.bounds;
                standOff = Mathf.Clamp(target.InteractionRadius * 0.4f, 0.6f, 1.2f);
            }
            else
            {
                around = new Bounds(target.transform.position, Vector3.zero);
                standOff = Mathf.Clamp(target.InteractionRadius * 0.5f, 0.6f, 1.5f);
            }

            // Its foot: the floor under it, not a pivot up in an arch
            Vector3 down = new Vector3(around.center.x, around.min.y + 0.5f, around.center.z);
            int mask = ~((1 << 2) | (1 << 8) | (1 << 9));
            if (Physics.Raycast(down, Vector3.down, out RaycastHit floor, 12f, mask, QueryTriggerInteraction.Ignore)
                && floor.point.y < around.min.y + 0.6f)
            {
                Vector3 min = around.min, max = around.max;
                min.y = floor.point.y;
                max.y = Mathf.Max(max.y, min.y);
                around.SetMinMax(min, max);
            }
            return around;
        }

        /// <summary>Direction to walk this frame towards the next path corner, or zero when the walk ended.</summary>
        private Vector3 SteerAlongPath()
        {
            Vector3 pos = transform.position;

            if (pendingInteraction != null)
            {
                if (pendingInteraction == null || !pendingInteraction.isActiveAndEnabled || !pendingInteraction.IsInteractable)
                {
                    StopMoving();
                    return Vector3.zero;
                }
                if (playerUnit != null && pendingInteraction.CanInteract(playerUnit))
                {
                    Interactable reached = pendingInteraction;
                    StopMoving();
                    FaceFlat(reached.transform.position - pos);
                    reached.TriggerInteraction(playerUnit);
                    return Vector3.zero;
                }
            }

            while (pathCornerIndex < pathCornerCount && FlatDistance(pos, pathCorners[pathCornerIndex]) < CornerReachDistance)
            {
                pathCornerIndex++;
            }
            if (pathCornerIndex >= pathCornerCount)
            {
                ArriveOrGiveUp();
                return Vector3.zero;
            }

            if (Time.time >= nextStuckCheckTime)
            {
                if (FlatDistance(pos, stuckCheckPosition) < StuckMinProgress)
                {
                    ArriveOrGiveUp();
                    return Vector3.zero;
                }
                stuckCheckPosition = pos;
                nextStuckCheckTime = Time.time + StuckCheckInterval;
            }

            Vector3 to = pathCorners[pathCornerIndex] - pos;
            to.y = 0f;
            return to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.zero;
        }

        private void ArriveOrGiveUp()
        {
            Interactable wanted = pendingInteraction;
            StopMoving();
            if (wanted == null || playerUnit == null) return;

            if (wanted.CanInteract(playerUnit)) wanted.TriggerInteraction(playerUnit);
            else Interactable.ShowTooFarHint();
        }

        private void FaceFlat(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        #endregion

        #region Gravity

        private void ApplyGravityOnly()
        {
            if (characterController == null || !characterController.enabled) return;

            if (characterController.isGrounded)
            {
                verticalVelocity = groundedStickForce;
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
            }

            characterController.Move(Vector3.up * (verticalVelocity * Time.deltaTime));
        }

        #endregion

        #region Teleportation & Spawning

        /// <summary>
        /// Instantly teleports the player to a target world position and rotation,
        /// handling CharacterController deactivation/reactivation safely.
        /// </summary>
        public void TeleportTo(Vector3 worldPosition, Quaternion worldRotation)
        {
            StopMoving();
            bool ccWasEnabled = characterController != null && characterController.enabled;
            if (characterController != null) characterController.enabled = false;

            try
            {
                transform.position = worldPosition;
                transform.rotation = worldRotation;
                verticalVelocity = 0f;
                Physics.SyncTransforms();
            }
            finally
            {
                if (characterController != null && ccWasEnabled)
                {
                    characterController.enabled = true;
                }
            }

            // Keep camera synced immediately (it follows the leader, not a companion)
            if (IsCompanion) return;
            CameraFollow camFollow = FindAnyObjectByType<CameraFollow>();
            if (camFollow != null)
            {
                camFollow.SnapToTarget();
            }
        }

        #endregion

        #region Grid Snapping on Combat Transition

        /// <summary>
        /// Snaps the player smoothly to the nearest GridTile coordinate and updates PlayerUnit spatial registration.
        /// Only executes when actively entering or participating in turn-based combat on the same floor as the grid.
        /// </summary>
        public void SnapToNearestGridTile()
        {
            if (GridManager.Instance == null) return;

            // Only snap if currently in Combat mode
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Combat)
            {
                return;
            }

            // Guard against snapping across floors (e.g. village surface at Y=1 vs cellar at Y=-15)
            float gridY = GridManager.Instance.transform.position.y;
            if (Mathf.Abs(transform.position.y - gridY) > 3.5f)
            {
                Debug.LogWarning($"[PlayerExplorationMovement] Ignored SnapToNearestGridTile: Player elevation ({transform.position.y:F1}) is far from Grid ({gridY:F1}).");
                return;
            }

            Vector2Int gridCoord = GridManager.Instance.GetGridPosition(transform.position);
            GridTile targetTile = GridManager.Instance.GetTileAt(gridCoord);

            // If targetTile is already occupied by the player, it is valid and NOT blocked
            bool isBlockedByOther = targetTile != null && targetTile.IsOccupied && (playerUnit == null || targetTile.OccupyingUnit != playerUnit);
            if (targetTile == null || !targetTile.IsWalkable || isBlockedByOther)
            {
                // Search nearby valid tiles if outside exact boundary but still on the same floor
                float closestDist = float.MaxValue;
                foreach (var kvp in GridManager.Instance.Tiles)
                {
                    bool tileOccupiedByOther = kvp.Value.IsOccupied && (playerUnit == null || kvp.Value.OccupyingUnit != playerUnit);
                    if (kvp.Value != null && kvp.Value.IsWalkable && !tileOccupiedByOther)
                    {
                        if (Mathf.Abs(transform.position.y - kvp.Value.transform.position.y) > 3.5f) continue;

                        float d = Vector3.Distance(transform.position, kvp.Value.transform.position);
                        if (d < closestDist)
                        {
                            closestDist = d;
                            targetTile = kvp.Value;
                            gridCoord = kvp.Key;
                        }
                    }
                }
            }

            if (targetTile != null)
            {
                // If player is already on targetTile, no movement needed
                if (playerUnit != null && playerUnit.CurrentTile == targetTile)
                {
                    targetTile.OccupyingUnit = playerUnit;
                    targetTile.IsOccupied = true;
                    return;
                }

                // Safely disable CharacterController during coordinate repositioning
                bool wasEnabled = characterController != null && characterController.enabled;
                if (characterController != null) characterController.enabled = false;

                try
                {
                    if (playerUnit != null)
                    {
                        playerUnit.MoveToTile(targetTile);
                    }
                    else
                    {
                        transform.position = GridManager.Instance.GetWorldPosition(gridCoord);
                    }
                }
                finally
                {
                    if (characterController != null) characterController.enabled = wasEnabled;
                }

                verticalVelocity = 0f;
                Debug.Log($"[PlayerExplorationMovement] Combat transition: Snapped {name} to GridTile ({gridCoord.x}, {gridCoord.y}).");
            }
        }

        private void HandlePlayModeChanged(GamePlayMode mode)
        {
            if (debugLogging)
            {
                Debug.Log($"[PlayerExplorationMovement] GamePlayMode changed to: {mode}.");
            }

            if (mode == GamePlayMode.Combat && autoSnapOnCombat && !IsCompanion)
            {
                if (GridManager.Instance != null && Mathf.Abs(transform.position.y - GridManager.Instance.transform.position.y) <= 3.5f)
                {
                    SnapToNearestGridTile();
                }
            }
        }

        #endregion
    }
}
