using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Map expansion (2026-12-03): every door saved into the new zones and into the scenes that lead to them points at a
    /// scene in Build Settings and at a spawn point that really exists in that scene, and each new zone has its quest
    /// station without the test scene's stand-in giver.
    /// </summary>
    [TestFixture]
    public class MapExpansionDoorTests
    {
        private static readonly string[] Scenes =
        {
            "Zone_2_ForestPath", "Zone_4_Library", "Zone_8_BlackfenMarsh", "Zone_9_VargraveManor",
            "Zone_11_VargraveUndercroft", "Zone_13_Elderwood", "Zone_14_IronridgeMine", "Zone_15_ArchiveCellars",
            "Zone_16_SmugglersGrotto"
        };

        private static readonly string[,] Stations =
        {
            { "Zone_13_Elderwood", "Station_Ranger" }, { "Zone_13_Elderwood", "Station_Bard" },
            { "Zone_14_IronridgeMine", "Station_Barbarian" }, { "Zone_15_ArchiveCellars", "Station_Warlock" },
            { "Zone_16_SmugglersGrotto", "Station_Pirate" }, { "Zone_8_BlackfenMarsh", "Station_Druid" },
            { "Zone_3_CastleCourtyard", "Station_Cleric" }
        };

        private static string PathOf(string scene) => "Assets/Scenes/" + scene + ".unity";

        private static bool InBuild(string scene)
        {
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s.enabled && s.path == PathOf(scene)) return true;
            return false;
        }

        private static bool HasObject(string scene, string name)
        {
            foreach (string line in System.IO.File.ReadLines(PathOf(scene)))
                if (line == "  m_Name: " + name) return true;
            return false;
        }

        [Test]
        public void ExpansionDoors_LeadToExistingSpawns()
        {
            var doors = new List<string>();
            foreach (string scene in Scenes)
            {
                Assert.IsTrue(InBuild(scene), scene + " is in Build Settings");
                EditorSceneManager.OpenScene(PathOf(scene), OpenSceneMode.Single);
                foreach (DoorTeleporter door in Object.FindObjectsByType<DoorTeleporter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    string target = door.TargetSceneName;
                    if (string.IsNullOrEmpty(target) || string.IsNullOrEmpty(door.TargetSpawnPointName)) continue;
                    Assert.IsTrue(System.IO.File.Exists(PathOf(target)), $"{scene}/{door.name}: {target} exists");
                    Assert.IsTrue(InBuild(target), $"{scene}/{door.name}: {target} in Build Settings");
                    Assert.IsTrue(HasObject(target, door.TargetSpawnPointName),
                        $"{scene}/{door.name}: spawn {door.TargetSpawnPointName} in {target}");
                    doors.Add(door.name);
                }
            }
            foreach (string name in new[] { "Door_Forest_To_Elderwood", "Door_Elderwood_To_Forest", "Door_Elderwood_To_Mine",
                         "Door_Mine_To_Elderwood", "Door_Library_To_Cellars", "Door_Cellars_To_Library", "Door_Marsh_To_Grotto",
                         "Door_Grotto_To_Marsh", "Door_Grotto_Boat_To_Manor", "Door_Manor_Boat_To_Grotto", "Door_Forest_Marsh_Trigger" })
                Assert.Contains(name, doors, name + " is saved in a scene");
        }

        [Test]
        public void QuestStations_AreInTheirRealZones_WithoutStandInGivers()
        {
            for (int i = 0; i < Stations.GetLength(0); i++)
            {
                string scene = Stations[i, 0], stationName = Stations[i, 1];
                EditorSceneManager.OpenScene(PathOf(scene), OpenSceneMode.Single);
                GameObject station = null;
                foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (t.name == stationName) { station = t.gameObject; break; }
                Assert.IsNotNull(station, $"{scene}: {stationName}");
                Assert.IsNull(station.transform.Find("Giver"), $"{scene}: {stationName} has no stand-in giver");
                Assert.IsNotNull(FindDeep(station.transform, "ChestSpot"), $"{scene}: {stationName}/ChestSpot");
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                Transform f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
