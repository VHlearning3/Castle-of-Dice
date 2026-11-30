using UnityEngine;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Keeps a carried tray flat on the palm (Vili, 2026-11-30): the waitress's trays sit on her hand bones, and her
    /// animation clips (made for the old model) turned them on edge like shields. After the Animator has posed the
    /// hand, the tray is laid level, turned with the body, and placed on the palm.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrayLeveler : MonoBehaviour
    {
        [Tooltip("Height of the tray's underside above the palm, in metres")]
        [SerializeField] private float lift = 0.02f;

        private Transform hand;
        private Transform fingers;
        private Transform body;
        private Quaternion flatten = Quaternion.identity;
        private Vector3 bottomCentre;

        private void Awake()
        {
            hand = transform.parent;
            if (hand == null) return;

            Animator animator = GetComponentInParent<Animator>();
            body = animator != null ? animator.transform : hand.root;
            fingers = FindFingerBone(hand);

            // Bounds need no read access, so this works on the (non-readable) tray meshes in a build too.
            // The plate is the side the mesh's bounds start from (the food stands on it, away from the pivot).
            MeshFilter filter = GetComponent<MeshFilter>();
            Vector3 thinAxis = Vector3.up;
            bottomCentre = Vector3.zero;
            if (filter != null && filter.sharedMesh != null)
            {
                Bounds b = filter.sharedMesh.bounds;
                Vector3 scale = Abs(transform.lossyScale);
                thinAxis = ThinnestAxis(Vector3.Scale(b.size, scale));
                if (Vector3.Dot(b.center, thinAxis) < 0f) thinAxis = -thinAxis;   // food on the negative side
                Vector3 bottom = b.center - thinAxis * Mathf.Abs(Vector3.Dot(b.extents, thinAxis));
                bottomCentre = Vector3.Scale(bottom, scale);
            }
            flatten = Quaternion.FromToRotation(thinAxis, Vector3.up);
        }

        private void LateUpdate()
        {
            if (hand == null) return;

            Vector3 forward = Vector3.ProjectOnPlane(body.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up) * flatten;

            Vector3 palm = fingers != null ? Vector3.Lerp(hand.position, fingers.position, 0.6f) : hand.position;
            // The middle of the plate's underside sits on the palm
            transform.position = palm + Vector3.up * lift - transform.rotation * bottomCentre;
        }

        /// <summary>The local axis along which a box of this size is thinnest (a tray's normal).</summary>
        public static Vector3 ThinnestAxis(Vector3 size)
        {
            if (size.x <= size.y && size.x <= size.z) return Vector3.right;
            if (size.z <= size.y) return Vector3.forward;
            return Vector3.up;
        }

        private static Transform FindFingerBone(Transform handBone)
        {
            for (int i = 0; i < handBone.childCount; i++)
            {
                Transform child = handBone.GetChild(i);
                if (child.name.StartsWith("middle")) return child;
            }
            return null;
        }

        private static Vector3 Abs(Vector3 v)
        {
            return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        }
    }
}
