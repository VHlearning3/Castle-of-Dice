using System;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Interactive world object (door, hatch, portal, or ladder) that teleports the player
    /// to a specified destination target. Supports both click-to-interact and walk-into-trigger modes.
    /// </summary>
    public class DoorTeleporter : Interactable
    {
        #region Serialized Fields

        [Header("Teleport Target")]
        [Tooltip("Transform representing the landing destination for the player.")]
        [SerializeField] private Transform destination;

        [Tooltip("Fallback world-space landing coordinates if destination Transform is unassigned.")]
        [SerializeField] private Vector3 fallbackDestination = Vector3.zero;

        [Header("Zone Synchronization")]
        [Tooltip("Optional target zone identifier (Village, Courtyard, Library, CrownHall, Forest, CastleHall, Tower, Cellar).")]
        [SerializeField] private string destinationZone = string.Empty;

        [Header("Async Scene Transition (Optional)")]
        [Tooltip("If set, transitioning through this door loads a new Unity scene asynchronously via SceneLoader.")]
        [SerializeField] private string targetSceneName = string.Empty;

        [Tooltip("Optional spawn point or landing object name in the destination scene.")]
        [SerializeField] private string targetSpawnPointName = string.Empty;

        [Header("Trigger Behavior")]
        [Tooltip("If true, entering the trigger volume automatically teleports the player without requiring a click.")]
        [SerializeField] private bool triggerOnWalk = false;

        [Tooltip("Cooldown period in seconds between teleports to prevent ping-ponging between connected doors.")]
        [SerializeField] private float teleportCooldown = 1.0f;

        [Header("Feedback")]
        [Tooltip("Audio clip played upon teleportation.")]
        [SerializeField] private AudioClip teleportSound;

        [Header("Story Lock (Optional)")]
        [Tooltip("Story flag the door needs before it opens (A Rose for Vargrave: the Skull Gate, the Undercroft stairs).")]
        [SerializeField] private string requiredStoryFlag = string.Empty;

        [Tooltip("Shown while the required story flag is missing.")]
        [SerializeField] private string lockedMessage = string.Empty;

        [Header("Guards (Optional)")]
        [Tooltip("A fight whose foes stand in front of this door: it stays shut until that room is cleared.")]
        [SerializeField] private DungeonRoomController guardRoom;

        #endregion

        #region Private State

        /// <summary>Shown when the hero tries the Throne Room door before its guards in the Castle Hall are beaten.</summary>
        public const string SealedThroneRoomMessage = "The Throne Room door is barred.\nDefeat the skeleton guards in the Great Hall first.";

        /// <summary>Shown when the knight or the mage tries the Library's secret side door to the Hidden Trail.</summary>
        public const string HiddenTrailLockedMessage = "The secret door is locked fast.\nOnly a rogue could slip through here.";

        /// <summary>Shown when the hero tries a door whose guards still stand (the Castle Hall's Throne Room door).</summary>
        public const string GuardedDoorMessage = "Skeleton guards bar the way.\nDefeat them before you open this door.";

        private static float s_lastGlobalTeleportTime = -10f;

        #endregion

        #region Public Properties

        /// <summary>The fight guarding this door, or null; the door opens once that room is cleared.</summary>
        public DungeonRoomController GuardRoom
        {
            get => guardRoom;
            set => guardRoom = value;
        }

        /// <summary>Story flag this door needs before it opens (empty: none).</summary>
        public string RequiredStoryFlag
        {
            get => requiredStoryFlag;
            set => requiredStoryFlag = value;
        }

        /// <summary>Message shown while <see cref="RequiredStoryFlag"/> is missing.</summary>
        public string LockedMessage
        {
            get => lockedMessage;
            set => lockedMessage = value;
        }

        /// <summary>
        /// What the door says while it waits for its story flag: a hint that follows the story (A Rose for Vargrave points at
        /// the place that opens it), else the door's own message.
        /// </summary>
        public string LockedText
        {
            get
            {
                string hint = CastleOfTheD20.Economy.VargraveQuest.LockedHint(requiredStoryFlag);
                if (!string.IsNullOrEmpty(hint)) return hint;
                return string.IsNullOrEmpty(lockedMessage) ? "The way is shut." : lockedMessage;
            }
        }

        /// <summary>Whether the door waits for a story flag the save does not have yet.</summary>
        public bool IsStoryLocked => !string.IsNullOrEmpty(requiredStoryFlag) && !StoryFlags.Has(requiredStoryFlag);

        /// <summary>What a zone door says while a party member lies downed.</summary>
        public static string DownedAllyMessage(PlayerUnit downed)
        {
            return (downed != null ? downed.UnitName : "An ally") + " is down. Help them up first.";
        }

        /// <summary>Whether guards still stand in front of this door.</summary>
        public bool IsGuarded => guardRoom != null && !guardRoom.IsCleared;

        /// <summary>Target landing destination transform.</summary>
        public Transform Destination
        {
            get => destination;
            set => destination = value;
        }

        /// <summary>Target landing world coordinates.</summary>
        public Vector3 TargetSpawnPosition
        {
            get => fallbackDestination;
            set => fallbackDestination = value;
        }

        /// <summary>Optional target zone identifier (Village, Courtyard, Library, CrownHall, Forest, CastleHall, Tower, Cellar).</summary>
        public string DestinationZone
        {
            get => destinationZone;
            set => destinationZone = value;
        }

        /// <summary>Target scene name for cross-scene async transitions.</summary>
        public string TargetSceneName
        {
            get => targetSceneName;
            set => targetSceneName = value;
        }

        /// <summary>Target spawn point name in destination scene.</summary>
        public string TargetSpawnPointName
        {
            get => targetSpawnPointName;
            set => targetSpawnPointName = value;
        }

        /// <summary>Whether walking into the trigger automatically teleports the player.</summary>
        public bool TriggerOnWalk
        {
            get => triggerOnWalk;
            set => triggerOnWalk = value;
        }

        /// <summary>Cooldown duration between teleports.</summary>
        public float TeleportCooldown
        {
            get => teleportCooldown;
            set => teleportCooldown = value;
        }

        /// <summary>
        /// Configures destination and prompt parameters programmatically.
        /// </summary>
        public void InitializeTeleporter(Transform destTarget, string prompt, float radius = 3.5f, bool walkTrigger = false)
        {
            destination = destTarget;
            promptMessage = prompt;
            interactionRadius = radius;
            triggerOnWalk = walkTrigger;
        }

        /// <summary>
        /// Configures cross-scene teleporter programmatically.
        /// </summary>
        public void InitializeSceneTeleporter(string sceneName, string spawnName, string destZone, string prompt, float radius = 3.5f, bool walkTrigger = false)
        {
            targetSceneName = sceneName;
            targetSpawnPointName = spawnName;
            destinationZone = destZone;
            promptMessage = prompt;
            interactionRadius = radius;
            triggerOnWalk = walkTrigger;
        }

        #endregion

        #region Unity Lifecycle

        private void Start()
        {
            // Exits to another zone get a destination sign and burning braziers on their arch
            if (!string.IsNullOrEmpty(targetSceneName))
            {
                ZoneExitSign.Attach(this);
            }

            // The Library's side door stays shut for heroes who may not use it
            if (IsRogueOnlyDestination(targetSceneName) && !CanPartyUseDoor(targetSceneName, Party.Leader))
            {
                Transform frame = transform.parent;
                for (int i = 0; frame != null && i < frame.childCount; i++)
                {
                    SwingDoor swing = frame.GetChild(i).GetComponent<SwingDoor>();
                    if (swing != null) swing.AutoOpen = false;
                }
            }
        }

        /// <summary>
        /// The Hidden Trail is the Rogue's secret way (Zone 2.5): doors into it open only for her, so the knight
        /// and the mage cannot reach the Forest Path's locked gate from the Library side (Vili, 2026-10-07).
        /// </summary>
        public static bool IsRogueOnlyDestination(string sceneName)
        {
            return SecretForestPath.IsScene(sceneName);
        }

        /// <summary>Whether this hero may go through a door to <paramref name="sceneName"/>.</summary>
        public static bool CanUseDoor(string sceneName, PlayerUnit hero)
        {
            return !IsRogueOnlyDestination(sceneName) || LockpickInteraction.CanPickLocks(hero);
        }

        /// <summary>
        /// Like <see cref="CanUseDoor"/>, but a Rogue travelling in the party opens the way for whoever is in control
        /// (playtest 2026-12-01: Sylvaine in the party could not open her own trail).
        /// </summary>
        public static bool CanPartyUseDoor(string sceneName, PlayerUnit hero)
        {
            return !IsRogueOnlyDestination(sceneName) || LockpickInteraction.PartyCanPickLocks(hero);
        }

        #endregion

        #region Interactable Overrides

        /// <summary>
        /// Initiates teleportation when clicked by the player via raycast interaction.
        /// </summary>
        public override void Interact(PlayerUnit player)
        {
            if (player == null) return;
            PerformTeleport(player.gameObject);
        }

        #endregion

        #region Trigger Collision

        /// <summary>
        /// Automatically teleports the player when stepping into the door trigger volume.
        /// </summary>
        private void OnTriggerEnter(Collider other)
        {
            if (!triggerOnWalk || !isInteractable) return;
            if (Time.timeSinceLevelLoad < 0.6f) return;

            PlayerUnit player = other.GetComponent<PlayerUnit>() ?? other.GetComponentInParent<PlayerUnit>();
            if (player == null && other.CompareTag("Player"))
            {
                player = Party.Leader;
            }

            // Only the leader walks through doors; the companions follow (party, 2026-11-29)
            if (player != null && player.IsCompanion) return;

            if (player != null)
            {
                PerformTeleport(player.gameObject);
            }
        }

        #endregion

        #region Teleportation Execution

        /// <summary>
        /// Safely relocates the player GameObject to the target destination.
        /// Temporarily disables CharacterController to ensure atomic physics transform updates.
        /// </summary>
        public void PerformTeleport(GameObject playerObj)
        {
            if (playerObj == null) return;

            // A guarded door says why it stays shut while its guards stand (they never come back once beaten)
            if (IsGuarded)
            {
                CastleOfTheD20.UI.LockpickMinigameUI.ShowToast(GuardedDoorMessage);
                return;
            }

            // A door the story has not opened yet says why (A Rose for Vargrave)
            if (IsStoryLocked)
            {
                CastleOfTheD20.UI.LockpickMinigameUI.ShowToast(LockedText);
                return;
            }

            // The Throne Room stays shut until its door guards have fallen (the wing bosses are optional)
            if (!string.IsNullOrEmpty(DestinationZone) && GameManager.Instance != null
                && Enum.TryParse<GameLocation>(DestinationZone, true, out GameLocation sealedCheck)
                && !GameManager.Instance.CanEnterLocation(sealedCheck))
            {
                CastleOfTheD20.UI.LockpickMinigameUI.ShowToast(SealedThroneRoomMessage);
                return;
            }

            // Prevent teleportation during initial level load
            if (Time.timeSinceLevelLoad < 0.6f)
            {
                return;
            }

            // BG3 (2026-11-30): nobody is left lying behind; a downed ally is helped up first
            if (!string.IsNullOrEmpty(targetSceneName))
            {
                PlayerUnit downed = Party.FirstDowned();
                if (downed != null)
                {
                    CastleOfTheD20.UI.LockpickMinigameUI.ShowToast(DownedAllyMessage(downed));
                    return;
                }
            }

            // Only the Rogue may take the secret door onto the Hidden Trail
            if (IsRogueOnlyDestination(targetSceneName))
            {
                PlayerUnit hero = playerObj.GetComponent<PlayerUnit>() ?? playerObj.GetComponentInParent<PlayerUnit>();
                if (!CanPartyUseDoor(targetSceneName, hero))
                {
                    CastleOfTheD20.UI.LockpickMinigameUI.ShowToast(HiddenTrailLockedMessage);
                    return;
                }
            }

            // Prevent rapid ping-pong transitions between linked doors
            if (Time.time < s_lastGlobalTeleportTime + teleportCooldown)
            {
                return;
            }
            s_lastGlobalTeleportTime = Time.time;

            // Optional audio playback
            if (teleportSound != null)
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(teleportSound, playerObj.transform.position);
            }

            // 1. Cross-Scene Async Transition
            if (!string.IsNullOrEmpty(targetSceneName))
            {
                if (!string.IsNullOrEmpty(DestinationZone) && GameManager.Instance != null)
                {
                    if (Enum.TryParse<GameLocation>(DestinationZone, true, out GameLocation loc))
                    {
                        GameManager.Instance.SetLocation(loc);
                    }
                }

                Debug.Log($"[DoorTeleporter] '{name}' initiating async load of scene '{targetSceneName}' (target spawn: '{targetSpawnPointName}').");

                if (SceneLoader.Instance != null)
                {
                    SceneLoader.Instance.LoadScene(targetSceneName, targetSpawnPointName);
                }
                else
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(targetSceneName);
                }
                return;
            }

            // 2. Intra-Scene Transform Teleport
            Vector3 targetPosition = destination != null ? destination.position : fallbackDestination;
            Quaternion targetRotation = destination != null ? destination.rotation : playerObj.transform.rotation;

            // CharacterController in Unity overrides transform.position unless temporarily disabled
            CharacterController cc = playerObj.GetComponent<CharacterController>();
            bool ccWasEnabled = cc != null && cc.enabled;

            if (ccWasEnabled)
            {
                cc.enabled = false;
            }

            try
            {
                playerObj.transform.position = targetPosition;
                playerObj.transform.rotation = targetRotation;
                Physics.SyncTransforms();

                if (!string.IsNullOrEmpty(DestinationZone) && GameManager.Instance != null)
                {
                    if (Enum.TryParse<GameLocation>(DestinationZone, true, out GameLocation loc))
                    {
                        GameManager.Instance.SetLocation(loc);
                    }
                }

                Debug.Log($"[DoorTeleporter] '{name}' teleported player to {targetPosition}.");
            }
            finally
            {
                if (ccWasEnabled)
                {
                    cc.enabled = true;
                }
            }

            // Optional audio playback
            if (teleportSound != null)
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(teleportSound, targetPosition);
            }
        }

        #endregion
    }
}
