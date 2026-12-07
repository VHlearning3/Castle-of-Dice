using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Ranger elf (new model 2026-12-07, built in Blender on the UBC Superhero_Female skeleton) dropped in over
    /// Kestrel Thornwood's files: <c>Ranger_Kestrel.fbx</c> keeps its GUID, rig name (Kestrel_Rig) and material slot,
    /// so <c>PlayerHero</c> (Ranger_Model) and <c>Hero_Ranger_Kestrel</c> keep every reference, also the bow in the hand.
    /// This re-reads the Humanoid mapping from the new skeleton (the old description belonged to the old body) and gives
    /// the material the baked normal map. Not a menu builder: batch
    /// <c>-executeMethod CastleOfTheD20.Editor.RangerElfModelSetup.Setup</c>. Safe to rerun.
    /// Source: D:\Claude blender work\Standard templates 3d\Claude Ranger Elf model (scripts/p9_unity_export.py).
    /// </summary>
    public static class RangerElfModelSetup
    {
        public const string Dir = "Assets/Characters/Heroes/Ranger_Kestrel";
        public const string Fbx = Dir + "/Ranger_Kestrel.fbx";
        public const string Tex = Dir + "/Kestrel_Atlas_2k.png";
        public const string Nrm = Dir + "/Kestrel_Normal_2k.png";
        public const string Mat = Dir + "/M_Ranger_Kestrel.mat";
        public const string HeroPrefab = "Assets/PREFABS/Players/Hero_Ranger_Kestrel.prefab";

        private static object Call(string name, params object[] args)
        {
            var m = typeof(HeroImportSetup).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
            if (m == null) throw new MissingMethodException("HeroImportSetup." + name);
            return m.Invoke(null, args);
        }

        public static void Setup()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Call("ConfigureTexture", Tex);

            var ti = AssetImporter.GetAtPath(Nrm) as TextureImporter;
            if (ti == null) throw new Exception("Missing texture: " + Nrm);
            ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();

            var mat = (Material)Call("CreateOrUpdateHeroMaterial", Mat, "M_Ranger_Kestrel", Tex);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(Nrm);
            if (n == null) throw new Exception("Failed to load normal map: " + Nrm);
            mat.SetTexture("_BumpMap", n);
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);

            // The stored human description (bone rest transforms) is the old body's: clear it so Unity maps the new skeleton.
            var mi = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (mi == null) throw new Exception("Missing FBX: " + Fbx);
            mi.humanDescription = new HumanDescription
            {
                human = new HumanBone[0], skeleton = new SkeletonBone[0],
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
            mi.SaveAndReimport();
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Ranger_Kestrel", mat);
            AssetDatabase.SaveAssets();

            // Report what the prefabs now hold.
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var smrs = fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int tris = smrs.Sum(s => s.sharedMesh.triangles.Length / 3);
            Transform head = fbx.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
            Debug.Log($"[RangerElfModelSetup] avatar human={avatar.isHuman} valid={avatar.isValid} renderers={smrs.Length} tris={tris} " +
                      $"headY={head.position.y:0.000} mats={string.Join(",", smrs.SelectMany(s => s.sharedMaterials).Select(m => m ? m.name : "null"))}");
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            Transform bow = hero.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Bow_"));
            Debug.Log("[RangerElfModelSetup] bow parent in Hero_Ranger_Kestrel: " + (bow ? bow.parent.name : "MISSING") +
                      " missing scripts/refs: " + hero.GetComponentsInChildren<Animator>(true).Count(a => a.avatar == null));
            if (bow == null) throw new Exception("The bow lost its hand mount.");
        }
    }
}
