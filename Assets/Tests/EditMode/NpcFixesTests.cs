using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>Vili's NPC bugs 2026-11-30: cone hands, trays on edge, a villager vanishing behind the camera cut-away.</summary>
    public class NpcFixesTests
    {
        private const string WaitressPrefab = "Assets/PREFABS/NPCs/NPC_Elf_Waitress.prefab";

        [Test]
        public void CameraCutAway_TreatsSkinnedMeshesAsCharacters()
        {
            var person = new GameObject("Person");
            var wall = new GameObject("Wall");
            try
            {
                Renderer skinned = person.AddComponent<SkinnedMeshRenderer>();
                Renderer mesh = wall.AddComponent<MeshRenderer>();
                Assert.IsTrue(CameraFollow.IsCharacter(new[] { skinned }));
                Assert.IsFalse(CameraFollow.IsCharacter(new[] { mesh }));
                Assert.IsFalse(CameraFollow.IsCharacter(null));
            }
            finally
            {
                Object.DestroyImmediate(person);
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void TrayLeveler_FindsTheTraysNormal()
        {
            Assert.AreEqual(Vector3.up, TrayLeveler.ThinnestAxis(new Vector3(0.5f, 0.05f, 0.5f)));
            Assert.AreEqual(Vector3.forward, TrayLeveler.ThinnestAxis(new Vector3(0.5f, 0.5f, 0.04f)));
            Assert.AreEqual(Vector3.right, TrayLeveler.ThinnestAxis(new Vector3(0.03f, 0.5f, 0.5f)));
        }

        [Test]
        public void Waitress_BothTraysAreKeptLevel()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WaitressPrefab);
            Assert.IsNotNull(prefab);
            int trays = 0;
            foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Tray_")) continue;
                trays++;
                Assert.IsNotNull(t.GetComponent<TrayLeveler>(), t.name + " has no TrayLeveler");
            }
            Assert.AreEqual(2, trays);
        }

        [TestCase("Assets/Characters/NPC_UBC/ElfWaitress/ElfWaitress.fbx")]
        [TestCase("Assets/Characters/BlondeElf/BlondeElf.fbx")]
        public void ElfModels_HaveFingers(string fbx)
        {
            // Cone hands (hand decimate 0.35/0.42) kept about a dozen vertices beyond the wrist; real fingers keep far more
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            Assert.IsNotNull(model, fbx);
            var smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsNotNull(smr);
            int hand = System.Array.FindIndex(smr.bones, b => b != null && b.name == "hand_l");
            Assert.GreaterOrEqual(hand, 0);

            int fingerVerts = 0;
            BoneWeight[] weights = smr.sharedMesh.boneWeights;
            for (int i = 0; i < weights.Length; i++)
            {
                string bone = smr.bones[weights[i].boneIndex0] != null ? smr.bones[weights[i].boneIndex0].name : "";
                if (bone.EndsWith("_l") && (bone.StartsWith("index") || bone.StartsWith("middle") || bone.StartsWith("ring")
                    || bone.StartsWith("pinky") || bone.StartsWith("thumb"))) fingerVerts++;
            }
            Assert.Greater(fingerVerts, 60, fbx + " left hand has only " + fingerVerts + " finger vertices");
        }
    }
}
