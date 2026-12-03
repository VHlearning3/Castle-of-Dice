using UnityEngine;

namespace CastleOfTheD20.World
{
    /// <summary>Flies a figure in a straight line and removes it at the end.</summary>
    public class FlyBy : MonoBehaviour
    {
        private Vector3 from, to;
        private float duration = 1.5f, t;

        public void Begin(Vector3 start, Vector3 end, float seconds)
        {
            from = start;
            to = end;
            duration = Mathf.Max(0.1f, seconds);
            transform.position = start;
        }

        private void Update()
        {
            t += Time.deltaTime / duration;
            transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.8f;
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
