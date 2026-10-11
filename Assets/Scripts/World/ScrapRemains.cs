using UnityEngine;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The scrap heap a won fight leaves where the last enemy fell. The scrap is already in the purse
    /// (TurnManager pays it), so the heap only shows where it came from, then shrinks into the ground and is
    /// gone (Vili 2026-10-12: heaps that stayed looked like loot nobody could pick up).
    /// </summary>
    public class ScrapRemains : MonoBehaviour
    {
        /// <summary>Seconds the heap lies there before it starts to vanish.</summary>
        public const float LingerSeconds = 1.5f;

        /// <summary>Seconds it takes to shrink away.</summary>
        public const float VanishSeconds = 0.6f;

        private float age;
        private Vector3 startScale;

        private void Awake()
        {
            startScale = transform.localScale;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age <= LingerSeconds) return;
            float t = Mathf.Clamp01((age - LingerSeconds) / VanishSeconds);
            transform.localScale = startScale * (1f - Mathf.SmoothStep(0f, 1f, t));
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
