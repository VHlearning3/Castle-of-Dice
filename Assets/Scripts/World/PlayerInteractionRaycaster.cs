using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Core;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Player mouse interaction controller for 3D isometric exploration.
    /// Raycasts from the active camera on mouse click to detect Interactable objects (NPCs, chests, doors)
    /// and invokes TriggerInteraction when within valid interaction radius, or walks the hero there first.
    /// A click on the ground walks the hero there (click-to-move, Baldur's Gate 3 controls, 2026-10-07).
    /// Includes intelligent UI pass-through filtering to prevent full-screen HUD panels from swallowing clicks.
    /// </summary>
    public class PlayerInteractionRaycaster : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Targeting & Camera")]
        [Tooltip("Camera used for mouse screen-to-world raycasting (defaults to Camera.main).")]
        [SerializeField] private Camera targetCamera;

        [Tooltip("The player character instance performing interactions.")]
        [SerializeField] private PlayerUnit player;

        [Header("Raycast Settings")]
        [Tooltip("Maximum raycast distance from the camera into the world.")]
        [SerializeField] private float maxRaycastDistance = 150f;

        [Tooltip("Layers checked for interactable colliders (defaults to Everything if unassigned).")]
        [SerializeField] private LayerMask interactableLayers = ~0;

        [Header("UI Filtering")]
        [Tooltip("When enabled, clicks over non-interactive UI backgrounds (like HUD canvas panels) pass through to 3D interactables.")]
        [SerializeField] private bool passThroughNonInteractiveUI = true;

        [Header("Diagnostics")]
        [Tooltip("Enables verbose runtime logging for mouse raycasts, hits, and UI intercepts.")]
        [SerializeField] private bool debugLogging = true;

        #endregion

        #region Private State

        private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            EnsureCamera();
            EnsurePlayer();
            ValidateLayerMask();

            if (debugLogging)
            {
                string camName = targetCamera != null ? targetCamera.name : "None";
                string pName = player != null ? player.name : "None";
                Debug.Log($"[PlayerInteractionRaycaster] Awake on '{name}'. Camera: '{camName}', Player: '{pName}', LayerMask: {interactableLayers.value}.");
            }
        }

        private void Start()
        {
            EnsureCamera();
            EnsurePlayer();
            ValidateLayerMask();
        }

        private void Update()
        {
            // Only perform exploration raycasting while in free exploration mode
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Exploration)
            {
                return;
            }

            HandleMouseInteraction();
        }

        #endregion

        #region Setup & Validation

        private Camera EnsureCamera()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null)
                {
                    targetCamera = FindAnyObjectByType<Camera>();
                }

                if (targetCamera == null && debugLogging)
                {
                    Debug.LogWarning("[PlayerInteractionRaycaster] No Camera found in scene! Mouse raycasting inactive until a Camera exists.");
                }
            }

            return targetCamera;
        }

        private PlayerUnit EnsurePlayer()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerUnit>();
                if (player == null && debugLogging)
                {
                    Debug.LogWarning("[PlayerInteractionRaycaster] No PlayerUnit found in scene to associate with interactions.");
                }
            }

            return player;
        }

        private void ValidateLayerMask()
        {
            if (interactableLayers.value == 0)
            {
                interactableLayers = ~0;
                Debug.LogWarning("[PlayerInteractionRaycaster] interactableLayers was set to Nothing (0); defaulting to Everything (~0).");
            }
        }

        #endregion

        #region Interaction Handling

        private const float HoldMoveInterval = 0.12f;
        private readonly RaycastHit[] clickHits = new RaycastHit[24];
        private PlayerExplorationMovement playerMovement;
        private bool holdMoving;
        private float nextHoldMoveTime;

        private void HandleMouseInteraction()
        {
            // Holding the left button after a ground click keeps steering the hero to the cursor (as in Baldur's Gate 3)
            if (holdMoving)
            {
                if (!GameInput.GetLeftMouseButton() || !GameInput.IsExplorationInputEnabled)
                {
                    holdMoving = false;
                }
                else if (Time.unscaledTime >= nextHoldMoveTime && !GameInput.GetLeftMouseButtonDown())
                {
                    nextHoldMoveTime = Time.unscaledTime + HoldMoveInterval;
                    if (TryPickClick(out _, out Vector3 holdPoint, out bool holdGround) && holdGround)
                    {
                        PlayerExplorationMovement mover = EnsureMovement();
                        if (mover != null) mover.MoveTo(holdPoint, false);
                    }
                }
            }

            // Primary mouse button (Left click) via cross-compatible GameInput
            if (!GameInput.GetLeftMouseButtonDown()) return;
            if (!GameInput.IsExplorationInputEnabled || Time.timeScale <= 0f) return;

            // Check if mouse is over interactive UI elements
            if (IsPointerOverInteractiveUI())
            {
                return;
            }

            PlayerUnit activePlayer = EnsurePlayer();
            if (activePlayer == null) return;

            if (!TryPickClick(out Interactable interactable, out Vector3 point, out bool isGround))
            {
                if (debugLogging)
                {
                    Debug.Log($"[PlayerInteractionRaycaster] Click at {GameInput.GetMousePosition()} hit nothing to walk to or use.");
                }
                return;
            }

            PlayerExplorationMovement movement = EnsureMovement();

            if (interactable != null)
            {
                if (!Interactable.ClaimClick()) return; // OnMouseDown already handled this click

                if (interactable.CanInteract(activePlayer))
                {
                    if (debugLogging)
                    {
                        Debug.Log($"[PlayerInteractionRaycaster] Interaction triggered on '{interactable.name}' ({interactable.PromptMessage}).");
                    }
                    if (movement != null) movement.StopMoving();
                    interactable.TriggerInteraction(activePlayer);
                }
                else if (movement != null && movement.WalkToInteract(interactable))
                {
                    if (debugLogging)
                    {
                        Debug.Log($"[PlayerInteractionRaycaster] Walking to '{interactable.name}' ({interactable.PromptMessage}) to use it.");
                    }
                }
                else
                {
                    Interactable.ShowTooFarHint();
                }
                return;
            }

            if (isGround && movement != null && movement.MoveTo(point))
            {
                holdMoving = true;
                nextHoldMoveTime = Time.unscaledTime + HoldMoveInterval * 2f;
            }
        }

        private PlayerExplorationMovement EnsureMovement()
        {
            if (playerMovement == null)
            {
                PlayerUnit p = EnsurePlayer();
                if (p != null) playerMovement = p.GetComponent<PlayerExplorationMovement>();
            }
            return playerMovement;
        }

        /// <summary>
        /// Finds what the cursor points at: the nearest usable <see cref="Interactable"/>, else a walkable point.
        /// Walls the camera has cut away, trigger volumes and the hero are clicked through.
        /// </summary>
        private bool TryPickClick(out Interactable interactable, out Vector3 point, out bool isGround)
        {
            return TryPickAt(GameInput.GetMousePosition(), out interactable, out point, out isGround);
        }

        /// <summary>What a click at <paramref name="screenPoint"/> would use (null for the ground or nothing).</summary>
        public Interactable PickInteractableAt(Vector2 screenPoint)
        {
            return TryPickAt(screenPoint, out Interactable found, out _, out _) ? found : null;
        }

        private bool TryPickAt(Vector2 screenPoint, out Interactable interactable, out Vector3 point, out bool isGround)
        {
            interactable = null;
            point = Vector3.zero;
            isGround = false;

            Camera cam = EnsureCamera();
            if (cam == null) return false;

            Ray ray = cam.ScreenPointToRay(screenPoint);
            int count = Physics.RaycastNonAlloc(ray, clickHits, maxRaycastDistance, interactableLayers, QueryTriggerInteraction.Collide);
            if (count == 0) return false;

            // Insertion sort by distance (tiny N, no comparer allocation)
            for (int i = 1; i < count; i++)
            {
                RaycastHit key = clickHits[i];
                int j = i - 1;
                while (j >= 0 && clickHits[j].distance > key.distance)
                {
                    clickHits[j + 1] = clickHits[j];
                    j--;
                }
                clickHits[j + 1] = key;
            }

            Transform hero = player != null ? player.transform : null;
            for (int i = 0; i < count; i++)
            {
                Collider col = clickHits[i].collider;
                if (col == null) continue;
                if (hero != null && col.transform.IsChildOf(hero)) continue;
                if (CameraFollow.IsCutAway(col)) continue;
                if (col.GetComponent<ClickThrough>() != null) continue;

                Interactable found = col.GetComponentInParent<Interactable>();
                if (found != null && found.IsInteractable)
                {
                    interactable = found;
                    point = clickHits[i].point;
                    return true;
                }

                if (col.isTrigger) continue;

                point = clickHits[i].point;
                isGround = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Determines whether the mouse cursor is hovering over an interactive UI element
        /// (Buttons, Sliders, InputFields, Scrollbars, or active Dialogue/Shop modal windows).
        /// Non-interactive elements (such as full-screen transparent Canvas roots) are ignored if pass-through is enabled.
        /// </summary>
        private bool IsPointerOverInteractiveUI()
        {
            if (EventSystem.current == null) return false;

            if (!EventSystem.current.IsPointerOverGameObject())
            {
                return false;
            }

            if (!passThroughNonInteractiveUI)
            {
                if (debugLogging)
                {
                    Debug.Log("[PlayerInteractionRaycaster] Click blocked: Pointer is over UI GameObject (pass-through disabled).");
                }
                return true;
            }

            // Inspect UI elements under pointer via EventSystem raycast
            PointerEventData pointerData = new PointerEventData(EventSystem.current)
            {
                position = GameInput.GetMousePosition()
            };

            uiRaycastResults.Clear();
            EventSystem.current.RaycastAll(pointerData, uiRaycastResults);

            for (int i = 0; i < uiRaycastResults.Count; i++)
            {
                GameObject uiObj = uiRaycastResults[i].gameObject;
                if (uiObj == null) continue;

                // Interactive UI Controls
                if (uiObj.GetComponentInParent<Selectable>() != null ||
                    uiObj.GetComponentInParent<Button>() != null ||
                    uiObj.GetComponentInParent<Slider>() != null ||
                    uiObj.GetComponentInParent<TMP_InputField>() != null ||
                    uiObj.GetComponentInParent<ScrollRect>() != null)
                {
                    if (debugLogging)
                    {
                        Debug.Log($"[PlayerInteractionRaycaster] Click intercepted by interactive UI: '{uiObj.name}'.");
                    }
                    return true;
                }

                // Modal dialog or shop panels
                string lowerName = uiObj.name.ToLowerInvariant();
                if (lowerName.Contains("dialogue") || lowerName.Contains("shop") || lowerName.Contains("popup") || lowerName.Contains("modal"))
                {
                    if (debugLogging)
                    {
                        Debug.Log($"[PlayerInteractionRaycaster] Click intercepted by modal UI window: '{uiObj.name}'.");
                    }
                    return true;
                }
            }

            // Click hit only passive background images or transparent Canvas panels; allow 3D raycast
            return false;
        }

        #endregion
    }
}
