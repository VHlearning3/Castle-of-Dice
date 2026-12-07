using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Wren of the Blackfen (new druid model 2026-12-07, built in Blender on the UBC Superhero_Female skeleton) dropped in over
    /// the old Wren files: <c>Druid_Wren.fbx</c> keeps its GUID, rig name (Wren_Rig) and material slot,
    /// so <c>PlayerHero</c> (Druid_Model) and <c>Hero_Druid_Wren</c> keep every reference, also the staff in the hand.
    /// This re-reads the Humanoid mapping from the new skeleton (the old description belonged to the old body) and gives
    /// the material the baked normal map. Not a menu builder: batch
    /// <c>-executeMethod CastleOfTheD20.Editor.DruidWrenModelSetup.Setup</c>. Safe to rerun.
    /// Source: D:\Claude blender work\Standard templates 3d\Druid (scripts/p9_unity_export.py).
    /// </summary>
    public static class DruidWrenModelSetup
    {
        public const string Dir = "Assets/Characters/Heroes/Druid_Wren";
        public const string Fbx = Dir + "/Druid_Wren.fbx";
        public const string Tex = Dir + "/Wren_Atlas_2k.png";
        public const string Nrm = Dir + "/Wren_Normal_2k.png";
        public const string Mat = Dir + "/M_Druid_Wren.mat";
        public const string HeroPrefab = "Assets/PREFABS/Players/Hero_Druid_Wren.prefab";
        public const string StaffFbx = Dir + "/Wren_Staff.fbx";
        public const string StaffPrefab = Dir + "/Wren_Staff.prefab";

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

            var mat = (Material)Call("CreateOrUpdateHeroMaterial", Mat, "M_Druid_Wren", Tex);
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
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Druid_Wren", mat);
            AssetDatabase.SaveAssets();

            // Report what the prefabs now hold.
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var smrs = fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int tris = smrs.Sum(s => s.sharedMesh.triangles.Length / 3);
            Transform head = fbx.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
            Debug.Log($"[DruidWrenModelSetup] avatar human={avatar.isHuman} valid={avatar.isValid} renderers={smrs.Length} tris={tris} " +
                      $"headY={head.position.y:0.000} mats={string.Join(",", smrs.SelectMany(s => s.sharedMaterials).Select(m => m ? m.name : "null"))}");
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            Transform bow = hero.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Staff_05"));
            Debug.Log("[DruidWrenModelSetup] staff parent in Hero_Druid_Wren: " + (bow ? bow.parent.name : "MISSING") +
                      " missing scripts/refs: " + hero.GetComponentsInChildren<Animator>(true).Count(a => a.avatar == null));
            if (bow == null) throw new Exception("The staff lost its hand mount.");

            // Her own antler staff is a separate mesh (Wren_Staff.fbx, same atlas and material). Its vertices are in the same
            // T-pose space as the body, so it is placed like Wren_Body under the model root and then parented to hand_l (where Wren always held her staff) with
            // the world pose kept. The library staff is switched off (kept as an inactive child: nothing loses a reference).
            var mm = AssetImporter.GetAtPath(StaffFbx) as ModelImporter;
            if (mm == null) throw new Exception("Missing FBX: " + StaffFbx);
            mm.globalScale = mi.globalScale; mm.useFileScale = mi.useFileScale;
            mm.animationType = ModelImporterAnimationType.None; mm.importAnimation = false;
            mm.materialImportMode = ModelImporterMaterialImportMode.None;
            mm.isReadable = false;
            mm.SaveAndReimport();
            GameObject staffTmp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(StaffFbx));
            foreach (MeshRenderer r in staffTmp.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = mat;
            PrefabUtility.UnpackPrefabInstance(staffTmp, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            staffTmp.name = "Wren_Staff";
            GameObject staffPrefab = PrefabUtility.SaveAsPrefabAsset(staffTmp, StaffPrefab);
            UnityEngine.Object.DestroyImmediate(staffTmp);

            foreach (string path in new[] { HeroPrefab, "Assets/PREFABS/Players/PlayerHero.prefab" })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Transform rigT = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Wren_Rig");
                Transform model = rigT.parent;
                Transform bodyT = model.Find("Wren_Body");
                Transform handR = rigT.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_l");
                foreach (Transform old in handR.Cast<Transform>().Where(t => t.name == "Wren_Staff").ToList())
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var staff = (GameObject)PrefabUtility.InstantiatePrefab(staffPrefab, model);
                staff.name = "Wren_Staff";
                staff.transform.localPosition = bodyT.localPosition;
                staff.transform.localRotation = bodyT.localRotation;
                staff.transform.localScale = bodyT.localScale;
                staff.transform.SetParent(handR, true);
                int off = 0;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Staff_05_AntlerEmerald") || t.parent == null || !t.parent.name.StartsWith("hand_")) continue;
                    Transform up = t;
                    bool wren = false;
                    while (up != null) { if (up.name == "Wren_Rig") wren = true; up = up.parent; }
                    if (!wren) continue;
                    if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
                    off++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                Debug.Log("[DruidWrenModelSetup] library staff switched off in " + path + ": " + off);
                if (off != 1) throw new Exception("Expected exactly one library staff under Wren's hand_r in " + path + ", found " + off);
            }
        }
    }
}
