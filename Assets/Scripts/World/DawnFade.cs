using UnityEngine;

namespace CastleOfTheD20.World
{
    /// <summary>Fades the dawn light in; it stays until the scene is left.</summary>
    public class DawnFade : MonoBehaviour
    {
        private Light sun;
        private float t;

        private void Awake() => sun = GetComponent<Light>();

        private void Update()
        {
            t += Time.deltaTime;
            if (sun != null) sun.intensity = Mathf.Lerp(0f, 5f, Mathf.Clamp01(t / 3f));
            if (t > 3f) enabled = false;
        }
    }
}
