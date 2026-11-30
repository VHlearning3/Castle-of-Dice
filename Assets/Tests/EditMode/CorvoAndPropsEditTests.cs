using NUnit.Framework;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    public class CorvoAndPropsEditTests
    {
        private const string CorvoPrefabPath = "Assets/PREFABS/Players/Hero_Rogue_Corvo_UBC.prefab";
        private const string CorvoCtrlPath = "Assets/Characters/Animators/Hero_Rogue_Corvo_UBC_Animator.controller";
        private const string CorvoMatPath = "Assets/Characters/Heroes/Rogue_Corvo/M_Rogue_Corvo.mat";

        private static readonly string[] ExpectedPropPrefabs =
        {
            "Assets/PREFABS/AssetLibrary/Spears/Spear_11_BlackTrident.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Scroll_01_Embers.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Scroll_02_Warding.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Rune_01_RerollStone.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Key_01_VargraveFamily.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Charm_01_Garlic.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Brooch_01_Rose.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Potion_07_DawnlightFormula.prefab",
        };

        [Test]
        public void CorvoUbcPrefab_IsValidHumanoidUnderBudgetWithTwinDaggers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorvoPrefabPath);
            Assert.IsNotNull(prefab, "Missing Hero_Rogue_Corvo_UBC prefab.");
            Assert.AreEqual("Player", prefab.tag);

            var anim = prefab.GetComponentInChildren<Animator>();
            Assert.IsNotNull(anim, "Animator missing on Hero_Rogue_Corvo_UBC.");
            Assert.IsNotNull(anim.avatar, "Avatar missing.");
            Assert.IsTrue(anim.avatar.isValid && anim.avatar.isHuman, "Corvo avatar must be valid Humanoid.");

            var ctrl = anim.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(ctrl, "AnimatorController missing on Hero_Rogue_Corvo_UBC.");
            Assert.IsTrue(File.Exists(CorvoCtrlPath));

            var sm = ctrl.layers[0].stateMachine;
            bool hasIdle = false, hasAttack = false;
            foreach (var st in sm.states)
            {
                if (st.state.name == "Idle" && st.state.motion != null) hasIdle = true;
                if (st.state.name == "Attack" && st.state.motion != null) hasAttack = true;
            }
            Assert.IsTrue(hasIdle, "Idle state missing valid motion.");
            Assert.IsTrue(hasAttack, "Attack state missing valid motion.");

            var smrs = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.IsTrue(smrs.Length >= 8, "Expected 8 Corvo skinned mesh parts.");
            int totalTris = 0;
            Bounds bounds = default;
            bool hasBounds = false;
            foreach (var smr in smrs)
            {
                Assert.IsNotNull(smr.sharedMesh);
                totalTris += smr.sharedMesh.triangles.Length / 3;
                if (!hasBounds) { bounds = smr.bounds; hasBounds = true; }
                else bounds.Encapsulate(smr.bounds);
            }
            Assert.Greater(totalTris, 3000);
            Assert.LessOrEqual(totalTris, 9000, $"Corvo tris ({totalTris}) exceeded 9,000 cap.");
            Assert.That(bounds.size.y, Is.InRange(1.4f, 2.3f), $"Unexpected height {bounds.size.y}");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(CorvoMatPath);
            Assert.IsNotNull(mat);
            Assert.IsNotNull(mat.GetTexture("_BaseMap"), "M_Rogue_Corvo _BaseMap missing.");
            Assert.LessOrEqual(mat.GetFloat("_Smoothness"), 0.05f, "M_Rogue_Corvo must be matte.");

            Transform daggerL = prefab.transform.Find("Visuals/Rogue_Corvo/Corvo_Rig/hips/spine/chest/upperchest/shoulder_l/upperarm_l/lowerarm_l/hand_l/Dagger_L")
                                ?? FindDeep(prefab.transform, "Dagger_L");
            Transform daggerR = FindDeep(prefab.transform, "Dagger_R");
            Assert.IsNotNull(daggerL, "Left hand Dagger_L missing.");
            Assert.IsNotNull(daggerR, "Right hand Dagger_R missing.");
        }

        [Test]
        public void AllEightQuestAndRewardProps_AreValidAssetLibraryPrefabs()
        {
            foreach (string path in ExpectedPropPrefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, "Missing prop prefab: " + path);

                var mfs = prefab.GetComponentsInChildren<MeshFilter>(true);
                Assert.IsTrue(mfs.Length >= 1, "No MeshFilter on " + path);
                int tris = 0;
                foreach (var mf in mfs)
                {
                    Assert.IsNotNull(mf.sharedMesh, "Null sharedMesh on " + path);
                    tris += mf.sharedMesh.triangles.Length / 3;
                }
                Assert.Greater(tris, 20, "Unexpectedly low triangle count on " + path);

                var mrs = prefab.GetComponentsInChildren<MeshRenderer>(true);
                Assert.IsTrue(mrs.Length >= 1, "No MeshRenderer on " + path);
                Bounds total = default;
                bool hasBounds = false;
                foreach (var mr in mrs)
                {
                    Assert.IsTrue(mr.sharedMaterials.Length >= 1);
                    foreach (var m in mr.sharedMaterials)
                    {
                        Assert.IsNotNull(m, "Null material on " + path);
                        Assert.AreNotEqual("Hidden/InternalErrorShader", m.shader.name, "Broken shader on " + path);
                    }
                    if (!hasBounds) { total = mr.bounds; hasBounds = true; }
                    else total.Encapsulate(mr.bounds);
                }
                Assert.Greater(total.size.magnitude, 0.05f, "Degenerate bounds on " + path);
            }
        }

        private static Transform FindDeep(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDeep(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
