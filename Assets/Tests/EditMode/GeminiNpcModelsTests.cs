using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    public class GeminiNpcModelsTests
    {
        private sealed class Spec
        {
            public string Name;
            public string TargetPrefab;
            public string StandaloneOverride;
            public int MinTris;
            public int MaxTris;
        }

        // Characters are appended here sequentially as each model is built and verified (1..16).
        private static readonly Spec[] CompletedSpecs =
        {
            new Spec { Name = "PrisonerA", TargetPrefab = "Assets/PREFABS/Characters/NewZones/Visual_PrisonerA.prefab", MinTris = 2500, MaxTris = 3500 },
            new Spec { Name = "PrisonerB", TargetPrefab = "Assets/PREFABS/Characters/NewZones/Visual_PrisonerB.prefab", MinTris = 2500, MaxTris = 3500 },
            new Spec { Name = "PatronFarmer", TargetPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Farmer.prefab", MinTris = 3000, MaxTris = 4000 },
            new Spec { Name = "PatronElder", TargetPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Elder.prefab", MinTris = 3000, MaxTris = 4000 },
            new Spec { Name = "PatronSellsword", TargetPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Sellsword.prefab", MinTris = 3000, MaxTris = 5000 },
            new Spec { Name = "PatronLass", TargetPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Lass.prefab", MinTris = 3000, MaxTris = 4000 },
            new Spec { Name = "Baldur", TargetPrefab = "Assets/PREFABS/NPCs/NPC_Baldur_Smith.prefab", MinTris = 3000, MaxTris = 5000 },
            new Spec { Name = "Barnaby", TargetPrefab = "Assets/PREFABS/NPCs/NPC_Barnaby_3dmodel.prefab", MinTris = 3000, MaxTris = 4000 },
            new Spec { Name = "Othelia", TargetPrefab = "Assets/PREFABS/NPCs/NPC_Othelia_3dmodel.prefab", MinTris = 3000, MaxTris = 4000 },
            new Spec { Name = "Mirabel", TargetPrefab = "Assets/PREFABS/NPCs/NPC_Mirabel_3dmodel.prefab", MinTris = 3000, MaxTris = 4000 },
            new Spec { Name = "Tilda", TargetPrefab = "Assets/Resources/VargraveCharacters/Visual_Tilda.prefab", MinTris = 3000, MaxTris = 4000 },
            new Spec { Name = "GrannyBramble", TargetPrefab = "Assets/PREFABS/Characters/NewZones/Visual_GrannyBramble.prefab", MinTris = 4000, MaxTris = 5000 },
            new Spec { Name = "Elowen", TargetPrefab = "Assets/PREFABS/Characters/NewZones/Visual_Elowen.prefab", MinTris = 4000, MaxTris = 5000 },
            new Spec { Name = "ElfWaitress", TargetPrefab = "Assets/PREFABS/NPCs/NPC_Elf_Waitress.prefab", MinTris = 3500, MaxTris = 5000 },
            new Spec { Name = "BlondeElf", TargetPrefab = "Assets/Characters/BlondeElf/BlondeElf.prefab", StandaloneOverride = "Assets/Characters/BlondeElf/BlondeElf.prefab", MinTris = 4000, MaxTris = 5500 },
            new Spec { Name = "MirrorTwin", TargetPrefab = "Assets/Characters/MirrorTwin/MirrorTwin.prefab", StandaloneOverride = "Assets/Characters/MirrorTwin/MirrorTwin.prefab", MinTris = 6000, MaxTris = 8000 },
        };

        private static int CountTris(GameObject go)
        {
            int t = 0;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null) t += smr.sharedMesh.triangles.Length / 3;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) t += mf.sharedMesh.triangles.Length / 3;
            return t;
        }

        [Test]
        public void Gemini_CompletedNpcs_MeetBudgetRigAndMaterialStandards()
        {
            if (CompletedSpecs.Length == 0)
            {
                Assert.Pass("No Gemini NPCs registered yet.");
                return;
            }

            foreach (var spec in CompletedSpecs)
            {
                string standalonePath = !string.IsNullOrEmpty(spec.StandaloneOverride)
                    ? spec.StandaloneOverride
                    : $"Assets/Characters/NPC_UBC/{spec.Name}/NPC_{spec.Name}.prefab";
                var standalone = AssetDatabase.LoadAssetAtPath<GameObject>(standalonePath);
                Assert.IsNotNull(standalone, $"Missing standalone prefab: {standalonePath}");

                int tris = CountTris(standalone);
                Assert.GreaterOrEqual(tris, spec.MinTris, $"{spec.Name} tris {tris} below min {spec.MinTris}.");
                Assert.LessOrEqual(tris, spec.MaxTris, $"{spec.Name} tris {tris} above max {spec.MaxTris}.");

                var anim = standalone.GetComponentInChildren<Animator>();
                Assert.IsNotNull(anim, $"{spec.Name} missing Animator.");
                Assert.IsNotNull(anim.avatar, $"{spec.Name} missing Avatar.");
                Assert.IsTrue(anim.avatar.isValid && anim.avatar.isHuman, $"{spec.Name} must be valid Humanoid.");
                Assert.IsNotNull(anim.runtimeAnimatorController, $"{spec.Name} missing AnimatorController.");

                foreach (var r in standalone.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer || r is SkinnedMeshRenderer) ||
                        r.name.Contains("Sword") || r.name.Contains("Hammer") || r.name.Contains("Potion") || r.name.Contains("Trident"))
                        continue;
                    var mat = r.sharedMaterial;
                    Assert.IsNotNull(mat, $"{spec.Name} renderer {r.name} missing material.");
                    var tex = mat.GetTexture("_BaseMap");
                    Assert.IsNotNull(tex, $"{spec.Name} material {mat.name} missing _BaseMap texture.");
                }

                if (!string.IsNullOrEmpty(spec.TargetPrefab))
                {
                    Assert.IsTrue(File.Exists(spec.TargetPrefab), $"Missing target prefab {spec.TargetPrefab}");
                    var target = AssetDatabase.LoadAssetAtPath<GameObject>(spec.TargetPrefab);
                    Assert.IsNotNull(target, $"Failed to load target prefab {spec.TargetPrefab}");
                    var tAnim = target.GetComponentInChildren<Animator>();
                    Assert.IsNotNull(tAnim, $"{spec.TargetPrefab} missing Animator after swap.");
                    Assert.IsTrue(tAnim.avatar != null && tAnim.avatar.isValid && tAnim.avatar.isHuman,
                        $"{spec.TargetPrefab} must have valid Humanoid Avatar after swap.");
                    Assert.IsNotNull(tAnim.runtimeAnimatorController, $"{spec.TargetPrefab} missing AnimatorController after swap.");
                }
            }
        }
    }
}
