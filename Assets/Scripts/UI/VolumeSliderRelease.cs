using UnityEngine;
using UnityEngine.EventSystems;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// Lets go of a volume slider when the mouse is released. A slider stays selected after a click, and a selected
    /// slider takes the UI "move" keys (A/D, arrows, stick) as nudges of 10%: a few presses after touching the Music
    /// or Sound Effects slider silently turned the game down to 0% (Vili's playtest 2026-11-30, voices not heard).
    /// </summary>
    [DisallowMultipleComponent]
    public class VolumeSliderRelease : MonoBehaviour, IPointerUpHandler
    {
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData != null && eventData.selectedObject == gameObject)
            {
                eventData.selectedObject = null;
                return;
            }
            EventSystem system = EventSystem.current;
            if (system != null && system.currentSelectedGameObject == gameObject) system.SetSelectedGameObject(null);
        }
    }
}
