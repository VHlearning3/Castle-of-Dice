using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using CastleOfTheD20.Editor;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// CastleOfDice/Test Start must offer every zone of the game, also the ones whose scene is not named Zone_*
    /// (the Skull Gate), each under a readable name and with at least one arrival spot to pick.
    /// </summary>
    public class TestStartZoneListTests
    {
        private static readonly string[] VargraveScenes =
        {
            VargraveZones.SwampScene, VargraveZones.ManorScene, VargraveZones.TowerScene,
            VargraveZones.SkullScene, VargraveZones.UndercroftScene,
        };

        [Test]
        public void IsZoneScene_KnowsTheSkullGate()
        {
            Assert.IsTrue(VargraveZones.IsZoneScene("Zone_1_VillageAndCellar"));
            Assert.IsTrue(VargraveZones.IsZoneScene(VargraveZones.SkullScene));
            Assert.IsFalse(VargraveZones.IsZoneScene("AnimationTestScene"));
            Assert.IsFalse(VargraveZones.IsZoneScene(null));
        }

        [Test]
        public void ZoneList_HasEveryZoneOfTheGame()
        {
            List<string> zones = TestStartWindow.ZoneScenes();
            Assert.GreaterOrEqual(zones.Count, 14, "nine castle zones and the five Vargrave zones");
            foreach (string scene in VargraveScenes)
            {
                Assert.Contains(scene, zones, scene + " is missing from the Test Start zone list");
            }
            Assert.Contains("Zone_1_VillageAndCellar", zones);
            Assert.Contains("Zone_7_ThroneRoom", zones);
            Assert.Contains("Zone_Tavern", zones);
            foreach (string scene in World.MapExpansionZones.Scenes) Assert.Contains(scene, zones, scene + " (map expansion)");
            Assert.Contains(World.UniqueQuestsTestBootstrap.SceneName, zones);
        }

        [Test]
        public void EveryListedZone_HasAReadableName()
        {
            foreach (string scene in TestStartWindow.ZoneScenes())
            {
                Assert.IsFalse(string.IsNullOrEmpty(TestStartWindow.ZoneLabel(scene)), scene + " has no name in the Test Start window");
            }
        }

        [Test]
        public void EveryVargraveZone_HasAnArrivalSpotToPick()
        {
            // The window reads the spots from the scene file with this pattern
            var spawnName = new Regex(@"m_Name: ((?:Spawn_\w+)|StartSpawn|Cellar_PlayerSpawnPoint)\s*$", RegexOptions.Multiline);
            foreach (string scene in VargraveScenes)
            {
                string path = "Assets/Scenes/" + scene + ".unity";
                Assert.IsTrue(File.Exists(path), path);
                Assert.IsTrue(spawnName.IsMatch(File.ReadAllText(path)), scene + " has no Spawn_* object");
            }
        }
    }
}
