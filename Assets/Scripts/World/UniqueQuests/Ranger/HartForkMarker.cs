using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// A fork of the White Hart's trail (2026-12-03): an old stump where the prints split. The ranger reads it
    /// with Survival DC 12 (forks in order); a success lights the true branch, a failure lights both branches
    /// as uncertain. Part of <see cref="HartTrail"/>.
    /// </summary>
    public class HartForkMarker : Interactable
    {
        /// <summary>Survival DC of every fork.</summary>
        public const int ReadDC = 12;

        [SerializeField] private HartTrail trail;
        [SerializeField] private int fork;

        private bool resolving;

        /// <summary>Fork index (0-based).</summary>
        public int Fork => fork;

        /// <summary>Wiring: the trail and which fork this is (0-based).</summary>
        public void Configure(HartTrail owner, int index)
        {
            trail = owner;
            fork = index;
            interactionRadius = 2.6f;
            RefreshPrompt();
        }

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 2.6f);
        }

        private void Start()
        {
            RefreshPrompt();
            PickupBeacon.Attach(transform, PickupBeacon.NoteColor, () => trail != null && !trail.State.IsRead(fork), 0.5f);
        }

        /// <summary>Updates the prompt to the fork's reading.</summary>
        public void RefreshPrompt()
        {
            HartForkReading reading = trail != null ? trail.State.Reading(fork) : HartForkReading.Unread;
            promptMessage = reading == HartForkReading.Unread
                ? "Read the tracks (Survival DC " + ReadDC + ")"
                : reading == HartForkReading.Uncertain ? "Muddled tracks" : "The hart's trail";
        }

        public override void Interact(PlayerUnit player)
        {
            if (resolving || player == null || trail == null) return;

            PlayerUnit ranger = ClassQuestActor.Find(player, CharacterClassType.Ranger);
            if (ranger == null)
            {
                LockpickMinigameUI.ShowToast(HartTrail.NotRangerMessage);
                SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                return;
            }

            HartTrailState state = trail.State;
            switch (state.Reading(fork))
            {
                case HartForkReading.Sure:
                    LockpickMinigameUI.ShowToast(state.TrueBranch(fork) == HartTrailState.Left
                        ? "The hart went left here."
                        : "The hart went right here.");
                    return;
                case HartForkReading.Uncertain:
                    LockpickMinigameUI.ShowToast("The prints run both ways.\nWalk them to learn which is true.");
                    return;
            }

            if (!state.CanRead(fork))
            {
                LockpickMinigameUI.ShowToast("The trail starts further back.\nRead the earlier fork first.");
                return;
            }

            ClassQuestActor.AnnounceIfCompanion(player, ranger, "kneels by the tracks");
            resolving = true;
            int index = fork;
            ClassQuestRoll.Skill(ranger, HeroSkill.Survival, ReadDC, AdvantageType.None, "UQ:Ranger:" + (index + 1), result =>
            {
                resolving = false;
                if (trail == null || !trail.ApplyRead(index, result.isSuccess)) return;
                if (result.isSuccess)
                {
                    SFXManager.Instance?.PlaySFX(SFXClipType.CriticalSuccess, transform.position);
                    LockpickMinigameUI.ShowToast(trail.State.TrueBranch(index) == HartTrailState.Left
                        ? "A clean print, bent hard to the left.\nThe hart went left."
                        : "A clean print, bent hard to the right.\nThe hart went right.");
                }
                else
                {
                    SFXManager.Instance?.PlaySFX(SFXClipType.CriticalFailure, transform.position);
                    LockpickMinigameUI.ShowToast("The prints run both ways.\nYou can't tell which is true.");
                }
            });
        }
    }
}
