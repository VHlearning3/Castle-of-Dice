using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Vesper Hale (new warlock model 2026-12-07: Vili's Tripo sculpt baked high to low, rigged in Blender on the UBC
    /// Superhero_Female skeleton) dropped in over the old Vesper files: <c>Warlock_Vesper.fbx</c> keeps its GUID, rig name
    /// (Vesper_Rig) and material, so <c>PlayerHero</c> (Warlock_Model) and <c>Hero_Warlock_Vesper</c> keep their references.
    /// The body is now one mesh (Vesper_Body). This re-reads the Humanoid mapping from the new skeleton, gives the material
    /// the baked normal map and mounts her own chained tome (Vesper_Tome.fbx) in the left hand; the library tome in the
    /// right hand is switched off. Not a menu builder: batch
    /// <c>-executeMethod CastleOfTheD20.Editor.WarlockVesperModelSetup.Setup</c>. Safe to rerun.
    /// Source: D:\Claude blender work\Standard templates 3d\Warlock (scripts/p9_unity_export.py).
    /// </summary>
    public static class WarlockVesperModelSetup
    {
        public const string Dir = "Assets/Characters/Heroes/Warlock_Vesper";
        public const string Fbx = Dir + "/Warlock_Vesper.fbx";
        public const string Tex = Dir + "/Vesper_Atlas_2k.png";
        public const string Nrm = Dir + "/Vesper_Normal_2k.png";
        public const string Mat = Dir + "/M_Warlock_Vesper.mat";
        public const string HeroPrefab = "Assets/PREFABS/Players/Hero_Warlock_Vesper.prefab";
        public const string TomeFbx = Dir + "/Vesper_Tome.fbx";
        public const string TomePrefab = Dir + "/Vesper_Tome.prefab";
        public const string TomeTex = Dir + "/Vesper_Tome_Atlas.png";
        public const string TomeMat = Dir + "/M_Vesper_Tome.mat";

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

            var mat = (Material)Call("CreateOrUpdateHeroMaterial", Mat, "M_Warlock_Vesper", Tex);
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
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Warlock_Vesper", mat);
            AssetDatabase.SaveAssets();

            // Report what the prefabs now hold.
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var smrs = fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int tris = smrs.Sum(s => s.sharedMesh.triangles.Length / 3);
            Transform head = fbx.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
            Debug.Log($"[WarlockVesperModelSetup] avatar human={avatar.isHuman} valid={avatar.isValid} renderers={smrs.Length} tris={tris} " +
                      $"headY={head.position.y:0.000} mats={string.Join(",", smrs.SelectMany(s => s.sharedMaterials).Select(m => m ? m.name : "null"))}");
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            Transform bow = hero.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Book_02"));
            Debug.Log("[WarlockVesperModelSetup] library tome parent in Hero_Warlock_Vesper: " + (bow ? bow.parent.name : "MISSING") +
                      " missing scripts/refs: " + hero.GetComponentsInChildren<Animator>(true).Count(a => a.avatar == null));
            if (bow == null) throw new Exception("The library tome lost its hand mount.");

            // Her own chained tome is a separate mesh (Vesper_Tome.fbx, own small texture). Its vertices are in the same
            // T-pose space as the body, so it is placed like Vesper_Body under the model root and then parented to hand_l
            // with the world pose kept. The library tome is switched off (kept as an inactive child: nothing loses a reference).
            Call("ConfigureTexture", TomeTex);
            var tomeMat = (Material)Call("CreateOrUpdateHeroMaterial", TomeMat, "M_Vesper_Tome", TomeTex);
            var mm = AssetImporter.GetAtPath(TomeFbx) as ModelImporter;
            if (mm == null) throw new Exception("Missing FBX: " + TomeFbx);
            mm.globalScale = mi.globalScale; mm.useFileScale = mi.useFileScale;
            mm.animationType = ModelImporterAnimationType.None; mm.importAnimation = false;
            mm.materialImportMode = ModelImporterMaterialImportMode.None;
            mm.isReadable = false;
            mm.SaveAndReimport();
            GameObject tomeTmp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TomeFbx));
            foreach (MeshRenderer r in tomeTmp.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = tomeMat;
            PrefabUtility.UnpackPrefabInstance(tomeTmp, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            tomeTmp.name = "Vesper_Tome";
            GameObject tomePrefab = PrefabUtility.SaveAsPrefabAsset(tomeTmp, TomePrefab);
            UnityEngine.Object.DestroyImmediate(tomeTmp);

            foreach (string path in new[] { HeroPrefab, "Assets/PREFABS/Players/PlayerHero.prefab" })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Transform rigT = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Vesper_Rig");
                Transform model = rigT.parent;
                Transform bodyT = model.Find("Vesper_Body");
                Transform handL = rigT.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_l");
                foreach (Transform old in handL.Cast<Transform>().Where(t => t.name == "Vesper_Tome").ToList())
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var tome = (GameObject)PrefabUtility.InstantiatePrefab(tomePrefab, model);
                tome.name = "Vesper_Tome";
                tome.transform.localPosition = bodyT.localPosition;
                tome.transform.localRotation = bodyT.localRotation;
                tome.transform.localScale = bodyT.localScale;
                tome.transform.SetParent(handL, true);
                int off = 0;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Book_02_ArcaneTome") || t.parent == null || !t.parent.name.StartsWith("hand_")) continue;
                    Transform up = t;
                    bool vesper = false;
                    while (up != null) { if (up.name == "Vesper_Rig") vesper = true; up = up.parent; }
                    if (!vesper) continue;
                    if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
                    off++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                Debug.Log("[WarlockVesperModelSetup] library tome switched off in " + path + ": " + off);
                if (off != 1) throw new Exception("Expected exactly one library tome under Vesper's hand in " + path + ", found " + off);
            }
        }
    }
}
