using UnityEngine;
using UnityEngine.AI;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Walks a companion after the party leader while exploring (Vili, 2026-11-29): a place in a small triangle
    /// behind the leader, re-planned four times a second along the runtime NavMesh. A companion that falls far
    /// behind, ends up on another floor or gets stuck appears next to the leader.
    /// </summary>
    [RequireComponent(typeof(PlayerExplorationMovement))]
    public class CompanionFollower : MonoBehaviour
    {
        /// <summary>Seconds between path updates (not every frame: WebGL budget).</summary>
        public const float RepathInterval = 0.25f;

        /// <summary>A companion farther than this (metres) from the leader appears next to them.</summary>
        public const float TeleportDistance = 15f;

        /// <summary>A companion this far behind jogs faster.</summary>
        public const float CatchUpDistance = 6f;

        /// <summary>How far behind the leader the companions walk.</summary>
        public const float BehindDistance = 1.8f;

        /// <summary>How far to the side of the leader's path each companion walks.</summary>
        public const float SideDistance = 1.1f;

        private const float SlotTolerance = 1.0f;
        private const float RetargetDistance = 0.75f;
        private const float StuckSeconds = 3f;
        private const float StuckProgress = 0.3f;
        /// <summary>A companion this much higher or lower than the leader is on another floor.</summary>
        public const float FloorDifference = 4f;

        [Tooltip("0 = left of the leader's path, 1 = right.")]
        [SerializeField] private int slotIndex;

        private PlayerExplorationMovement movement;
        private PlayerUnit self;
        private float nextRepathTime;
        private Vector3 lastTarget = new Vector3(float.MaxValue, 0f, 0f);
        private Vector3 stuckCheckPosition;
        private float stuckSince = -1f;
        private Vector3 lastLeaderForward = Vector3.forward;

        /// <summary>0 = left of the leader's path, 1 = right.</summary>
        public int SlotIndex
        {
            get => slotIndex;
            set => slotIndex = value;
        }

        private void Awake()
        {
            movement = GetComponent<PlayerExplorationMovement>();
            self = GetComponent<PlayerUnit>();
        }

        private void Update()
        {
            if (Time.time < nextRepathTime) return;
            nextRepathTime = Time.time + RepathInterval;
            Follow();
        }

        /// <summary>One follow step: walk to the slot, jog when far, appear beside the leader when lost.</summary>
        public void Follow()
        {
            PlayerUnit leader = Party.Leader;
            if (leader == null || leader == self || movement == null) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Exploration) return;
            // A downed companion lies where they fell until helped up (BG3); a dead one is gone
            if (self != null && (self.IsDowned || self.IsDead)) return;

            Vector3 leaderPos = leader.transform.position;
            Vector3 pos = transform.position;
            float flat = FlatDistance(pos, leaderPos);

            if (flat > TeleportDistance || Mathf.Abs(pos.y - leaderPos.y) > FloorDifference)
            {
                PlaceBeside(leader);
                return;
            }

            Vector3 slot = SlotPosition(leader);
            movement.SpeedMultiplier = flat > CatchUpDistance ? 1.35f : 1f;

            if (FlatDistance(pos, slot) <= SlotTolerance)
            {
                if (movement.HasDestination && FlatDistance(lastTarget, slot) > RetargetDistance) movement.StopMoving();
                stuckSince = -1f;
                return;
            }

            if (!movement.HasDestination || FlatDistance(lastTarget, slot) > RetargetDistance)
            {
                if (movement.MoveTo(slot, false)) lastTarget = slot;
            }

            // Stuck behind something while the leader walks on: catch up by appearing beside them
            if (flat > CatchUpDistance * 0.66f)
            {
                if (stuckSince < 0f || FlatDistance(pos, stuckCheckPosition) > StuckProgress)
                {
                    stuckSince = Time.time;
                    stuckCheckPosition = pos;
                }
                else if (Time.time - stuckSince > StuckSeconds)
                {
                    PlaceBeside(leader);
                }
            }
            else
            {
                stuckSince = -1f;
            }
        }

        /// <summary>This companion's place in the triangle behind <paramref name="leader"/>.</summary>
        public Vector3 SlotPosition(PlayerUnit leader)
        {
            Vector3 forward = leader.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.01f) lastLeaderForward = forward.normalized;
            Vector3 right = new Vector3(lastLeaderForward.z, 0f, -lastLeaderForward.x);
            float side = slotIndex % 2 == 0 ? -SideDistance : SideDistance;
            float behind = BehindDistance + (slotIndex / 2) * BehindDistance;
            return leader.transform.position - lastLeaderForward * behind + right * side;
        }

        /// <summary>Puts this companion on its slot next to the leader (on the NavMesh when one is near).</summary>
        public void PlaceBeside(PlayerUnit leader)
        {
            if (leader == null || movement == null) return;
            Vector3 slot = SlotPosition(leader);
            Vector3 spot = leader.transform.position;
            if (NavMesh.SamplePosition(slot, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - spot.y) < 1.5f)
            {
                spot = hit.position;
            }
            else
            {
                // No NavMesh here yet: stand just behind the leader, where the leader has room
                spot -= lastLeaderForward * 0.9f;
            }

            movement.TeleportTo(spot, leader.transform.rotation);
            lastTarget = new Vector3(float.MaxValue, 0f, 0f);
            stuckSince = -1f;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
