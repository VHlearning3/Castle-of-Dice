using System.Collections;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// One boulder in front of the collapsed shaft (2026-12-03). The barbarian (in control or a standing companion)
    /// heaves it through the <see cref="RageMeterUI"/>: Athletics DC 12 / 13 / 14, advantage when let go in the green
    /// band, +1 Fury per earlier failure here. A success rolls the boulder aside. Part of <see cref="BoulderShaft"/>.
    /// </summary>
    public class BoulderHeave : Interactable
    {
        private const float RollDuration = 0.9f;

        [SerializeField] private BoulderShaft shaft;
        [SerializeField] private int boulder = 1;
        [Tooltip("The rock that rolls (this object's parent anchor); this object only holds the click box.")]
        [SerializeField] private Transform body;
        [SerializeField] private Vector3 sidePosition;
        [SerializeField] private float rollRadius = 0.9f;

        private bool resolving;
        private bool moved;

        /// <summary>Which boulder (1..3).</summary>
        public int Boulder => boulder;

        /// <summary>Where the boulder ends up (world).</summary>
        public Vector3 SidePosition => sidePosition;

        /// <summary>Whether it has been heaved aside.</summary>
        public bool IsMoved => moved;

        /// <summary>The transform that rolls aside (the boulder anchor), or this one.</summary>
        public Transform Body => body != null ? body : transform;

        /// <summary>
        /// Wiring: the shaft, the boulder number (1..3), the rock that rolls (null = this object), where it rolls
        /// to (world) and its rough radius.
        /// </summary>
        public void Configure(BoulderShaft owner, int index, Transform rock, Vector3 side, float radius)
        {
            shaft = owner;
            boulder = Mathf.Clamp(index, 1, RageMeterMath.BoulderCount);
            body = rock;
            sidePosition = side;
            rollRadius = Mathf.Max(0.3f, radius);
            interactionRadius = 3f;
            promptMessage = Prompt;
        }

        private string Prompt => "Heave the boulder (Athletics DC " + RageMeterMath.DC(boulder) + ")";

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 3f);
            promptMessage = Prompt;
            if (StoryFlags.Has(BoulderShaftState.MovedFlag(boulder)) || StoryFlags.Has(BoulderShaftState.ClearedFlag)) SetMoved();
        }

        public override bool CanInteract(PlayerUnit player)
        {
            return !moved && base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            if (resolving || moved || player == null || shaft == null || RageMeterUI.IsOpen) return;

            PlayerUnit barbarian = ClassQuestActor.Find(player, CharacterClassType.Barbarian);
            if (barbarian == null)
            {
                LockpickMinigameUI.ShowToast(BoulderShaft.NotBarbarianMessage);
                SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                return;
            }
            if (!shaft.State.CanHeave(boulder))
            {
                LockpickMinigameUI.ShowToast("The front boulders pin this one.\nMove them first.");
                return;
            }

            ClassQuestActor.AnnounceIfCompanion(player, barbarian, "steps up to the boulder");
            int fury = shaft.State.FuryBonus(boulder);
            resolving = true;
            RageMeterUI.Open(boulder, barbarian.UnitName, fury, (heaved, inBand) =>
            {
                if (!heaved)
                {
                    resolving = false;
                    return;
                }
                if (inBand) LockpickMinigameUI.ShowToast("Perfect timing! (Advantage)");
                AdvantageType advantage = inBand ? AdvantageType.Advantage : AdvantageType.None;
                ClassQuestRoll.Skill(barbarian, HeroSkill.Athletics, RageMeterMath.DC(boulder), advantage, "UQ:Barbarian:" + boulder,
                    result => Resolve(barbarian, result.isSuccess), fury);
            });
        }

        private void Resolve(PlayerUnit barbarian, bool success)
        {
            if (shaft == null)
            {
                resolving = false;
                return;
            }
            if (!success)
            {
                resolving = false;
                int fury = shaft.State.RecordFailure(boulder);
                SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                LockpickMinigameUI.ShowToast("The boulder rocks, then settles back.\nFury " + ClassQuestRoll.Signed(fury) + " on the next heave.");
                return;
            }

            if (barbarian != null)
            {
                Vector3 look = Body.position - barbarian.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) barbarian.transform.rotation = Quaternion.LookRotation(look);
                barbarian.TrySetAnimatorTrigger("Attack");
            }
            SFXManager.Instance?.PlaySFX(SFXClipType.SwordHit, transform.position);
            if (Application.isPlaying) AbilityVfx.PlayCameraShake(0.4f, 0.2f);
            LockpickMinigameUI.ShowToast("With a roar, the boulder rolls aside!");
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(RollAside());
            else
            {
                SetMoved();
                shaft.MarkMoved(boulder);
            }
        }

        private IEnumerator RollAside()
        {
            moved = true;
            isInteractable = false;
            promptMessage = string.Empty;

            Transform rock = Body;
            Vector3 start = rock.position;
            Vector3 end = sidePosition;
            Vector3 path = end - start;
            path.y = 0f;
            Vector3 axis = path.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, path.normalized) : Vector3.right;
            float degrees = path.magnitude / rollRadius * Mathf.Rad2Deg;
            Quaternion startRot = rock.rotation;

            for (float t = 0f; t < RollDuration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / RollDuration);
                rock.position = Vector3.Lerp(start, end, k);
                rock.rotation = Quaternion.AngleAxis(degrees * k, axis) * startRot;
                yield return null;
            }
            rock.position = end;
            rock.rotation = Quaternion.AngleAxis(degrees, axis) * startRot;
            resolving = false;
            shaft.MarkMoved(boulder);
        }

        private void SetMoved()
        {
            moved = true;
            isInteractable = false;
            promptMessage = string.Empty;
            Body.position = sidePosition;
        }
    }
}
