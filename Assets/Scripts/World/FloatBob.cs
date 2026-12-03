using UnityEngine;

namespace CastleOfTheD20.World
{
    /// <summary>A slow bob and turn for things that float in place (Mother Hollow's crown-lantern).</summary>
    public class FloatBob : MonoBehaviour
    {
        [SerializeField] private float height = 0.18f;
        [SerializeField] private float speed = 1.7f;
        [SerializeField] private float turnSpeed = 40f;

        private Vector3 start;

        private void OnEnable() => start = transform.localPosition;

        private void Update()
        {
            transform.localPosition = start + Vector3.up * Mathf.Sin(Time.time * speed) * height;
            transform.Rotate(0f, turnSpeed * Time.deltaTime, 0f, Space.Self);
        }
    }
}
