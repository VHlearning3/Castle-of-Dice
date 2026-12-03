using System.Collections;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The end of the White Hart's trail (2026-12-03): a cache chest hangs by a rope from the old tree. Once all
    /// three forks are read the ranger can shoot the rope (attack roll vs 13; a miss may be retried). A hit snaps
    /// the rope and the chest drops to the ground, where it opens like any quest chest. Flag
    /// <see cref="HartTrailState.CacheDroppedFlag"/>.
    /// </summary>
    public class HartCacheRope : Interactable
    {
        /// <summary>Attack roll target of the shot.</summary>
        public const int ShotDC = 13;

        /// <summary>Shown to a party without a ranger.</summary>
        public const string NotRangerMessage = "Something hangs high in the old tree, out of reach.\nOnly a ranger could make that shot.";

        private const float DropDuration = 0.45f;

        [SerializeField] private HartTrail trail;
        [SerializeField] private Transform chest;
        [SerializeField] private ChestRewardInteraction chestReward;
        [SerializeField] private Transform rope;
        [SerializeField] private Vector3 groundPosition;

        private bool resolving;
        private bool dropped;

        /// <summary>Whether the cache is on the ground.</summary>
        public bool IsDropped => dropped;

        /// <summary>Wiring: the trail, the hanging chest, its rope, and where the chest lands (world).</summary>
        public void Configure(HartTrail owner, Transform chestRoot, ChestRewardInteraction reward, Transform ropeTransform, Vector3 landing)
        {
            trail = owner;
            chest = chestRoot;
            chestReward = reward;
            rope = ropeTransform;
            groundPosition = landing;
            interactionRadius = 8f;
            promptMessage = "Shoot the cache rope (Attack vs " + ShotDC + ")";
            if (chestReward != null) chestReward.IsInteractable = false;
        }

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 8f);
            promptMessage = "Shoot the cache rope (Attack vs " + ShotDC + ")";
            if (StoryFlags.Has(HartTrailState.CacheDroppedFlag)) SetDropped();
            else if (chestReward != null) chestReward.IsInteractable = false;
        }

        public override bool CanInteract(PlayerUnit player)
        {
            return !dropped && base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            if (resolving || dropped || player == null) return;

            PlayerUnit ranger = ClassQuestActor.Find(player, CharacterClassType.Ranger);
            if (ranger == null)
            {
                LockpickMinigameUI.ShowToast(NotRangerMessage);
                SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                return;
            }
            if (trail == null || !trail.State.AllRead)
            {
                LockpickMinigameUI.ShowToast("Something hangs in the branches, but the trail isn't read yet.\nRead all three forks first.");
                return;
            }

            ClassQuestActor.AnnounceIfCompanion(player, ranger, "nocks an arrow");
            resolving = true;
            ClassQuestRoll.Attack(ranger, "Shoot the rope", ShotDC, AdvantageType.None, "UQ:Ranger:4", result =>
            {
                if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Shoot(ranger, result.isSuccess));
                else Resolve(result.isSuccess);
            });
        }

        /// <summary>Where the arrow flies: the middle of the rope.</summary>
        public Vector3 AimPoint => rope != null ? rope.position : transform.position + Vector3.up * 3.5f;

        private IEnumerator Shoot(PlayerUnit ranger, bool hit)
        {
            if (ranger != null)
            {
                Vector3 look = AimPoint - ranger.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) ranger.transform.rotation = Quaternion.LookRotation(look);
                ranger.TrySetAnimatorTrigger("Attack");
            }
            yield return new WaitForSeconds(0.25f);
            if (ranger != null) AbilityVfx.PlayRangedBolt(ranger, AimPoint, hit);
            yield return new WaitForSeconds(0.35f);
            Resolve(hit);
        }

        private void Resolve(bool hit)
        {
            if (!hit)
            {
                resolving = false;
                LockpickMinigameUI.ShowToast("The arrow grazes the rope.\nTry again.");
                return;
            }

            StoryFlags.Set(HartTrailState.CacheDroppedFlag);
            SFXManager.Instance?.PlaySFX(SFXClipType.SwordHit, AimPoint);
            if (rope != null) rope.gameObject.SetActive(false);
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Drop());
            else SetDropped();
        }

        private IEnumerator Drop()
        {
            dropped = true;
            isInteractable = false;
            Collider own = GetComponent<Collider>();
            if (own != null) own.enabled = false;

            if (chest != null)
            {
                Vector3 start = chest.position;
                for (float t = 0f; t < DropDuration; t += Time.deltaTime)
                {
                    float k = t / DropDuration;
                    chest.position = Vector3.LerpUnclamped(start, groundPosition, k * k);
                    yield return null;
                }
            }
            SFXManager.Instance?.PlaySFX(SFXClipType.DamageTaken, groundPosition);
            AbilityVfx.PlayCameraShake(0.2f, 0.1f);
            LockpickMinigameUI.ShowToast("The rope snaps and the cache crashes down!");
            SetDropped();
            resolving = false;
            PlayerUnit leader = Party.Leader;
            if (leader != null) RuntimeNavMesh.RefreshAsync(leader.transform);
        }

        private void SetDropped()
        {
            dropped = true;
            isInteractable = false;
            promptMessage = string.Empty;
            Collider own = GetComponent<Collider>();
            if (own != null) own.enabled = false;
            if (rope != null) rope.gameObject.SetActive(false);
            if (chest != null) chest.position = groundPosition;
            if (chestReward != null) chestReward.IsInteractable = true;
        }
    }
}
