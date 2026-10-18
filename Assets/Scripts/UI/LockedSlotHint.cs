using UnityEngine;
using UnityEngine.EventSystems;

namespace CastleOfTheD20.UI
{
    /// <summary>Hovering the locked "LV 4" slot tells which ability it will hold.</summary>
    public class LockedSlotHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>The combat UI that owns the hint card.</summary>
        public CombatUIController Owner { get; set; }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Owner != null) Owner.ShowLockedHint(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (Owner != null) Owner.ShowLockedHint(false);
        }

        private void OnDisable()
        {
            if (Owner != null) Owner.ShowLockedHint(false);
        }
    }
}
