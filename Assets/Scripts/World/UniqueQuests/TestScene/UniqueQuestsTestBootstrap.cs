using UnityEngine;
using CastleOfTheD20.Dialogue;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Sits on UniqueQuests_Root in the "Unique quests test scene" (2026-12-03): while the scene is loaded the
    /// villagers (here their stand-ins) hand out the newer heroes' quests (<see cref="ClassQuestDialogues.ExtendedQuestsEnabled"/>).
    /// Test scene only; no real zone has it.
    /// </summary>
    public class UniqueQuestsTestBootstrap : MonoBehaviour
    {
        /// <summary>Root object the scene builder makes and replaces.</summary>
        public const string RootName = "UniqueQuests_Root";

        /// <summary>Name of the test scene (Assets/Scenes/Test/Unique quests test scene.unity).</summary>
        public const string SceneName = "Unique quests test scene";

        /// <summary>The hub's arrival spot (the scene's only StartSpawnPoint).</summary>
        public const string HubSpawnName = "Spawn_UQ_Hub";

        private void Awake()
        {
            ClassQuestDialogues.ExtendedQuestsEnabled = true;
        }

        private void OnDestroy()
        {
            ClassQuestDialogues.ExtendedQuestsEnabled = false;
        }
    }
}
