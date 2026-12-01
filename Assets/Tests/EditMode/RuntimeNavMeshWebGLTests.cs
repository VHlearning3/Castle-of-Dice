using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools.Utils;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Playtest 2026-12-01 (H3): a WebGL player cannot read meshes imported without Read/Write, so the runtime
    /// NavMesh dropped about 55 obstacles per zone (trees, houses, fences) and click-to-move walked through them.
    /// Every source the click builds from must work in the player, and shapes the hero walks on or through must
    /// keep their exact mesh.
    /// </summary>
    public class RuntimeNavMeshWebGLTests
    {
        // LowPolyVillageAll meshes whose shape matters to the path (a gateway, house fronts, the well's rim):
        // imported readable instead of standing in as a box
        private static readonly string[] ReadablePackModels =
        {
            "Arch", "Small_house", "Baker_house", "Tavern", "Witch_house", "Forge", "Well", "Wall_1", "Altar",
        };

        private const string PackFolder = "Assets/LowPolyVillageAll/";

        private static IEnumerable<string> ZoneScenes()
        {
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s.enabled && !s.path.Contains("/Generated/")) yield return s.path;
        }

        [Test]
        public void EveryZone_NavMeshSourcesAreReadableInThePlayer()
        {
            var problems = new StringBuilder();
            var collected = new List<NavMeshBuildSource>();
            int boxes = 0;
            foreach (string path in ZoneScenes())
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                RuntimeNavMesh.CollectSources(new Bounds(Vector3.zero, new Vector3(2000f, 400f, 2000f)), null, collected);
                Assert.Greater(collected.Count, 0, scene.name + " has no NavMesh sources");
                foreach (NavMeshBuildSource source in collected)
                {
                    if (source.shape == NavMeshBuildSourceShape.Box && source.component is MeshCollider) boxes++;
                    if (source.shape != NavMeshBuildSourceShape.Mesh) continue;
                    if (source.sourceObject is Mesh mesh && !mesh.isReadable)
                        problems.AppendLine($"{scene.name}: {Describe(source.component)} uses unreadable mesh {mesh.name}");
                }
            }
            Assert.IsEmpty(problems.ToString(), "NavMesh sources the WebGL player cannot read");
            Assert.Greater(boxes, 100, "pack collision hulls should stand in as boxes");
        }

        [Test]
        public void WalkedShapes_KeepTheirExactMesh()
        {
            var problems = new StringBuilder();
            foreach (string path in ZoneScenes())
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (MeshCollider col in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    Mesh mesh = col.sharedMesh;
                    if (col.isTrigger || mesh == null || mesh.isReadable) continue;
                    int layer = col.gameObject.layer;
                    if (layer == 2 || layer == 8 || layer == 9) continue;

                    string asset = AssetDatabase.GetAssetPath(mesh);
                    bool pack = asset.StartsWith(PackFolder);
                    string model = System.IO.Path.GetFileNameWithoutExtension(asset);
                    if (!pack || System.Array.IndexOf(ReadablePackModels, model) >= 0)
                        problems.AppendLine($"{scene.name}: {Describe(col)} ({asset}) is not Read/Write");
                }
            }
            Assert.IsEmpty(problems.ToString(), "stairs, rooms, arches and houses must be imported readable");
        }

        [Test]
        public void UnreadableHull_StandsInAsATurnedBox()
        {
            Mesh tree = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(PackFolder + "Models/Pine_tree.FBX"))
                if (o is Mesh m && m.name.StartsWith("UCX_")) tree = m;
            Assert.IsNotNull(tree, "pine tree collision hull");
            Assert.IsFalse(tree.isReadable, "the pack's trees stay as imported");

            var go = new GameObject("NavTree");
            try
            {
                go.transform.SetPositionAndRotation(new Vector3(500f, 0f, 500f), Quaternion.Euler(0f, 30f, 0f));
                go.transform.localScale = Vector3.one * 2f;
                var col = go.AddComponent<MeshCollider>();
                col.sharedMesh = tree;
                Physics.SyncTransforms();

                var collected = new List<NavMeshBuildSource>();
                RuntimeNavMesh.CollectSources(new Bounds(go.transform.position, new Vector3(20f, 40f, 20f)), null, collected);
                NavMeshBuildSource box = collected.Find(s => s.component == col);
                Assert.AreEqual(NavMeshBuildSourceShape.Box, box.shape);
                Assert.IsNull(box.sourceObject);
                Assert.That(box.size, Is.EqualTo(tree.bounds.size).Using(Vector3EqualityComparer.Instance));

                Vector3 center = box.transform.MultiplyPoint3x4(Vector3.zero);
                Vector3 expected = go.transform.TransformPoint(tree.bounds.center);
                Assert.Less(Vector3.Distance(center, expected), 0.01f, "box sits on the hull");
                Assert.AreEqual(2f, box.transform.lossyScale.x, 0.01f, "box scales with the tree");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static string Describe(Component c)
        {
            if (c == null) return "(no component)";
            string p = c.name;
            for (Transform t = c.transform.parent; t != null; t = t.parent) p = t.name + "/" + p;
            return p;
        }
    }
}
