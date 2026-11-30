using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The volume sliders let go of the selection on mouse release, so the move keys (A/D, arrows) cannot keep
    /// nudging Music or Sound Effects down to 0% (voices were silent in the 2026-11-30 playtest).
    /// </summary>
    public class VolumeSliderReleaseTests
    {
        private GameObject root;
        private GameObject eventSystemObj;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            if (eventSystemObj != null) Object.DestroyImmediate(eventSystemObj);
        }

        [Test]
        public void PauseMenuVolumeSlider_HasTheRelease()
        {
            root = new GameObject("VolumeTestRoot", typeof(RectTransform));
            MethodInfo build = typeof(PauseMenuUI).GetMethod("Slider", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(build, "PauseMenuUI.Slider builder");
            object[] args = { root.transform, "Music", Vector2.zero, (UnityEngine.Events.UnityAction<float>)(v => { }), null };
            Slider slider = (Slider)build.Invoke(null, args);
            Assert.IsNotNull(slider.GetComponent<VolumeSliderRelease>(), "The slider lets go of the selection");
        }

        [Test]
        public void PointerUp_ClearsTheSelection()
        {
            eventSystemObj = new GameObject("EventSystem", typeof(EventSystem));
            EventSystem system = eventSystemObj.GetComponent<EventSystem>();

            root = new GameObject("Slider", typeof(RectTransform));
            VolumeSliderRelease release = root.AddComponent<VolumeSliderRelease>();
            system.SetSelectedGameObject(root);
            Assert.AreSame(root, system.currentSelectedGameObject);

            release.OnPointerUp(new PointerEventData(system));
            Assert.IsNull(system.currentSelectedGameObject, "Released: the move keys no longer reach the slider");
        }
    }
}
