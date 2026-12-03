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
    /// The warlock's summoning circle (2026-12-03): once all three sigil stones are lit (<see cref="WarlockPacts.AllLit"/>),
    /// the reward chest materialises in the middle with a burst. The state is <see cref="WarlockPacts.SealedFlag"/>.
    /// </summary>
    public class WarlockCircle : MonoBehaviour
    {
        [Tooltip("The quest chest (hidden until it materialises).")]
        [SerializeField] private GameObject chest;

        private Vector3 chestScale = Vector3.one;
        private bool sealedDone;

        public GameObject Chest
        {
            get => chest;
            set => chest = value;
        }

        /// <summary>Whether the chest has appeared.</summary>
        public bool IsSealed => sealedDone;

        private void Awake()
        {
            if (chest != null) chestScale = chest.transform.localScale;
            if (StoryFlags.Has(WarlockPacts.SealedFlag)) SetSealed();
            else if (chest != null) chest.SetActive(false);
        }

        /// <summary>Called by a stone when its pact is sealed; brings the chest once all three are lit.</summary>
        public void NotifyStoneLit()
        {
            if (sealedDone || !WarlockPacts.AllLit()) return;
            StoryFlags.Set(WarlockPacts.SealedFlag);
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Materialise());
            else SetSealed();
        }

        private IEnumerator Materialise()
        {
            sealedDone = true;
            while (DialogueController.IsAnyDialogueOpen) yield return null;

            LockpickMinigameUI.ShowToast("Three sigils burn violet.\nSomething takes shape in the circle!");
            if (chest == null) yield break;

            Vector3 spot = chest.transform.position;
            AbilityVfx.PlayExplosion(spot);
            SFXManager.Instance?.PlaySFX(SFXClipType.QuestComplete, spot);
            chest.transform.localScale = Vector3.zero;
            chest.SetActive(true);
            const float grow = 0.8f;
            for (float t = 0f; t < grow; t += Time.deltaTime)
            {
                chest.transform.localScale = chestScale * Mathf.SmoothStep(0f, 1f, t / grow);
                yield return null;
            }
            chest.transform.localScale = chestScale;

            PlayerUnit leader = Party.Leader;
            if (leader != null) RuntimeNavMesh.RefreshAsync(leader.transform);
        }

        private void SetSealed()
        {
            sealedDone = true;
            if (chest == null) return;
            chest.transform.localScale = chestScale;
            chest.SetActive(true);
        }
    }
}
