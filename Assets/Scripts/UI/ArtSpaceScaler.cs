using UnityEngine;
using UnityEngine.EventSystems;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// Keeps a fixed-size "art space" child (laid out in the concept picture's own pixels) scaled uniformly to this
    /// rect, which an AspectRatioFitter keeps at the picture's aspect. Children can then use picture pixels for
    /// positions and font sizes at any window size.
    /// </summary>
    [ExecuteAlways]
    public class ArtSpaceScaler : UIBehaviour
    {
        [SerializeField] private RectTransform target;
        [SerializeField] private Vector2 artSize = new Vector2(2752f, 1536f);

        public void Configure(RectTransform space, Vector2 size)
        {
            target = space;
            artSize = size;
            target.sizeDelta = size;
            Apply();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Apply();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            Apply();
        }

        /// <summary>Scales the art space to this rect's current width.</summary>
        public void Apply()
        {
            if (target == null || artSize.x <= 0f) return;
            Rect r = ((RectTransform)transform).rect;
            if (r.width <= 0f) return;
            float s = r.width / artSize.x;
            target.localScale = new Vector3(s, s, 1f);
        }
    }
}
