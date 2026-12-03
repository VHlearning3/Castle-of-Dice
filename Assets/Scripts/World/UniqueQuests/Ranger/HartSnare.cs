using UnityEngine;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// A poacher's snare at the end of a false branch of the White Hart's trail (2026-12-03). A trigger on the
    /// Ignore Raycast layer (so it neither takes clicks nor shapes the NavMesh): when the hero in control walks
    /// in, <see cref="HartTrail.TripSnare"/> plays the stumble and sends the hero back to the fork.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class HartSnare : MonoBehaviour
    {
        private const float Cooldown = 3f;

        [SerializeField] private HartTrail trail;
        [SerializeField] private int fork;
        [SerializeField] private Transform walkBackTo;

        private float readyAt;

        /// <summary>Fork index (0-based) whose false branch this snare ends.</summary>
        public int Fork => fork;

        /// <summary>Wiring: the trail, the fork (0-based) and where the hero walks back to.</summary>
        public void Configure(HartTrail owner, int index, Transform back)
        {
            trail = owner;
            fork = index;
            walkBackTo = back;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (trail == null || other == null || Time.time < readyAt) return;
            PlayerUnit hero = other.GetComponentInParent<PlayerUnit>();
            if (hero == null || hero != Party.Leader) return;
            readyAt = Time.time + Cooldown;
            Vector3 back = walkBackTo != null ? walkBackTo.position : transform.position - transform.forward * 3f;
            trail.TripSnare(fork, hero, back);
        }
    }
}
