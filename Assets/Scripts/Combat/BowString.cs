using UnityEngine;

namespace CastleOfTheD20.Combat
{
    /// <summary>
    /// The bowstring of the ranger's own bow. The bow mesh has no string: this draws it with a LineRenderer from the
    /// upper nock through a pull point to the lower nock. At rest the pull point lies on the straight line between
    /// the nocks; while the shot clip draws the bow, the Animator float <c>BowDraw</c> (a curve on Ranger_BowShoot,
    /// 0 = loose, 1 = in the fingers) moves it to the draw hand, and it snaps back on release.
    /// Zero allocations per frame: three SetPosition calls in LateUpdate.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class BowString : MonoBehaviour
    {
        public const string DrawParameter = "BowDraw";
        private static readonly int DrawHash = Animator.StringToHash(DrawParameter);

        [SerializeField] private Transform nockTop;
        [SerializeField] private Transform nockBottom;
        [Tooltip("Where the string sits in the draw hand (a finger bone of the other hand).")]
        [SerializeField] private Transform drawPoint;
        [Tooltip("0..1 along the string from the upper nock: where the arrow is nocked (level with the grip).")]
        [SerializeField, Range(0f, 1f)] private float nockingPoint = 0.5f;
        [Tooltip("String thickness as a fraction of the distance between the nocks (follows the hero's scale).")]
        [SerializeField] private float widthRatio = 0.006f;

        private LineRenderer line;
        private Animator animator;
        private bool hasParameter;

        public Transform NockTop => nockTop;
        public Transform NockBottom => nockBottom;
        public Transform DrawPoint => drawPoint;
        /// <summary>Last applied draw amount, 0 = at rest.</summary>
        public float Draw { get; private set; }

        public void Configure(Transform top, Transform bottom, Transform hand, float nocking)
        {
            nockTop = top; nockBottom = bottom; drawPoint = hand; nockingPoint = Mathf.Clamp01(nocking);
        }

        private void Awake()
        {
            line = GetComponent<LineRenderer>();
            line.positionCount = 3;
            line.useWorldSpace = true;
            animator = GetComponentInParent<Animator>();
            hasParameter = false;
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                AnimatorControllerParameter[] ps = animator.parameters;
                for (int i = 0; i < ps.Length; i++)
                    if (ps[i].nameHash == DrawHash && ps[i].type == AnimatorControllerParameterType.Float) hasParameter = true;
            }
        }

        private void LateUpdate()
        {
            if (nockTop == null || nockBottom == null) return;
            float draw = 0f;
            if (hasParameter && drawPoint != null && animator != null && animator.isActiveAndEnabled)
                draw = Mathf.Clamp01(animator.GetFloat(DrawHash));
            Apply(draw);
        }

        /// <summary>Places the three string points for a draw amount (also used by tests and editor previews).</summary>
        public void Apply(float draw)
        {
            if (line == null) line = GetComponent<LineRenderer>();
            if (line.positionCount != 3) line.positionCount = 3;
            Draw = draw;
            Vector3 top = nockTop.position, bottom = nockBottom.position;
            Vector3 rest = Vector3.LerpUnclamped(top, bottom, nockingPoint);
            Vector3 pull = draw > 0f && drawPoint != null ? Vector3.LerpUnclamped(rest, drawPoint.position, draw) : rest;
            line.widthMultiplier = (top - bottom).magnitude * widthRatio;
            line.SetPosition(0, top);
            line.SetPosition(1, pull);
            line.SetPosition(2, bottom);
        }
    }
}
