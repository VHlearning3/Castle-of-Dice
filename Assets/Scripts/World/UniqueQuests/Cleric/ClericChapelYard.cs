using System.Collections;
using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The cleric's chapel yard (2026-12-03): once all four graves rest (<see cref="ClericRites.AllLaid"/>), the crypt
    /// slab grinds aside and the reward chest rises out of the crypt. The open state is <see cref="ClericRites.BlessedFlag"/>.
    /// </summary>
    public class ClericChapelYard : MonoBehaviour
    {
        [Tooltip("The stone slab over the crypt.")]
        [SerializeField] private Transform cryptSlab;

        [Tooltip("World offset the slab slides by when the crypt opens.")]
        [SerializeField] private Vector3 slabOpenOffset = new Vector3(1.8f, 0f, 0f);

        [Tooltip("The quest chest (hidden until it rises).")]
        [SerializeField] private GameObject chest;

        [Tooltip("How far below its spot the chest starts its rise.")]
        [SerializeField] private float chestRiseDepth = 1.1f;

        private Vector3 slabHome;
        private Vector3 chestHome;
        private bool opened;

        public Transform CryptSlab
        {
            get => cryptSlab;
            set => cryptSlab = value;
        }

        public Vector3 SlabOpenOffset
        {
            get => slabOpenOffset;
            set => slabOpenOffset = value;
        }

        public GameObject Chest
        {
            get => chest;
            set => chest = value;
        }

        /// <summary>Whether the crypt is open.</summary>
        public bool IsOpen => opened;

        private void Awake()
        {
            if (cryptSlab != null) slabHome = cryptSlab.position;
            if (chest != null) chestHome = chest.transform.position;

            if (StoryFlags.Has(ClericRites.BlessedFlag)) SetOpen();
            else if (chest != null) chest.SetActive(false);
        }

        /// <summary>Called by a grave when it is laid; opens the crypt once all four rest.</summary>
        public void NotifyGraveLaid()
        {
            if (opened || !ClericRites.AllLaid()) return;
            StoryFlags.Set(ClericRites.BlessedFlag);
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Open());
            else SetOpen();
        }

        private IEnumerator Open()
        {
            opened = true;

            // Let the spirit's last line finish first
            while (DialogueController.IsAnyDialogueOpen) yield return null;

            LockpickMinigameUI.ShowToast("All four spirits rest.\nThe crypt slab grinds aside!");
            SFXManager.Instance?.PlaySFX(SFXClipType.DoorOpen, slabHome);
            AbilityVfx.PlayCameraShake(0.6f, 0.12f);

            if (cryptSlab != null)
            {
                const float slide = 1.6f;
                for (float t = 0f; t < slide; t += Time.deltaTime)
                {
                    cryptSlab.position = slabHome + slabOpenOffset * Mathf.SmoothStep(0f, 1f, t / slide);
                    yield return null;
                }
                cryptSlab.position = slabHome + slabOpenOffset;
            }

            if (chest != null)
            {
                Vector3 low = chestHome - Vector3.up * chestRiseDepth;
                chest.transform.position = low;
                chest.SetActive(true);
                SFXManager.Instance?.PlaySFX(SFXClipType.QuestComplete, chestHome);
                const float rise = 1.3f;
                for (float t = 0f; t < rise; t += Time.deltaTime)
                {
                    chest.transform.position = Vector3.Lerp(low, chestHome, Mathf.SmoothStep(0f, 1f, t / rise));
                    yield return null;
                }
                chest.transform.position = chestHome;
            }

            RefreshNavMesh();
        }

        private void SetOpen()
        {
            opened = true;
            if (cryptSlab != null) cryptSlab.position = slabHome + slabOpenOffset;
            if (chest != null)
            {
                chest.transform.position = chestHome;
                chest.SetActive(true);
            }
        }

        private static void RefreshNavMesh()
        {
            PlayerUnit leader = Party.Leader;
            if (leader != null) RuntimeNavMesh.RefreshAsync(leader.transform);
        }
    }
}
