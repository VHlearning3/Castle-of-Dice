using System.Linq;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>
    /// Scholar Elisa's Tripo model (2026-12-07): PlayerHero holds it as Mage_Model, one skinned mesh with a body and a
    /// face material, inside the web budget, and Gemini's web model before it is kept for the bench's compare row.
    /// </summary>
    public class MageTripoModelEditTests
    {
        private const string PlayerHero = "Assets/PREFABS/Players/PlayerHero.prefab";
        private const string Fbx = "Assets/Characters/Player_mage_tripo/Mage_Elisa_Tripo.fbx";

        [Test]
        public void PlayerHero_HoldsTheTripoModel_OneMeshTwoMaterials()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHero);
            GameObject model = prefab.GetComponent<HeroClassModels>().ModelOf(CharacterClassType.Mage);
            Assert.AreEqual("Mage_Model", model.name);
            Assert.IsFalse(model.activeSelf, "class models start switched off");
            SkinnedMeshRenderer[] smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(1, smrs.Length);
            Assert.AreEqual(Fbx, AssetDatabase.GetAssetPath(smrs[0].sharedMesh));
            CollectionAssert.AreEqual(new[] { "M_Elisa_Tripo_Body", "M_Elisa_Tripo_Face" }, smrs[0].sharedMaterials.Select(m => m.name).ToArray());
            foreach (Material m in smrs[0].sharedMaterials)
            {
                Assert.IsNotNull(m.GetTexture("_BaseMap"), m.name + " base map");
                Assert.IsNotNull(m.GetTexture("_BumpMap"), m.name + " normal map");
            }
            Assert.Less(smrs[0].sharedMesh.triangles.Length / 3, 13000, "web model budget");
            Animator an = model.GetComponent<Animator>();
            Assert.IsTrue(an.avatar != null && an.avatar.isHuman);
            Assert.AreEqual(Fbx, AssetDatabase.GetAssetPath(an.avatar));
            Assert.IsFalse(an.applyRootMotion);
        }

        [Test]
        public void TheWebModelBeforeIt_IsKeptForTheCompareRow_WithItsStaff()
        {
            GameObject legacy = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/_Legacy/Heroes/Legacy_Elisa_Web.prefab");
            Assert.IsNotNull(legacy);
            Assert.IsNotNull(legacy.GetComponentInChildren<Animator>(true).runtimeAnimatorController);
            Assert.IsTrue(legacy.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Any(s => AssetDatabase.GetAssetPath(s.sharedMesh).Contains("/Player_mage_web/")), "it is the web model");
            Assert.IsTrue(legacy.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Weapon_MageStaff"), "staff saved in the hand");
        }
    }
}
