using NUnit.Framework;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    public class Part5BudgetAndIntegrityTests
    {
        private static int CountTris(GameObject go)
        {
            int tris = 0;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null) tris += smr.sharedMesh.triangles.Length / 3;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
            return tris;
        }

        private static Bounds ComputeBounds(GameObject go, string sampleState = "Idle")
        {
            var anim = go.GetComponentInChildren<Animator>();
            var ctrl = anim != null ? anim.runtimeAnimatorController as AnimatorController : null;
            AnimationClip clip = null;
            if (ctrl != null)
            {
                foreach (var st in ctrl.layers[0].stateMachine.states)
                {
                    if (st.state.name == sampleState && st.state.motion is AnimationClip c)
                    {
                        clip = c;
                        break;
                    }
                }
            }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }
            if (anim != null && clip != null)
            {
                AnimationMode.StartAnimationMode();
                try
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(anim.gameObject, clip, Mathf.Min(0.15f, clip.length * 0.25f));
                    AnimationMode.EndSampling();
                    return EncapsulateRenderers(go);
                }
                finally
                {
                    AnimationMode.StopAnimationMode();
                }
            }
            return EncapsulateRenderers(go);
        }

        private static Bounds EncapsulateRenderers(GameObject go)
        {
            Bounds b = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static void AssertAnimatorStates(Animator anim, bool expectHuman, params string[] requiredStates)
        {
            Assert.IsNotNull(anim, "Animator missing.");
            Assert.IsNotNull(anim.avatar, "Avatar missing.");
            Assert.IsTrue(anim.avatar.isValid, "Avatar invalid.");
            Assert.AreEqual(expectHuman, anim.avatar.isHuman, $"Avatar isHuman expected {expectHuman}.");

            var ctrl = anim.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(ctrl, "AnimatorController missing.");
            var states = ctrl.layers[0].stateMachine.states
                .Where(s => s.state.motion is AnimationClip)
                .ToDictionary(s => s.state.name, s => (AnimationClip)s.state.motion);

            foreach (string s in requiredStates)
            {
                Assert.IsTrue(states.ContainsKey(s), $"Missing state '{s}'.");
                Assert.IsNotNull(states[s], $"Null clip on state '{s}'.");
                Assert.Greater(states[s].length, 0.05f, $"Zero-length clip on state '{s}'.");
            }
        }

        private static void AssertValidMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Assert.IsNotEmpty(r.sharedMaterials, $"Renderer '{r.name}' has no materials.");
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, $"Renderer '{r.name}' has null material.");
                    Assert.AreNotEqual("Hidden/InternalErrorShader", m.shader.name, $"Renderer '{r.name}' uses error shader.");
                }
            }
        }

        [Test]
        public void MirrorTwin_IsUnderBossBudgetWithAllRigAndComponentsIntact()
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/MirrorTwin/MirrorTwin.prefab");
            Assert.IsNotNull(pf);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            try
            {
                int tris = CountTris(inst);
                Assert.LessOrEqual(tris, 8500, $"MirrorTwin tris ({tris}) exceeded 8500 cap.");
                Assert.Greater(tris, 4000);
                AssertAnimatorStates(inst.GetComponentInChildren<Animator>(), true, "Idle", "Walk", "Attack", "Cast", "Laugh", "Hit", "Die");
                AssertValidMaterials(inst);

                Assert.IsNotNull(inst.GetComponent("SkirtSway"), "SkirtSway missing.");
                Assert.AreEqual(10, inst.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Skirt_")));
                var bounds = ComputeBounds(inst);
                Assert.That(bounds.size.y, Is.InRange(3.2f, 5.2f));
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }

        [Test]
        public void ElfWaitress_IsUnderNpcBudgetWithTraysAndFiveClips()
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/NPCs/NPC_Elf_Waitress.prefab");
            Assert.IsNotNull(pf);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            try
            {
                int tris = CountTris(inst);
                // 5500 (Vili, 2026-11-30): real fingers instead of cone hands cost ~400 tris; the two trays are ~850
                Assert.LessOrEqual(tris, 5500, $"Elf_Waitress tris ({tris}) exceeded 5500 cap.");
                Assert.Greater(tris, 2500);
                AssertAnimatorStates(inst.GetComponentInChildren<Animator>(), true, "Idle", "Walk", "Serve", "Attack", "Die");
                AssertValidMaterials(inst);

                var mrs = inst.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.name).ToHashSet();
                Assert.IsTrue(mrs.Contains("Tray_Beer"), "Tray_Beer missing.");
                Assert.IsTrue(mrs.Contains("Tray_Bread"), "Tray_Bread missing.");
                var bounds = ComputeBounds(inst);
                Assert.That(bounds.size.y, Is.InRange(2.4f, 4.2f));
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }

        [Test]
        public void BlondeElf_IsUnderNpcBudgetWithGrinAndFiveClips()
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/BlondeElf/BlondeElf.prefab");
            Assert.IsNotNull(pf);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            try
            {
                int tris = CountTris(inst);
                Assert.LessOrEqual(tris, 5000, $"BlondeElf tris ({tris}) exceeded 5000 cap.");
                Assert.Greater(tris, 2500);
                AssertAnimatorStates(inst.GetComponentInChildren<Animator>(), true, "Idle", "Walk", "Smug", "Attack", "Die");
                AssertValidMaterials(inst);
                var bounds = ComputeBounds(inst);
                Assert.That(bounds.size.y, Is.InRange(2.2f, 3.4f));
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }

        [Test]
        public void BothGolemBosses_AreUnderBossBudgetWithAllGenericClipsAndHeight()
        {
            var paths = new[]
            {
                "Assets/PREFABS/Characters/Visual_Boss_Golem_Stage1.prefab",
                "Assets/PREFABS/Characters/Visual_Boss_Golem_Stage2.prefab",
            };
            foreach (string path in paths)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(pf, "Missing golem prefab: " + path);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                try
                {
                    int tris = CountTris(inst);
                    Assert.LessOrEqual(tris, 8500, $"{path} tris ({tris}) exceeded 8500 cap.");
                    Assert.Greater(tris, 4000);
                    AssertAnimatorStates(inst.GetComponentInChildren<Animator>(), false, "Idle", "Walk", "Attack", "Die");
                    AssertValidMaterials(inst);
                    var bounds = ComputeBounds(inst);
                    Assert.That(bounds.size.y, Is.InRange(4.0f, 5.8f), $"Unexpected golem height on {path}");
                }
                finally
                {
                    Object.DestroyImmediate(inst);
                }
            }
        }

        [Test]
        public void EnemyRat_IsUnderEnemyBudgetWithEmbeddedAndExternalClips()
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Characters/Visual_Enemy_Rat.prefab");
            Assert.IsNotNull(pf);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            try
            {
                int tris = CountTris(inst);
                Assert.LessOrEqual(tris, 3200, $"Enemy_Rat tris ({tris}) exceeded 3200 cap.");
                Assert.Greater(tris, 1500);
                AssertAnimatorStates(inst.GetComponentInChildren<Animator>(), false, "Idle", "Walk", "Attack", "Die");
                AssertValidMaterials(inst);
                var bounds = ComputeBounds(inst, "Walk");
                Assert.That(bounds.size.y, Is.InRange(0.7f, 1.5f));
            }
            finally
            {
                Object.DestroyImmediate(inst);
            }
        }
    }
}
