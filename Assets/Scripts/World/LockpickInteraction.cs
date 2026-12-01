using System;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Implements lockpicked chests, locked iron gates, and secret passageways.
    /// Only the Rogue can pick locks: it opens the lockpick timing minigame (LockpickMinigameUI),
    /// whose difficulty comes from the lock's DC. Other classes get a "Can't lockpick" popup.
    /// Upon success: grants gold, distributes loot to InventoryManager, and reveals secret doorways.
    /// Upon failure (too many slips): the lock stays shut and may spring a trap dealing damage.
    /// </summary>
    public class LockpickInteraction : Interactable
    {
        #region Serialized Fields

        [Header("Lockpick Difficulty")]
        [Tooltip("Lock difficulty (standard is DC 13). Higher DC = narrower gold zone and a faster pick in the minigame.")]
        [Range(1, 30)]
        [SerializeField] private int lockpickDC = 13;

        [Tooltip("Pins the Rogue must set to open the lock.")]
        [Range(1, 6)]
        [SerializeField] private int pinCount = LockpickMinigame.DefaultPinCount;

        [Tooltip("Missed presses allowed before the attempt fails (and the trap springs).")]
        [Range(1, 5)]
        [SerializeField] private int maxSlips = LockpickMinigame.DefaultMaxSlips;

        [Header("Loot & Rewards")]
        [Tooltip("Gold found inside the locked chest upon success.")]
        [Min(0)]
        [SerializeField] private int rewardGold = 35;

        [Tooltip("Optional item awarded upon unlocking (e.g., Reroll Rune, potion, upgrade).")]
        [SerializeField] private ItemSO rewardItem;

        [Header("Secret Passage / Door")]
        [Tooltip("Optional GameObject activated or opened upon success (e.g., hidden door revealed).")]
        [SerializeField] private GameObject hiddenPathObject;

        [Header("Chest Lid (optional)")]
        [Tooltip("Lid transform rotated open when the lock is picked (chests only).")]
        [SerializeField] private Transform chestLid;

        [Tooltip("Local Euler rotation for the lid when opened.")]
        [SerializeField] private Vector3 openLidRotation = new Vector3(-65f, 0f, 0f);

        [Header("Gate Models (optional)")]
        [Tooltip("Model shown while the lock holds (e.g., the closed gate with its lock). Hidden once picked.")]
        [SerializeField] private GameObject lockedModel;

        [Tooltip("Model shown once the lock is picked (e.g., the open archway). Hidden while locked.")]
        [SerializeField] private GameObject unlockedModel;

        [Tooltip("If true, this object's own colliders turn off when picked so the hero can walk through the gate.")]
        [SerializeField] private bool clearPassageOnUnlock;

        [Header("Trap Settings")]
        [Tooltip("If true, a failed check springs a trap.")]
        [SerializeField] private bool hasTrap = true;

        [Tooltip("Damage dealt to the player when a trap is triggered.")]
        [SerializeField] private int trapDamage = 4;

        [Header("State")]
        [Tooltip("Whether this lock is currently intact and locked.")]
        [SerializeField] private bool isLocked = true;

        #endregion

        #region Public Properties

        /// <summary>Lock Difficulty Class.</summary>
        public int LockpickDC => lockpickDC;

        /// <summary>Whether the chest or door remains locked.</summary>
        public bool IsLocked => isLocked;

        #endregion

        #region Events

        /// <summary>Popup shown when a non-Rogue tries to pick a lock.</summary>
        public const string CannotLockpickMessage = "Can't lockpick";

        /// <summary>Popup shown when the knight or the mage tries the Forest Path's secret gate.</summary>
        public const string CannotOpenSecretGateMessage = "The lock is far too fine for you.\nOnly a rogue's fingers could pick it.";

        /// <summary>Fired when a lockpicking minigame ends in success or failure (not when the Rogue steps away): (isSuccess).</summary>
        public static event Action<bool> OnLockpickAttempt;

        /// <summary>Fired when the lock is successfully opened.</summary>
        public event Action OnUnlocked;

        /// <summary>Fired when a trap is sprung upon failure.</summary>
        public event Action<int> OnTrapSprung;

        #endregion

        #region Unity Lifecycle

        private void Reset()
        {
            promptMessage = "Pick Lock";
            interactionRadius = 2.5f;
        }

        protected override void Awake()
        {
            base.Awake();
            ShowGateModel(isLocked);

            // Zone scenes reload on every visit: a picked lock stays open (and its loot stays taken)
            if (isLocked && GameManager.Instance != null && GameManager.Instance.IsRewardClaimed(GameManager.RewardKey(this)))
            {
                isLocked = false;
                promptMessage = "Opened";
                ApplyOpenedState();
                if (hiddenPathObject != null)
                {
                    hiddenPathObject.SetActive(true);
                }
            }

            // A locked chest glows like any other loot until it is picked
            if (chestLid != null || name.IndexOf("Chest", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                PickupBeacon.Attach(transform, PickupBeacon.TreasureColor, () => isLocked);
            }
        }

        /// <summary>
        /// Sets up a chest made in code (the tavern's Rogue chest). Call it while the object is still inactive, so
        /// Awake sees the final name and lid when it restores an already-picked chest.
        /// </summary>
        public void ConfigureChest(int dc, int gold, Transform lid, Vector3 openRotation, bool trap)
        {
            lockpickDC = Mathf.Clamp(dc, 1, 30);
            rewardGold = Mathf.Max(0, gold);
            chestLid = lid;
            openLidRotation = openRotation;
            hasTrap = trap;
            promptMessage = "Pick Lock";
            interactionRadius = 2.5f;
        }

        #endregion

        #region Interaction

        public override void Interact(PlayerUnit player)
        {
            if (!isLocked)
            {
                Debug.Log("[LockpickInteraction] The lock has already been opened.");
                return;
            }

            if (player == null)
            {
                Debug.LogWarning("[LockpickInteraction] Cannot pick lock without a PlayerUnit.");
                return;
            }

            // Tiirikointi is the Rogue's exploration passive. Only the Rogue opens locks, the Forest Path's
            // secret gate included (Vili, 2026-10-06); the knight and the mage have their own quests instead.
            // A Rogue travelling in the party steps forward even when she is not the one in control (playtest 2026-12-01).
            PlayerUnit picker = FindLockpicker(player);
            if (picker == null)
            {
                Debug.Log($"[LockpickInteraction] {player.UnitName} can't pick locks (Rogue only).");
                LockpickMinigameUI.ShowToast(hiddenPathObject != null ? CannotOpenSecretGateMessage : CannotLockpickMessage);
                return;
            }

            if (LockpickMinigameUI.IsOpen) return;

            if (!ReferenceEquals(picker, player))
            {
                LockpickMinigameUI.ShowToast(StepsForwardMessage(picker));
            }
            player = picker;

            LockpickMinigame minigame = new LockpickMinigame(lockpickDC, pinCount, maxSlips);
            Debug.Log($"[LockpickInteraction] {player.UnitName} starts picking '{name}' (DC {lockpickDC}, {pinCount} pins, {maxSlips} slips allowed).");
            string title = chestLid != null ? "Pick the Chest Lock" : "Pick the Lock";
            LockpickMinigameUI.Open(minigame, title, outcome => HandleMinigameFinished(player, outcome));
        }

        /// <summary>Only the Rogue (Sylvaine the Veiled) can pick locks.</summary>
        public static bool CanPickLocks(PlayerUnit player)
        {
            return player != null && player.CharacterClass != null && player.CharacterClass.ClassType == CharacterClassType.Rogue;
        }

        /// <summary>
        /// Who picks the lock for <paramref name="player"/>: the hero herself when she is the Rogue, otherwise a Rogue
        /// of the party who is on her feet, or null when there is none.
        /// </summary>
        public static PlayerUnit FindLockpicker(PlayerUnit player)
        {
            if (CanPickLocks(player)) return player;
            PlayerUnit rogue = Party.Find(CharacterClassType.Rogue);
            return rogue != null && rogue.IsAlive && !rogue.IsDowned && !rogue.IsDead ? rogue : null;
        }

        /// <summary>Whether <paramref name="player"/> or a standing Rogue of the party can pick locks.</summary>
        public static bool PartyCanPickLocks(PlayerUnit player) => FindLockpicker(player) != null;

        /// <summary>Toast when a Rogue of the party picks the lock for the hero in control.</summary>
        public static string StepsForwardMessage(PlayerUnit picker)
        {
            string name = picker != null && !string.IsNullOrEmpty(picker.UnitName) ? picker.UnitName : "The rogue";
            return $"{name} steps forward to pick the lock.";
        }

        private void HandleMinigameFinished(PlayerUnit player, LockpickOutcome outcome)
        {
            if (outcome == LockpickOutcome.Cancelled || !isLocked)
            {
                return;
            }

            bool success = outcome == LockpickOutcome.Unlocked;
            if (success)
            {
                HandleLockpickSuccess(player);
            }
            else if (player != null)
            {
                HandleLockpickFailure(player);
            }

            // Raised after the lock state changes so listeners see the opened lock
            OnLockpickAttempt?.Invoke(success);
        }

        private void HandleLockpickSuccess(PlayerUnit player)
        {
            isLocked = false;
            promptMessage = "Opened";
            GameManager.Instance?.MarkRewardClaimed(GameManager.RewardKey(this));
            PlayerProgressionManager.AwardSkillCheck("Lockpick:" + GameManager.RewardKey(this));
            ApplyOpenedState();

            Debug.Log($"[LockpickInteraction] SUCCESS! Lock picked. Gained {rewardGold} Gold.");

            // Distribute rewards
            InventoryManager inventory = InventoryManager.Instance;
            if (inventory != null)
            {
                if (rewardGold > 0)
                {
                    inventory.AddGold(rewardGold);
                }

                if (rewardItem != null)
                {
                    inventory.AddItem(rewardItem, 1);
                    Debug.Log($"[LockpickInteraction] Found {rewardItem.ItemName} in chest!");
                }
            }

            // Reveal secret passage
            if (hiddenPathObject != null)
            {
                hiddenPathObject.SetActive(true);
                Debug.Log("[LockpickInteraction] A secret passage has been revealed!");
            }

            OnUnlocked?.Invoke();
        }

        private void HandleLockpickFailure(PlayerUnit player)
        {
            Debug.Log("[LockpickInteraction] FAILURE! The lock remains shut.");

            if (hasTrap && trapDamage > 0)
            {
                Debug.Log($"[LockpickInteraction] TRAP TRIGGERED! Dart trap deals {trapDamage} damage to {player.UnitName}!");
                player.TakeDamage(trapDamage);
                OnTrapSprung?.Invoke(trapDamage);
            }
        }

        /// <summary>Swings the chest lid open, swaps the gate to its open model and clears the passage.</summary>
        private void ApplyOpenedState()
        {
            if (chestLid != null)
            {
                chestLid.localEulerAngles = openLidRotation;
            }

            ShowGateModel(false);

            if (clearPassageOnUnlock)
            {
                foreach (Collider col in GetComponents<Collider>())
                {
                    col.enabled = false;
                }
            }
        }

        private void ShowGateModel(bool locked)
        {
            if (lockedModel != null) lockedModel.SetActive(locked);
            if (unlockedModel != null) unlockedModel.SetActive(!locked);
        }

        #endregion
    }
}
