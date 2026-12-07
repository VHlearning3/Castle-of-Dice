using System;
using System.Linq;
using System.Reflection;
using CastleOfTheD20.Combat;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Vili 2026-12-07: the barbarian hero (Grisa's slot) plays as the Orc Warrior, his Tripo sculpt baked high to low
    /// and rigged in Blender on the UBC SuperHero_Male skeleton. Imports <c>Orc_Warrior.fbx</c> (Humanoid, one mesh
    /// OrcWarrior_Body, baked colour + normal map), builds <c>Orc_Warrior_Axe.prefab</c> (same atlas as the body) and
    /// replaces PlayerHero's Barbarian_Model with the new model on the barbarian hero controller, at the height the
    /// slot had. The axe FBX is in the body's T-pose space, so it is placed like the body and then parented to hand_r
    /// with the world pose kept. Not a menu builder: it edits only that one child of PlayerHero.prefab. Batch
    /// <c>-executeMethod CastleOfTheD20.Editor.OrcWarriorHeroSetup.Setup</c>. Safe to rerun after a new export.
    /// Source: D:\Claude blender work\Standard templates 3d\claude ork model\tripo (scripts/p9_unity_export.py).
    /// </summary>
    public static class OrcWarriorHeroSetup
    {
        public const string Dir = "Assets/Characters/Orc_Warrior";
        public const string Fbx = Dir + "/Orc_Warrior.fbx";
        public const string Tex = Dir + "/Orc_Warrior_Atlas_2k.png";
        public const string Nrm = Dir + "/Orc_Warrior_Normal_2k.png";
        public const string Mat = Dir + "/M_Orc_Warrior.mat";
        public const string AxeFbx = Dir + "/Orc_Warrior_Axe.fbx";
        public const string AxePrefab = Dir + "/Orc_Warrior_Axe.prefab";
        public const string AxeName = "Orc_Warrior_Axe";
        public const string PlayerHeroPath = "Assets/PREFABS/Players/PlayerHero.prefab";
        public const string ChildName = "Barbarian_Model";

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

            var mat = (Material)Call("CreateOrUpdateHeroMaterial", Mat, "M_Orc_Warrior", Tex);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(Nrm);
            if (n == null) throw new Exception("Failed to load normal map: " + Nrm);
            mat.SetTexture("_BumpMap", n);
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);

            var mi = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (mi == null) throw new Exception("Missing FBX: " + Fbx);
            // a new export can move bones: let Unity map the skeleton again
            mi.humanDescription = new HumanDescription
            {
                human = new HumanBone[0], skeleton = new SkeletonBone[0],
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
            mi.SaveAndReimport();
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Orc_Warrior", mat);
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new Exception("Orc_Warrior did not import as a valid Humanoid.");
            mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);

            var mm = AssetImporter.GetAtPath(AxeFbx) as ModelImporter;
            if (mm == null) throw new Exception("Missing FBX: " + AxeFbx);
            mm.globalScale = mi.globalScale; mm.useFileScale = mi.useFileScale;
            mm.animationType = ModelImporterAnimationType.None; mm.importAnimation = false;
            mm.materialImportMode = ModelImporterMaterialImportMode.None;
            mm.isReadable = false;
            mm.SaveAndReimport();
            GameObject axeTmp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AxeFbx));
            foreach (MeshRenderer r in axeTmp.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = mat;
            PrefabUtility.UnpackPrefabInstance(axeTmp, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            axeTmp.name = AxeName;
            GameObject axePrefab = PrefabUtility.SaveAsPrefabAsset(axeTmp, AxePrefab);
            UnityEngine.Object.DestroyImmediate(axeTmp);
            AssetDatabase.SaveAssets();

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            int tris = fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true).Sum(s => s.sharedMesh.triangles.Length / 3);
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerHeroPath);
            try
            {
                Transform old = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ChildName);
                if (old == null) throw new Exception("No " + ChildName + " in PlayerHero.");
                Transform orc;
                bool already = PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) is GameObject src && AssetDatabase.GetAssetPath(src) == Fbx;
                float scale;
                if (already)
                {
                    orc = old;
                    scale = orc.localScale.x;
                }
                else
                {
                    Animator oldAnim = old.GetComponentInChildren<Animator>(true);
                    if (oldAnim == null || oldAnim.runtimeAnimatorController == null) throw new Exception("The old Barbarian_Model has no controller.");
                    float oldHeight = Height(old);
                    GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(fbx, old.parent);
                    go.name = ChildName;
                    orc = go.transform;
                    orc.SetSiblingIndex(old.GetSiblingIndex());
                    orc.localPosition = old.localPosition;
                    orc.localRotation = old.localRotation;      // both are UBC exports: same bind-pose facing
                    orc.localScale = Vector3.one;
                    Animator a = go.GetComponent<Animator>();
                    if (a == null) a = go.AddComponent<Animator>();
                    a.avatar = avatar;
                    a.runtimeAnimatorController = oldAnim.runtimeAnimatorController;
                    a.applyRootMotion = oldAnim.applyRootMotion;
                    a.cullingMode = oldAnim.cullingMode;
                    float h = Height(orc);
                    if (h < 0.01f || oldHeight < 0.01f) throw new Exception($"Could not measure heights (old {oldHeight}, new {h}).");
                    scale = oldHeight / h;
                    orc.localScale = Vector3.one * scale;
                    int swapped = 0;
                    foreach (HeroClassModels hcm in root.GetComponentsInChildren<HeroClassModels>(true))
                    {
                        SerializedObject so = new SerializedObject(hcm);
                        SerializedProperty it = so.GetIterator();
                        while (it.Next(true))
                            if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == old.gameObject)
                            {
                                it.objectReferenceValue = go;
                                swapped++;
                            }
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    go.SetActive(old.gameObject.activeSelf);
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                    Debug.Log($"[OrcWarriorHeroSetup] swapped in: old head height {oldHeight:0.000}, scale {scale:0.000}, HeroClassModels refs {swapped}");
                    if (swapped < 1) throw new Exception("HeroClassModels did not reference the old Barbarian_Model.");
                }

                Transform body = orc.Find("OrcWarrior_Body");
                Transform hand = orc.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_r");
                if (body == null) throw new Exception("OrcWarrior_Body is not a direct child of the model root.");
                foreach (Transform t in hand.Cast<Transform>().Where(t => t.name == AxeName).ToList())
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                GameObject axe = (GameObject)PrefabUtility.InstantiatePrefab(axePrefab, orc);
                axe.name = AxeName;
                axe.transform.localPosition = body.localPosition;
                axe.transform.localRotation = body.localRotation;
                axe.transform.localScale = body.localScale;
                axe.transform.SetParent(hand, true);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerHeroPath);
                Debug.Log($"[OrcWarriorHeroSetup] done: tris {tris}, avatar human={avatar.isHuman}, model scale {scale:0.000}, " +
                          $"axe local pos {axe.transform.localPosition} rot {axe.transform.localEulerAngles}, already={already}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Height from the model root to the head bone, so weapons and hair do not count.</summary>
        private static float Height(Transform model)
        {
            Transform head = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Head" || t.name == "head");
            return head == null ? 0f : head.position.y - model.position.y;
        }
    }
}
