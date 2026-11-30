using UnityEngine;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// Across the vault a few steps from the stairs (spec A): the first time the party leader walks in, the vault
    /// seals the stairs, autosaves and the Guardian speaks.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class VaultEntryTrigger : MonoBehaviour
    {
        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Time.timeSinceLevelLoad < 0.8f || ChaliceVaultState.Phase != VaultPhase.Sealed) return;
            PlayerUnit hero = other.GetComponent<PlayerUnit>() ?? other.GetComponentInParent<PlayerUnit>();
            if (hero == null || hero.IsCompanion) return;
            ChaliceVaultController.Active?.HandleEntered(hero);
        }
    }
}
