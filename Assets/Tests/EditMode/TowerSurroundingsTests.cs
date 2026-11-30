using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Elowen's Tower outside (Vili 2026-11-30): hills, forest, paths, yard wall, herb garden and grave plot around
    /// the tower (`Tower_Surroundings`). The hero must still walk from the marsh gate to every part of the yard and
    /// into the tower, and the yard in front of the door stays open for the cultist fight.
    /// </summary>
    public class TowerSurroundingsTests
    {
        private const string ScenePath = "Assets/Scenes/" + VargraveZones.TowerScene + ".unity";

        [OneTimeSetUp]
        public void Open()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void Close()
        {
            RuntimeNavMesh.Clear();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void Surroundings_AreDressed_AndOldFlatGroundHidden()
        {
            GameObject root = GameObject.Find("Tower_Surroundings");
            Assert.IsNotNull(root, "Tower_Surroundings root missing");
            foreach (string part in new[] { "Ground", "Hills", "Path_Main", "Door_Landing", "Marsh_Gate", "Yard_Wall", "Herb_Garden", "Grave_Plot", "Lantern_Posts", "Trees", "Rocks", "Ground_Cover" })
                Assert.IsNotNull(root.transform.Find(part), "missing " + part);
            Assert.Greater(root.transform.Find("Trees").childCount, 100, "the forest ring is thin");

            GameObject outer = GameObject.Find("Outer_Ground");
            Assert.IsFalse(outer.GetComponent<MeshRenderer>().enabled, "the old flat ground plane should be hidden");
            // the tower's own flat ground still carries the walking collider
            Collider ground = null;
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c.name == "Ground_Outside") ground = c;
            Assert.IsNotNull(ground, "Ground_Outside collider missing");
            Assert.IsTrue(ground.enabled);
        }

        [Test]
        public void Tower_HasTheShingleRoof_AndOuterTimbering()
        {
            GameObject ext = GameObject.Find("Tower_Exterior");
            Assert.IsNotNull(ext, "Tower_Exterior root missing");
            foreach (string part in new[] { "Tower_Roof", "Timbers_Ground", "Timbers_Upper" })
            {
                Transform t = ext.transform.Find(part);
                Assert.IsNotNull(t, "missing " + part);
                Assert.Greater(t.GetComponent<MeshFilter>().sharedMesh.vertexCount, 100, part + " has no mesh");
                foreach (Material m in t.GetComponent<MeshRenderer>().sharedMaterials)
                    Assert.AreEqual("CastleOfDice/Village Triplanar", m.shader.name, part + " material " + m.name);
            }
            // the old low roof of the model stays switched off
            foreach (MeshRenderer r in GameObject.Find("AlchemistTower_Model").GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.StartsWith("Roof_")) Assert.IsFalse(r.enabled, r.name + " should be off");
        }

        [Test]
        public void RoofAndTimbering_ShowOnlyWhileTheTowerDoesNotHideTheHero()
        {
            var cut = Object.FindFirstObjectByType<StoreyCutaway>();
            Assert.AreEqual(3, cut.ExteriorRenderers.Length);
            Assert.Greater(cut.TowerRadius, 9.9f);
            Vector3 camOffset = new Vector3(0f, 19f, -19f); // the follow camera looks down from the south at about 45 degrees

            Vector3 front = new Vector3(5f, 0.5f, -18f);
            Assert.AreEqual(3, cut.VisibleParts(front, front + camOffset), "in front of the door: whole tower with roof");
            Vector3 behind = new Vector3(0f, 0.5f, 16f);
            Assert.AreEqual(1, cut.VisibleParts(behind, behind + camOffset), "behind the tower: roof and timbering hide");
            Vector3 down = new Vector3(0f, 0.5f, -3f);
            Assert.AreEqual(0, cut.VisibleParts(down, down + camOffset), "inside downstairs: no upper floor, no roof");
            Vector3 up = new Vector3(0f, 7f, -3f);
            Assert.AreEqual(1, cut.VisibleParts(up, up + camOffset), "inside upstairs: upper floor, no roof");
        }

        [Test]
        public void Hero_CanWalk_FromMarshGate_ToEveryCornerOfTheYard()
        {
            Vector3 spawn = GameObject.Find("Spawn_Tower_From_Marsh").transform.position;
            var targets = new (string name, Vector3 pos)[]
            {
                ("tower ground floor", GameObject.Find("Spot_Tower_Downstairs").transform.position),
                ("marsh exit", new Vector3(9.3f, 0.5f, -22.4f)),
                ("herb garden gate", new Vector3(-10.6f, 0.5f, -12.2f)),
                ("brewing corner", new Vector3(-15.0f, 0.5f, -3.0f)),
                ("grave plot gate", new Vector3(13.9f, 0.5f, 8.2f)),
                ("north road", new Vector3(-16.0f, 0.5f, 21.0f)),
                ("behind the tower", new Vector3(0f, 0.5f, 15f)),
            };
            var corners = new Vector3[256];
            foreach (var (name, pos) in targets)
            {
                Assert.IsTrue(RuntimeNavMesh.EnsureCovers(spawn, pos, null), "no NavMesh for " + name);
                int n = RuntimeNavMesh.FindPath(spawn, pos, corners);
                Assert.Greater(n, 0, "no path to " + name);
                Vector3 end = corners[n - 1];
                Assert.Less(Vector2.Distance(new Vector2(end.x, end.z), new Vector2(pos.x, pos.z)), 1.5f, "path to " + name + " stops at " + end);
            }
        }

        [Test]
        public void FightYard_InFrontOfTheDoor_HasNoNewObstacles()
        {
            Transform root = GameObject.Find("Tower_Surroundings").transform;
            // the cultist fight grid (gridAreaXZ x -9..18, z -25.5..-9.75); the yard wall and gate may only touch its outer edge
            for (float x = -8f; x <= 17f; x += 0.8f)
                for (float z = -20f; z <= -10.5f; z += 0.8f)
                {
                    float r = new Vector2(x, z).magnitude;
                    if (r < 11f || r > 22.5f) continue; // the tower itself, and the yard wall ring (r 24.3) at the grid's edge
                    foreach (Collider c in Physics.OverlapBox(new Vector3(x, 1f, z), new Vector3(0.4f, 0.9f, 0.4f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        Assert.IsFalse(c.transform.IsChildOf(root), "surroundings collider " + c.name + " blocks the fight yard at " + x + "," + z);
                }
        }
    }
}
