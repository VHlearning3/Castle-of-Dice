using UnityEngine;
using CastleOfTheD20.Dialogue;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Sits on UniqueQuests_Root in the "Unique quests test scene" (2026-12-03) and names its scene, root and hub
    /// spawn. It used to switch the newer heroes' quests on while the scene was loaded; since the map expansion the
    /// givers always offer them (<see cref="ClassQuestDialogues"/>), so the stand-in givers here work with no switch.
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
    }
}
