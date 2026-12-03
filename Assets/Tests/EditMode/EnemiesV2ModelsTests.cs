using System.Linq;
using CastleOfTheD20.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    public class EnemiesV2ModelsTests
    {
        private const string PrefabsDir = "Assets/PREFABS/Characters/EnemiesV2";

        private static readonly string[] KitEnemies =
        {
            "Thornling",
            "SmugglerCutthroat",
            "SmugglerPowderman",
            "PactAcolyte",
        };

        private static readonly string[] CreatureEnemies =
        {
            "BatSwarm",
            "CaveBatSwarm",
            "BogWisp",
            "BoundTome",
        };

        private static readonly string[] VariantEnemies =
        {
            "MoonfangWolf",
            "DeadMiner",
        };

        private static int CountSkinnedTris(GameObject go)
        {
            int t = 0;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null) t += smr.sharedMesh.triangles.Length / 3;
            return t;
        }

        private static int CountAllTris(GameObject go)
        {
            int t = CountSkinnedTris(go);
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) t += mf.sharedMesh.triangles.Length / 3;
            return t;
        }

        private static void AssertValidMaterials(GameObject go, string label)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true)
                .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
            Assert.IsNotEmpty(renderers, $"{label}: no renderers found.");

            foreach (var r in renderers)
            {
                var mat = r.sharedMaterial;
                Assert.IsNotNull(mat, $"{label}/{r.name}: missing material.");
                Assert.AreNotEqual("Hidden/InternalErrorShader", mat.shader.name, $"{label}/{r.name}: error shader.");
                var tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                if (tex == null && mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex");
                Assert.IsNotNull(tex, $"{label}/{r.name} material {mat.name}: missing _BaseMap/_MainTex.");
            }
        }

        [Test]
        public void KitEnemies_MeetBudgetHumanoidRigFacingAndMaterials()
        {
            foreach (string name in KitEnemies)
            {
                string path = $"{PrefabsDir}/Visual_Enemy_{name}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Missing prefab {path}");

                int tris = CountSkinnedTris(prefab);
                Assert.GreaterOrEqual(tris, 1500, $"{name} skinned tris {tris} too low.");
                Assert.LessOrEqual(tris, 6500, $"{name} skinned tris {tris} exceeds budget.");

                var anim = prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(anim, $"{name} missing Animator.");
                Assert.IsNotNull(anim.avatar, $"{name} missing Avatar.");
                Assert.IsTrue(anim.avatar.isValid && anim.avatar.isHuman, $"{name} requires valid Humanoid Avatar.");
                Assert.IsNotNull(anim.runtimeAnimatorController, $"{name} missing AnimatorController.");

                AssertValidMaterials(prefab, name);

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                try
                {
                    inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    EnemyVisualAudit.SampleIdle(inst);
                    Vector3 fwd = EnemyVisualAudit.ModelForward(inst, out string how);
                    Assert.AreEqual("human", how, $"{name} forward mode.");
                    Assert.Greater(Vector3.Dot(fwd, Vector3.forward), 0.5f, $"{name} faces backwards under Idle ({fwd}).");
                    var b = EnemyVisualAudit.VisualBounds(inst, out bool any);
                    Assert.IsTrue(any, $"{name} has no animated bounds.");
                    Assert.GreaterOrEqual(b.size.y, 2.2f, $"{name} height {b.size.y:F2} too small.");
                    Debug.Log($"[EnemiesV2Test] {name}: tris={tris}, height={b.size.y:F2}, fwdDot={Vector3.Dot(fwd, Vector3.forward):F2}");
                }
                finally { Object.DestroyImmediate(inst); }
            }
        }

        [Test]
        public void CreatureEnemies_HaveGenericRigClipsEmissionAndBudget()
        {
            string[] requiredClips = { "Idle", "Walk", "Attack", "Die" };
            foreach (string name in CreatureEnemies)
            {
                string path = $"{PrefabsDir}/Visual_Enemy_{name}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Missing prefab {path}");

                int tris = CountAllTris(prefab);
                Assert.GreaterOrEqual(tris, 100, $"{name} tris {tris} too low.");
                Assert.LessOrEqual(tris, 2500, $"{name} tris {tris} exceeds budget.");

                var anim = prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(anim, $"{name} missing Animator.");
                Assert.IsNotNull(anim.runtimeAnimatorController, $"{name} missing AnimatorController.");
                var clipNames = anim.runtimeAnimatorController.animationClips.Select(c => c.name).ToArray();
                foreach (string req in requiredClips)
                    Assert.IsTrue(clipNames.Any(n => n.IndexOf(req, System.StringComparison.OrdinalIgnoreCase) >= 0),
                        $"{name} controller missing clip matching '{req}' (found: {string.Join(",", clipNames)}).");

                AssertValidMaterials(prefab, name);
                var mat = prefab.GetComponentInChildren<Renderer>(true).sharedMaterial;
                Assert.IsNotNull(mat.GetTexture("_EmissionMap"), $"{name} material {mat.name} missing _EmissionMap.");
                Debug.Log($"[EnemiesV2Test] {name}: tris={tris}, clips={clipNames.Length}");
            }
        }

        [Test]
        public void VariantEnemies_HaveExpectedReskinsAttachmentsAndControllers()
        {
            foreach (string name in VariantEnemies)
            {
                string path = $"{PrefabsDir}/Visual_Enemy_{name}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Missing prefab {path}");

                int tris = CountAllTris(prefab);
                Assert.Greater(tris, 0, $"{name} has zero tris.");

                var anim = prefab.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(anim, $"{name} missing Animator.");
                Assert.IsNotNull(anim.runtimeAnimatorController, $"{name} missing AnimatorController.");
                AssertValidMaterials(prefab, name);

                if (name == "MoonfangWolf")
                {
                    var rend = prefab.GetComponentInChildren<Renderer>(true);
                    Assert.IsTrue(rend.sharedMaterial.name.Contains("MoonfangWolf"), "MoonfangWolf must use M_MoonfangWolf.");
                }
                else if (name == "DeadMiner")
                {
                    var children = prefab.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
                    Assert.IsTrue(children.Contains("MinerHelmet"), "DeadMiner missing MinerHelmet.");
                    Assert.IsTrue(children.Contains("Hammer_03_WarPick"), "DeadMiner missing Hammer_03_WarPick.");
                }

                Debug.Log($"[EnemiesV2Test] {name}: tris={tris}");
            }
        }
    }
}
