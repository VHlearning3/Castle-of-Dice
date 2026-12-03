using UnityEngine;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Shows or hides scene props by a story flag when the scene starts (map expansion, 2026-12-03): the rubble that
    /// chokes the manor's undercroft stair is there until Mother Hollow falls.
    /// </summary>
    public class StoryFlagProp : MonoBehaviour
    {
        [Tooltip("The story flag that is checked when the scene starts.")]
        [SerializeField] private string storyFlag = string.Empty;

        [Tooltip("Shown only while the flag is missing.")]
        [SerializeField] private GameObject[] whileMissing = new GameObject[0];

        [Tooltip("Shown only once the flag is set.")]
        [SerializeField] private GameObject[] whenSet = new GameObject[0];

        public string StoryFlag { get => storyFlag; set => storyFlag = value; }
        public GameObject[] WhileMissing { get => whileMissing; set => whileMissing = value; }
        public GameObject[] WhenSet { get => whenSet; set => whenSet = value; }

        private void Start() => Apply();

        /// <summary>Applies the flag's state now.</summary>
        public void Apply()
        {
            bool set = !string.IsNullOrEmpty(storyFlag) && StoryFlags.Has(storyFlag);
            for (int i = 0; i < whileMissing.Length; i++) if (whileMissing[i] != null) whileMissing[i].SetActive(!set);
            for (int i = 0; i < whenSet.Length; i++) if (whenSet[i] != null) whenSet[i].SetActive(set);
        }
    }
}
