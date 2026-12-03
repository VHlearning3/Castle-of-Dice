using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Powderbeard's chart, pinned to a board by the bluff (2026-12-03). Only a pirate (the hero in control or
    /// one in the party) can make sense of it: it opens a parchment page with the gun's firing solution as a
    /// sailor's riddle (<see cref="PowderbeardCannon.BuildRiddle"/>) and sets <see cref="PowderbeardCannon.ChartReadFlag"/>,
    /// without which the cannon will not fire. It can be read again at any time.
    /// </summary>
    public class PowderbeardChart : Interactable
    {
        /// <summary>Shown when no pirate is in the party.</summary>
        public const string NotPirateMessage = "Nothing but stains and squiggles.\nOnly a sailor could read this chart.";

        /// <summary>Title of the parchment page.</summary>
        public const string Title = "Powderbeard's Chart";

        [Tooltip("The gun the chart lays (its solution fills the riddle).")]
        [SerializeField] private PowderbeardCannon cannon;

        public PowderbeardCannon Cannon { get => cannon; set => cannon = value; }

        protected override void Awake()
        {
            base.Awake();
            interactionRadius = Mathf.Max(interactionRadius, 2.6f);
            promptMessage = "Study the weathered chart";
        }

        private void Start()
        {
            if (Application.isPlaying && !StoryFlags.Has(PowderbeardCannon.ChartReadFlag))
                PickupBeacon.Attach(transform, PickupBeacon.NoteColor, () => !StoryFlags.Has(PowderbeardCannon.ChartReadFlag));
        }

        public override bool CanInteract(PlayerUnit player)
        {
            return !StoryPanelUI.IsOpen && base.CanInteract(player);
        }

        public override void Interact(PlayerUnit player)
        {
            PlayerUnit pirate = ClassQuestActor.Find(player, CharacterClassType.Pirate);
            if (pirate == null)
            {
                LockpickMinigameUI.ShowToast(NotPirateMessage);
                return;
            }
            ClassQuestActor.AnnounceIfCompanion(player, pirate, "squints at the chart");
            bool first = !StoryFlags.Has(PowderbeardCannon.ChartReadFlag);
            StoryFlags.Set(PowderbeardCannon.ChartReadFlag);
            if (first && cannon != null) cannon.AttachBeacon();
            SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, transform.position);
            StoryPanelUI.Show(Title, cannon != null ? cannon.BuildRiddle() : "The ink has run. Whatever it said is lost to the sea.");
        }
    }
}
