using UnityEngine;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The barbarian's own quest, The Collapsed Shaft (2026-12-03): three boulders (<see cref="BoulderHeave"/>)
    /// block an old mine. A solid blocker keeps everyone out until all three have been heaved aside; then it
    /// switches off, <see cref="BoulderShaftState.ClearedFlag"/> is set and the NavMesh is refreshed so the
    /// chest inside can be reached. Built by UniqueQuestsWiring.Barbarian.
    /// </summary>
    public class BoulderShaft : MonoBehaviour
    {
        /// <summary>Shown to a party without a barbarian.</summary>
        public const string NotBarbarianMessage = "You strain until your arms shake. It doesn't move an inch.\nThis needs a barbarian's fury.";

        [SerializeField] private BoulderHeave[] boulders = new BoulderHeave[0];
        [SerializeField] private Collider[] blockers = new Collider[0];

        private BoulderShaftState state;

        /// <summary>The shaft's logic, loaded from story flags on first use.</summary>
        public BoulderShaftState State
        {
            get
            {
                if (state == null)
                {
                    state = new BoulderShaftState();
                    state.LoadFromFlags();
                }
                return state;
            }
        }

        /// <summary>The boulders, in order 1..3.</summary>
        public BoulderHeave[] Boulders => boulders;

        /// <summary>The colliders that close the mine until the boulders are gone.</summary>
        public Collider[] Blockers => blockers;

        /// <summary>Wiring: the three boulders (1..3) and the blocking colliders.</summary>
        public void Configure(BoulderHeave[] heaves, Collider[] blocking)
        {
            boulders = heaves ?? new BoulderHeave[0];
            blockers = blocking ?? new Collider[0];
            state = null;
        }

        private void Awake()
        {
            SetBlockers(!State.AllMoved);
        }

        /// <summary>
        /// Boulder <paramref name="boulder"/> was heaved aside: flag it, and open the shaft after the third.
        /// Returns true when the shaft opened.
        /// </summary>
        public bool MarkMoved(int boulder)
        {
            BoulderShaftState s = State;
            if (s.IsMoved(boulder)) return false;
            bool cleared = s.MarkMoved(boulder);
            StoryFlags.Set(BoulderShaftState.MovedFlag(boulder));
            if (!cleared) return false;

            StoryFlags.Set(BoulderShaftState.ClearedFlag);
            SetBlockers(false);
            SFXManager.Instance?.PlaySFX(SFXClipType.QuestComplete, transform.position);
            LockpickMinigameUI.ShowToast("The last boulder rolls clear.\nThe old shaft is open!");
            PlayerUnit leader = Party.Leader;
            if (leader != null) RuntimeNavMesh.RefreshAsync(leader.transform);
            return true;
        }

        private void SetBlockers(bool on)
        {
            if (blockers == null) return;
            for (int i = 0; i < blockers.Length; i++)
            {
                if (blockers[i] != null) blockers[i].enabled = on;
            }
        }
    }
}
