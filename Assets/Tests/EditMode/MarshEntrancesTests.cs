using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.Editor;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Blackfen Marsh's exits and the way into Vargrave Manor (Vili 2026-11-30): each exit is a built gate (a ferry
    /// landing, a palisade gate, a dock), the hero arrives beside it and not inside its trigger, and the manor's front
    /// door stands open so the walk from the dock through the forecourt leads into the hall.
    /// </summary>
    [TestFixture]
    public class MarshEntrancesTests
    {
        [TearDown]
        public void LeaveEmptyScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static void Open(string path)
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Physics.SyncTransforms();
        }

        private static void AssertGate(string doorName, string spawnName, string groupName)
        {
            GameObject doorGo = GameObject.Find(doorName);
            Assert.IsNotNull(doorGo, doorName);
            Transform group = ZoneExitSign.GateRoot(doorGo.transform);
            Assert.AreEqual(groupName, group.name, doorName + " stands in its gate");
            Assert.IsNotNull(group.Find("Arch_Model"), "the gate has a beam for the sign");
            int pillars = 0;
            foreach (Transform c in group) if (c.name.StartsWith("DecoPillar")) pillars++;
            Assert.AreEqual(2, pillars, "two posts carry the braziers");

            BoxCollider trigger = doorGo.GetComponent<BoxCollider>();
            Transform spawn = GameObject.Find(spawnName).transform;
            Assert.IsFalse(trigger.bounds.Contains(spawn.position), "arriving does not land in the exit's trigger");
            Assert.Less(Vector3.Distance(spawn.position, trigger.bounds.center), 8f, "the hero arrives right by the exit");
            Assert.IsTrue(Physics.Raycast(spawn.position + Vector3.up, Vector3.down, out RaycastHit hit, 1.6f, ~(1 << 2), QueryTriggerInteraction.Ignore),
                spawnName + " stands on solid ground");
        }

        [Test]
        public void Marsh_FerryLeavesFromALandingStage()
        {
            Open(MarshEntrancesSetup.MarshScene);
            AssertGate("Door_Marsh_Ferry", VargraveZones.SpawnMarshFromManor, "Door_Marsh_FerryLanding");
            Assert.IsNotNull(GameObject.Find(MarshEntrancesSetup.MarshRoot).transform.Find("Ferry_Landing/Ferry_Boat"), "the punt is moored at the landing");
        }

        [Test]
        public void Marsh_TowerRoadLeavesThroughTheEastPalisadeGate()
        {
            Open(MarshEntrancesSetup.MarshScene);
            AssertGate("Door_Marsh_Tower", VargraveZones.SpawnMarshFromTower, "Door_Marsh_TowerGate");
            Assert.IsNull(GameObject.Find("Marsh_Palisade").transform.Find("Palisade_1"), "the old closed east run is gone");
            Vector3 door = GameObject.Find("Door_Marsh_Tower").transform.position;
            // walking east through the gate nothing solid is in the way (the palisade's colliders are on layer 2)
            Vector3 from = new Vector3(36f, door.y - 0.4f, door.z);
            Assert.IsFalse(Physics.Raycast(from, Vector3.right, 7f, ~0, QueryTriggerInteraction.Ignore), "the gate is open");
            Vector3 north = new Vector3(36f, door.y - 0.4f, 6f);
            Assert.IsTrue(Physics.Raycast(north, Vector3.right, 8f, ~0, QueryTriggerInteraction.Ignore), "the palisade still closes the rest of the east side");
        }

        [Test]
        public void Manor_ArrivalIsAtTheDockAndTheFrontDoorIsOpen()
        {
            Open(MarshEntrancesSetup.ManorScene);
            AssertGate("Door_Manor_Marsh", VargraveZones.SpawnManorFromMarsh, "Door_Manor_Dock");
            Transform spawn = GameObject.Find(VargraveZones.SpawnManorFromMarsh).transform;
            Transform frontDoor = GameObject.Find("Manor_Model").transform.Find("Door_Front");
            Assert.IsNotNull(frontDoor, "the front door leaf");
            Assert.Less(spawn.position.z, -20f, "the ferry lands well south of the house front (z 0), not in the hall");

            // the drive runs straight from the gate to the front door and on into the hall
            Vector3 p = new Vector3(17.4f, 1.2f, -19f);
            Assert.IsFalse(Physics.Raycast(p, Vector3.forward, 24f, ~(1 << 2), QueryTriggerInteraction.Ignore), "gate, drive and open door are clear");
            Assert.IsNotNull(GameObject.Find(MarshEntrancesSetup.ManorRoot).transform.Find("Court_Walls"), "the forecourt is walled");
        }
    }
}
