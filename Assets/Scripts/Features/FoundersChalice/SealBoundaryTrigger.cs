using UnityEngine;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// The Great Seal across the vault's threshold (spec E). Any hero who steps onto it while the party carries a
    /// chalice brings the Guardian's warning, and keeping the chalices starts his fight.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SealBoundaryTrigger : MonoBehaviour
    {
        private float nextCheck;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            Check(other);
        }

        private void OnTriggerStay(Collider other)
        {
            // Standing on the seal while taking the chalice from a bag-full of loot still counts, once a second
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 1f;
            Check(other);
        }

        private static void Check(Collider other)
        {
            if (!ChaliceVaultState.SealGuards) return;
            PlayerUnit hero = other.GetComponent<PlayerUnit>() ?? other.GetComponentInParent<PlayerUnit>();
            if (hero == null) return;
            if (Core.GameManager.Instance != null && Core.GameManager.Instance.CurrentMode != Core.GamePlayMode.Exploration) return;
            ChaliceVaultController vault = ChaliceVaultController.Active;
            if (vault == null || vault.IsBusy) return;
            vault.HandleSealCrossed(Party.Leader != null ? Party.Leader : hero);
        }
    }
}
