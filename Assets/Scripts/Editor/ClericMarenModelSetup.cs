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
        public const string MaceFbx = Dir + "/Maren_Mace.fbx";
        public const string MacePrefab = Dir + "/Maren_Mace.prefab";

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

            // Her own flanged mace is a separate mesh (Maren_Mace.fbx, same atlas and material). Its vertices are in the same
            // T-pose space as the body, so it is placed like Maren_Body under the model root and then parented to hand_r with
            // the world pose kept. The library mace is switched off (kept as an inactive child: nothing loses a reference).
            var mm = AssetImporter.GetAtPath(MaceFbx) as ModelImporter;
            if (mm == null) throw new Exception("Missing FBX: " + MaceFbx);
            mm.globalScale = mi.globalScale; mm.useFileScale = mi.useFileScale;
            mm.animationType = ModelImporterAnimationType.None; mm.importAnimation = false;
            mm.materialImportMode = ModelImporterMaterialImportMode.None;
            mm.isReadable = false;
            mm.SaveAndReimport();
            GameObject maceTmp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MaceFbx));
            foreach (MeshRenderer r in maceTmp.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = mat;
            PrefabUtility.UnpackPrefabInstance(maceTmp, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            maceTmp.name = "Maren_Mace";
            GameObject macePrefab = PrefabUtility.SaveAsPrefabAsset(maceTmp, MacePrefab);
            UnityEngine.Object.DestroyImmediate(maceTmp);

            foreach (string path in new[] { HeroPrefab, "Assets/PREFABS/Players/PlayerHero.prefab" })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Transform rigT = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Maren_Rig");
                Transform model = rigT.parent;
                Transform bodyT = model.Find("Maren_Body");
                Transform handR = rigT.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_r");
                foreach (Transform old in handR.Cast<Transform>().Where(t => t.name == "Maren_Mace").ToList())
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var mace = (GameObject)PrefabUtility.InstantiatePrefab(macePrefab, model);
                mace.name = "Maren_Mace";
                mace.transform.localPosition = bodyT.localPosition;
                mace.transform.localRotation = bodyT.localRotation;
                mace.transform.localScale = bodyT.localScale;
                mace.transform.SetParent(handR, true);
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
