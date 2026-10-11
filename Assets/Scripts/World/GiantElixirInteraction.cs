using System;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Audio;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Interactive Legendary Giant's Elixir situated in the Hidden Treasure Tower (Zone 6).
    /// Upon interaction, grants the hero a permanent +15 Max HP increase (Vili 2026-10-08, was +30) and fully heals the hero.
    /// Updates PlayerDataSO and SaveSystem so the enhancement persists across all scenes and sessions.
    /// </summary>
    [SelectionBase]
    public class GiantElixirInteraction : Interactable
    {
        #region Serialized Fields

        [Header("Elixir Properties")]
        [Tooltip("Permanent maximum health granted upon consuming this elixir.")]
        [SerializeField] private int maxHPBonus = ElixirMaxHPBonus;

        [Tooltip("Whether this elixir has already been consumed.")]
        [SerializeField] private bool isConsumed = false;

        [Header("Visual & Audio Feedback")]
        [Tooltip("Optional 3D visual object of the elixir bottle disabled once consumed.")]
        [SerializeField] private GameObject visualBottle;

        [Tooltip("Audio clip played upon consuming the elixir.")]
        [SerializeField] private AudioClip drinkSound;

        #endregion

        #region Public Properties

        /// <summary>Max HP the elixir grants. The Tower scene still stores 30, so Awake applies this.</summary>
        public const int ElixirMaxHPBonus = 15;

        /// <summary>The prompt over a full vial.</summary>
        public const string DrinkPrompt = "Drink Giant's Elixir (+15 Max HP Permanently)";

        /// <summary>Story flag set once the hero has drunk the elixir (the Tower's north wall listens after that).</summary>
        public const string DrunkFlag = "GiantElixirDrunk";

        /// <summary>The vial model and its light, children of the pedestal in the Tower scene.</summary>
        public const string VialName = "Elixir_Vial";
        public const string GlowName = "ElixirGlow";

        public int MaxHPBonus => maxHPBonus;
        public bool IsConsumed => isConsumed;
        public GameObject VisualBottle => visualBottle;

        /// <summary>Whether the hero has drunk the elixir in this adventure.</summary>
        public static bool IsDrunk => StoryFlags.Has(DrunkFlag);

        #endregion

        #region Events

        /// <summary>Fired when the player drinks the Giant Elixir: (elixir, player, bonusGranted).</summary>
        public static event Action<GiantElixirInteraction, PlayerUnit, int> OnGiantElixirConsumed;

        #endregion

        #region Unity Lifecycle

        private void Reset()
        {
            promptMessage = DrinkPrompt;
            interactionRadius = 2.5f;
        }

        protected override void Awake()
        {
            base.Awake();
            maxHPBonus = ElixirMaxHPBonus;
            if (!isConsumed) promptMessage = DrinkPrompt;
            ResolveVisuals();

            // Zone scenes reload on every visit: once drunk, the elixir stays gone
            if (!isConsumed && GameManager.Instance != null && GameManager.Instance.IsRewardClaimed(GameManager.RewardKey(this)))
            {
                isConsumed = true;
                promptMessage = "Empty Vial";
                StoryFlags.Set(DrunkFlag); // saves from before the flag
            }
            if (isConsumed)
            {
                HideVial();
                isInteractable = false; // an empty pedestal no longer catches clicks meant for the ring beside it
            }

            PickupBeacon.Attach(transform, PickupBeacon.TreasureColor, () => !isConsumed);
        }

        private GameObject glow;

        /// <summary>
        /// The Tower scene never had the vial wired to <see cref="visualBottle"/>, so drinking left it standing
        /// (Vili 2026-10-12). The vial and its glow are found under the pedestal by name.
        /// </summary>
        private void ResolveVisuals()
        {
            if (visualBottle == null)
            {
                Transform vial = transform.Find(VialName);
                if (vial != null) visualBottle = vial.gameObject;
            }
            if (glow == null)
            {
                Transform light = transform.Find(GlowName);
                if (light != null) glow = light.gameObject;
            }
        }

        private void HideVial()
        {
            ResolveVisuals();
            if (visualBottle != null) visualBottle.SetActive(false);
            if (glow != null) glow.SetActive(false);
        }

        #endregion

        #region Interactable Overrides

        public override void Interact(PlayerUnit player)
        {
            if (isConsumed)
            {
                Debug.Log("[GiantElixirInteraction] The vial is empty; its titan essence has already been consumed.");
                return;
            }

            if (player == null)
            {
                player = FindAnyObjectByType<PlayerUnit>();
            }

            if (player == null)
            {
                Debug.LogWarning("[GiantElixirInteraction] Cannot consume elixir without a PlayerUnit.");
                return;
            }

            ConsumeElixir(player);
        }

        #endregion

        #region Consumption Logic

        public void ConsumeElixir(PlayerUnit player)
        {
            if (isConsumed || player == null) return;

            isConsumed = true;
            promptMessage = "Empty Vial";
            isInteractable = false;
            GameManager.Instance?.MarkRewardClaimed(GameManager.RewardKey(this));

            // 1. Permanently increase PlayerUnit Max HP and heal fully.
            // ApplyHeroResilience already records the new Max HP bonus in the session PlayerDataSO;
            // adding it there a second time doubled the elixir to +60 on the next zone load.
            player.ApplyHeroResilience(maxHPBonus);
            StoryFlags.Set(DrunkFlag);

            // 3. Audio & Visuals
            HideVial();

            if (drinkSound != null)
            {
                if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(drinkSound, transform.position);
            }
            else if (SFXManager.Instance != null)
            {
                SFXManager.Instance.PlaySFX(SFXClipType.PotionDrink, transform.position);
            }

            OnGiantElixirConsumed?.Invoke(this, player, maxHPBonus);
            Debug.Log($"<color=#38bdf8><b>[GiantElixirInteraction] TITAN VIGOR! {player.UnitName} consumed the Legendary Giant's Elixir (+{maxHPBonus} Max HP permanently). New Max HP: {player.MaxHP}.</b></color>");
        }

        #endregion
    }
}
