using System;
using System.Collections;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The ranger's own quest, The White Hart's Trail (2026-12-03): one controller per station. The hart's
    /// hoofprints show only near a ranger (the hero in control or a standing companion), checked every 0.2 s.
    /// Reading a fork (<see cref="HartForkMarker"/>) lights its true branch, or both as uncertain on a failed roll;
    /// a false branch ends in a poacher's snare (<see cref="HartSnare"/>). Once all three forks are read the
    /// cache rope can be shot (<see cref="HartCacheRope"/>). Built by UniqueQuestsWiring.Ranger.
    /// </summary>
    public class HartTrail : MonoBehaviour
    {
        /// <summary>Shown to a party without a ranger.</summary>
        public const string NotRangerMessage = "Leaves and mud, nothing more.\nOnly a ranger could read a trail here.";

        /// <summary>Shown when a snare trips.</summary>
        public const string SnareMessage = "A poacher's false trail.";

        /// <summary>Plain prints show within this distance of the ranger.</summary>
        public const float RevealRadius = 5f;

        /// <summary>Lit (read) prints show within this distance of the ranger.</summary>
        public const float LitRevealRadius = 14f;

        private const float CheckInterval = 0.2f;

        /// <summary>The hoofprints of one stretch of trail.</summary>
        [Serializable]
        public class PrintGroup
        {
            [Tooltip("Fork index (0-based), or -1 for the approach from the entrance.")]
            public int fork = -1;

            [Tooltip("0 = left branch, 1 = right branch (ignored for the approach).")]
            public int branch;

            [Tooltip("Every renderer of the prints in this stretch.")]
            public Renderer[] renderers = new Renderer[0];
        }

        [SerializeField] private int[] trueBranches = { HartTrailState.Left, HartTrailState.Right, HartTrailState.Left };
        [SerializeField] private PrintGroup[] groups = new PrintGroup[0];
        [SerializeField] private HartForkMarker[] markers = new HartForkMarker[0];
        [SerializeField] private Material plainMaterial;
        [SerializeField] private Material trueMaterial;
        [SerializeField] private Material uncertainMaterial;

        private HartTrailState state;
        private Vector3[][] positions;
        private bool[][] shown;
        private float nextCheck;

        /// <summary>The trail's logic, loaded from story flags on first use.</summary>
        public HartTrailState State
        {
            get
            {
                if (state == null)
                {
                    state = new HartTrailState(trueBranches);
                    state.LoadFromFlags();
                }
                return state;
            }
        }

        /// <summary>Wiring: the true branch per fork, the print stretches, the fork markers and the three tints.</summary>
        public void Configure(int[] trueBranch, PrintGroup[] printGroups, HartForkMarker[] forkMarkers, Material plain, Material lit, Material uncertain)
        {
            trueBranches = trueBranch ?? new int[HartTrailState.ForkCount];
            groups = printGroups ?? new PrintGroup[0];
            markers = forkMarkers ?? new HartForkMarker[0];
            plainMaterial = plain;
            trueMaterial = lit;
            uncertainMaterial = uncertain;
            state = null;
        }

        /// <summary>The print stretches (tests).</summary>
        public PrintGroup[] Groups => groups;

        private void Awake()
        {
            int count = groups != null ? groups.Length : 0;
            positions = new Vector3[count][];
            shown = new bool[count][];
            for (int g = 0; g < count; g++)
            {
                Renderer[] list = groups[g] != null && groups[g].renderers != null ? groups[g].renderers : new Renderer[0];
                positions[g] = new Vector3[list.Length];
                shown[g] = new bool[list.Length];
                for (int i = 0; i < list.Length; i++)
                {
                    if (list[i] == null) continue;
                    positions[g][i] = list[i].transform.position;
                    list[i].enabled = false;
                }
            }
            Refresh();
        }

        private void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckInterval;
            UpdateVisibility();
        }

        /// <summary>Shows the prints near a ranger and hides the rest. No allocations.</summary>
        private void UpdateVisibility()
        {
            if (positions == null) return;
            PlayerUnit ranger = ClassQuestActor.Find(Party.Leader, CharacterClassType.Ranger);
            bool any = ranger != null && ranger.gameObject.activeInHierarchy;
            Vector3 at = any ? ranger.transform.position : Vector3.zero;
            float plainSqr = RevealRadius * RevealRadius;
            float litSqr = LitRevealRadius * LitRevealRadius;

            for (int g = 0; g < positions.Length; g++)
            {
                PrintGroup group = groups[g];
                if (group == null || group.renderers == null) continue;
                bool lit = group.fork >= 0 && State.TintFor(group.fork, group.branch) != HartPrintTint.Plain;
                float limit = lit ? litSqr : plainSqr;
                Vector3[] points = positions[g];
                bool[] on = shown[g];
                for (int i = 0; i < points.Length; i++)
                {
                    Renderer r = group.renderers[i];
                    if (r == null) continue;
                    bool near = any && (points[i] - at).sqrMagnitude <= limit;
                    if (near == on[i]) continue;
                    on[i] = near;
                    r.enabled = near;
                }
            }
        }

        /// <summary>Re-tints every stretch and updates the fork markers after a reading changes.</summary>
        public void Refresh()
        {
            if (groups != null)
            {
                for (int g = 0; g < groups.Length; g++)
                {
                    PrintGroup group = groups[g];
                    if (group == null || group.renderers == null) continue;
                    Material mat = MaterialFor(group.fork < 0 ? HartPrintTint.Plain : State.TintFor(group.fork, group.branch));
                    if (mat == null) continue;
                    for (int i = 0; i < group.renderers.Length; i++)
                    {
                        if (group.renderers[i] != null) group.renderers[i].sharedMaterial = mat;
                    }
                }
            }
            if (markers != null)
            {
                for (int i = 0; i < markers.Length; i++)
                {
                    if (markers[i] != null) markers[i].RefreshPrompt();
                }
            }
            nextCheck = 0f;
        }

        private Material MaterialFor(HartPrintTint tint)
        {
            switch (tint)
            {
                case HartPrintTint.True: return trueMaterial != null ? trueMaterial : plainMaterial;
                case HartPrintTint.Uncertain: return uncertainMaterial != null ? uncertainMaterial : plainMaterial;
                default: return plainMaterial;
            }
        }

        /// <summary>Records a Survival roll at <paramref name="fork"/> and lights the prints.</summary>
        public bool ApplyRead(int fork, bool success)
        {
            if (!State.ApplyRoll(fork, success)) return false;
            State.SaveToFlags(fork);
            Refresh();
            return true;
        }

        /// <summary>
        /// The leader walked into the snare at the end of fork <paramref name="fork"/>'s false branch: a stumble,
        /// a toast, and the hero walks back to <paramref name="walkBackTo"/>. An uncertain fork becomes sure.
        /// </summary>
        public void TripSnare(int fork, PlayerUnit hero, Vector3 walkBackTo)
        {
            if (hero == null) return;
            LockpickMinigameUI.ShowToast(SnareMessage);
            SFXManager.Instance?.PlaySFX(SFXClipType.DamageTaken, hero.transform.position);
            if (Application.isPlaying) AbilityVfx.PlayCameraShake(0.25f, 0.08f);
            hero.TrySetAnimatorTrigger("TakeHit");
            if (State.LearnFromSnare(fork))
            {
                State.SaveToFlags(fork);
                Refresh();
            }
            if (Application.isPlaying) StartCoroutine(WalkBack(hero, walkBackTo));
        }

        private static IEnumerator WalkBack(PlayerUnit hero, Vector3 point)
        {
            PlayerExplorationMovement movement = hero != null ? hero.GetComponent<PlayerExplorationMovement>() : null;
            if (movement == null) yield break;
            movement.StopMoving();
            yield return new WaitForSeconds(0.5f);
            if (movement != null) movement.MoveTo(point, false);
        }
    }
}
