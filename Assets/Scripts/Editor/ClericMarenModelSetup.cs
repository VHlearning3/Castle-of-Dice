using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Sister Maren (new cleric model 2026-12-07, built in Blender on the UBC Superhero_Female skeleton) dropped in over
    /// the old Maren files: <c>Cleric_Maren.fbx</c> keeps its GUID, rig name (Maren_Rig) and material slot,
    /// so <c>PlayerHero</c> (Cleric_Model) and <c>Hero_Cleric_Maren</c> keep every reference, also the mace in the hand.
    /// This re-reads the Humanoid mapping from the new skeleton (the old description belonged to the old body) and gives
    /// the material the baked normal map. Not a menu builder: batch
    /// <c>-executeMethod CastleOfTheD20.Editor.ClericMarenModelSetup.Setup</c>. Safe to rerun.
    /// Source: D:\Claude blender work\Standard templates 3d\Claude Cleric Sister Maren (scripts/p9_unity_export.py).
    /// </summary>
    public static class ClericMarenModelSetup
    {
        public const string Dir = "Assets/Characters/Heroes/Cleric_Maren";
        public const string Fbx = Dir + "/Cleric_Maren.fbx";
        public const string Tex = Dir + "/Maren_Atlas_2k.png";
        public const string Nrm = Dir + "/Maren_Normal_2k.png";
        public const string Mat = Dir + "/M_Cleric_Maren.mat";
        public const string HeroPrefab = "Assets/PREFABS/Players/Hero_Cleric_Maren.prefab";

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

            var mat = (Material)Call("CreateOrUpdateHeroMaterial", Mat, "M_Cleric_Maren", Tex);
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
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Cleric_Maren", mat);
            AssetDatabase.SaveAssets();

            // Report what the prefabs now hold.
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var smrs = fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int tris = smrs.Sum(s => s.sharedMesh.triangles.Length / 3);
            Transform head = fbx.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
            Debug.Log($"[ClericMarenModelSetup] avatar human={avatar.isHuman} valid={avatar.isValid} renderers={smrs.Length} tris={tris} " +
                      $"headY={head.position.y:0.000} mats={string.Join(",", smrs.SelectMany(s => s.sharedMaterials).Select(m => m ? m.name : "null"))}");
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            Transform bow = hero.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Hammer_"));
            Debug.Log("[ClericMarenModelSetup] mace parent in Hero_Cleric_Maren: " + (bow ? bow.parent.name : "MISSING") +
                      " missing scripts/refs: " + hero.GetComponentsInChildren<Animator>(true).Count(a => a.avatar == null));
            if (bow == null) throw new Exception("The mace lost its hand mount.");

            // The new model carries its own flanged mace (skinned to hand_r, same atlas), so the library mace is switched off
            // in both prefabs. It stays in place as an inactive child: nothing loses a reference.
            foreach (string path in new[] { HeroPrefab, "Assets/PREFABS/Players/PlayerHero.prefab" })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                int off = 0;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Hammer_04_FlangedMace") || t.parent == null || t.parent.name != "hand_r") continue;
                    Transform up = t;
                    bool maren = false;
                    while (up != null) { if (up.name == "Maren_Rig") maren = true; up = up.parent; }
                    if (!maren) continue;
                    if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
                    off++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                Debug.Log("[ClericMarenModelSetup] library mace switched off in " + path + ": " + off);
                if (off != 1) throw new Exception("Expected exactly one library mace under Maren's hand_r in " + path + ", found " + off);
            }
        }
    }
}
