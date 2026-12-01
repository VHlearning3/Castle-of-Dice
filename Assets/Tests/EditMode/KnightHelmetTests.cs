using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>
    /// Sir Roland's close helm (2026-12-01), modelled after his painted portrait: a plain mesh on the knight's
    /// head bone in PlayerHero.prefab, in the village style shader, big enough to swallow the old head.
    /// </summary>
    public class KnightHelmetTests
    {
        private const string PlayerHero = "Assets/PREFABS/Players/PlayerHero.prefab";
        private const string HelmetName = "Knight_Helmet";

        private static Transform FindHelmet(out Transform head)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHero);
            Assert.IsNotNull(prefab);
            GameObject knight = prefab.GetComponent<HeroClassModels>().ModelOf(CharacterClassType.Warrior);
            Assert.IsNotNull(knight, "PlayerHero has no knight model");
            head = null;
            foreach (Transform t in knight.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(":Head")) head = t;
            Assert.IsNotNull(head, "the knight's head bone must stay exposed");
            return head.Find(HelmetName);
        }

        [Test]
        public void Helmet_RidesOnTheHeadBone()
        {
            Transform helm = FindHelmet(out _);
            Assert.IsNotNull(helm, "Knight_Helmet must hang on the knight's head bone");
            Assert.IsTrue(helm.gameObject.activeSelf);
            Assert.AreEqual(Vector3.zero, helm.localPosition);
            Assert.AreEqual(Quaternion.identity, helm.localRotation);
            Assert.AreEqual(Vector3.one, helm.localScale);
            Assert.IsNotNull(helm.GetComponent<MeshFilter>().sharedMesh, "the helm has no mesh");
        }

        [Test]
        public void Helmet_UsesTheVillageStyleShader_WithItsPaintedMap()
        {
            Transform helm = FindHelmet(out _);
            Assert.IsNotNull(helm);
            Material mat = helm.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.IsNotNull(mat);
            Assert.AreEqual("CastleOfDice/Village Triplanar", mat.shader.name);
            Assert.IsNotNull(mat.GetTexture("_ColorMap"), "the painted colour map is missing");
            Assert.IsNotNull(mat.GetTexture("_BaseMap"), "the pack's detail swatch is missing");
            Assert.AreEqual(0f, mat.GetFloat("_RandomOffset"), "a position-seeded offset would crawl on a walking hero");
        }

        [Test]
        public void Helmet_IsLowPoly_AndCoversTheOldHead()
        {
            Transform helm = FindHelmet(out Transform head);
            Assert.IsNotNull(helm);
            Mesh mesh = helm.GetComponent<MeshFilter>().sharedMesh;
            Assert.Less(mesh.triangles.Length / 3, 1500, "the helm should stay a low-poly piece");
            Assert.AreEqual(mesh.vertexCount, mesh.uv.Length, "the helm needs UVs for its painted map");

            // The old head reaches from the head joint to the head-top joint (the joint is exposed with the bone's children
            // optimised away, so measure along the helm's own height instead): the helm must enclose the joint
            // and stand well above it.
            Bounds b = mesh.bounds;
            Assert.IsTrue(b.Contains(Vector3.zero), "the helm must sit around the head joint");
            float height = Mathf.Max(b.size.x, b.size.y, b.size.z);
            Assert.Greater(height, 0.15f, "the helm is too small to hide the old head (model units)");
            Assert.Less(height, 0.30f, "the helm is far too large (model units)");
            Assert.IsNotNull(head);
        }
    }
}
