using System;
using System.Linq;
using System.Reflection;
using System.Text;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Scholar Elisa's model of 2026-12-07: Vili's Tripo sculpt baked high to low on the UBC skeleton
    /// (D:\Claude blender work\Standard templates 3d\Gemini Mage model\tripo). Not a menu builder: batch
    /// <c>-executeMethod CastleOfTheD20.Editor.MageTripoModelSetup.Inspect / Setup</c>.
    /// </summary>
    public static class MageTripoModelSetup
    {
        public const string PlayerHero = "Assets/PREFABS/Players/PlayerHero.prefab";
        public const string ModelChild = "Mage_Model";

        public const string Dir = "Assets/Characters/Player_mage_tripo";
        public const string Fbx = Dir + "/Mage_Elisa_Tripo.fbx";
        public const string BodyMat = Dir + "/M_Elisa_Tripo_Body.mat";
        public const string FaceMat = Dir + "/M_Elisa_Tripo_Face.mat";
        public const string Controller = "Assets/Characters/Animators/Hero_Mage_Elisa_Web_Animator.controller";
        public const string LegacyPrefab = LegacyHeroModels.Folder + "/Legacy_Elisa_Web.prefab";
        private const string MountsPath = "Assets/Resources/HeroWeaponMounts.asset";

        /// <summary>Hollow of the right fist relative to the head of hand_r in the rest pose, model space (x right, y up, z forward),
        /// from tripo/scripts/g2_fist.py (grip_centre) and the rig (hand_r head).</summary>
        public static readonly Vector3 GripFromHand = new Vector3(0.0464f, -0.0260f, -0.0116f);

        private static object Call(string name, params object[] args)
        {
            var m = typeof(HeroImportSetup).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
            if (m == null) throw new MissingMethodException("HeroImportSetup." + name);
            return m.Invoke(null, args);
        }

        private static Material MakeMaterial(string matPath, string tex, string nrm, int size)
        {
            Call("ConfigureTexture", tex);
            var ti = AssetImporter.GetAtPath(nrm) as TextureImporter;
            if (ti == null) throw new Exception("Missing texture: " + nrm);
            ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = size;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
            var mat = (Material)Call("CreateOrUpdateHeroMaterial", matPath, System.IO.Path.GetFileNameWithoutExtension(matPath), tex);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrm));
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 1. Freezes the model PlayerHero holds now (Gemini's web model, staff in hand) as Legacy_Elisa_Web.prefab.
        /// 2. Imports the Tripo model (Humanoid, two materials).
        /// 3. Swaps it in as PlayerHero/Visuals/Mage_Model with the same place, scale, controller and settings.
        /// 4. Moves the mage's staff mount sideways so the staff runs through the hollow of the new fist.
        /// Safe to rerun.
        /// </summary>
        public static void Setup()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            var sb = new StringBuilder("[MageTripo] setup\n");

            // ---- 1. legacy copy of the current model (only while PlayerHero still holds it) ----
            GameObject heroAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHero);
            HeroWeaponMountsSO mounts = AssetDatabase.LoadAssetAtPath<HeroWeaponMountsSO>(MountsPath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LegacyPrefab) == null)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(heroAsset);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                Transform old = inst.GetComponentsInChildren<Transform>(true).First(t => t.name == ModelChild);
                string src = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject));
                if (src == Fbx) throw new Exception("PlayerHero already holds the Tripo model and there is no legacy copy of the web model.");
                old.SetParent(null, true);
                old.position = Vector3.zero;
                old.gameObject.SetActive(true);
                mounts.AttachTo(old.gameObject, CharacterClassType.Mage);
                old.name = "Legacy_Elisa_Web";
                PrefabUtility.SaveAsPrefabAsset(old.gameObject, LegacyPrefab, out bool ok);
                sb.AppendLine($"legacy {LegacyPrefab} from {src}: {(ok ? "ok" : "FAILED")}");
                UnityEngine.Object.DestroyImmediate(old.gameObject);
                UnityEngine.Object.DestroyImmediate(inst);
                if (!ok) throw new Exception("Could not save " + LegacyPrefab);
            }
            else sb.AppendLine("legacy copy exists, kept");

            // ---- 2. import ----
            Material body = MakeMaterial(BodyMat, Dir + "/Elisa_Tripo_Atlas_2k.png", Dir + "/Elisa_Tripo_Normal_2k.png", 2048);
            Material face = MakeMaterial(FaceMat, Dir + "/Elisa_Tripo_Face_1k.png", Dir + "/Elisa_Tripo_Face_Normal_1k.png", 1024);
            var mi = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (mi == null) throw new Exception("Missing FBX: " + Fbx);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Elisa_Tripo_Face"), face);
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Elisa_Tripo_Body", body);
            AssetDatabase.SaveAssets();
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            SkinnedMeshRenderer fs = fbx.GetComponentInChildren<SkinnedMeshRenderer>(true);
            sb.AppendLine($"avatar human {avatar.isHuman} valid {avatar.isValid} tris {fs.sharedMesh.triangles.Length / 3} mats {string.Join(",", fs.sharedMaterials.Select(m => m ? m.name : "null"))}");

            // ---- 3. swap in PlayerHero ----
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerHero);
            try
            {
                Transform old = root.GetComponentsInChildren<Transform>(true).First(t => t.name == ModelChild);
                string src = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject));
                if (src != Fbx)
                {
                    Animator oa = old.GetComponent<Animator>();
                    SkinnedMeshRenderer os = old.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    foreach (Component c in old.GetComponents<Component>())
                        if (!(c is Transform) && !(c is Animator)) throw new Exception("Unexpected component on Mage_Model: " + c.GetType().Name);
                    Transform parent = old.parent;
                    int index = old.GetSiblingIndex();
                    bool active = old.gameObject.activeSelf;
                    Vector3 lp = old.localPosition, ls = old.localScale;
                    Quaternion lr = old.localRotation;
                    int layer = os.gameObject.layer;
                    var shadows = os.shadowCastingMode;
                    bool receive = os.receiveShadows, offscreen = os.updateWhenOffscreen;
                    bool rootMotion = oa.applyRootMotion;
                    var culling = oa.cullingMode;
                    var update = oa.updateMode;
                    int rootLayer = old.gameObject.layer;
                    string tag = old.tag;
                    UnityEngine.Object.DestroyImmediate(old.gameObject);

                    GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, parent);
                    model.name = ModelChild;
                    model.transform.SetSiblingIndex(index);
                    model.transform.localPosition = lp; model.transform.localRotation = lr; model.transform.localScale = ls;
                    model.tag = tag;
                    foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = rootLayer;
                    foreach (SkinnedMeshRenderer s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        s.gameObject.layer = layer; s.shadowCastingMode = shadows; s.receiveShadows = receive; s.updateWhenOffscreen = offscreen;
                    }
                    Animator an = model.GetComponent<Animator>();
                    if (an == null) an = model.AddComponent<Animator>();
                    an.avatar = avatar;
                    an.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
                    an.applyRootMotion = rootMotion; an.cullingMode = culling; an.updateMode = update;
                    model.SetActive(active);

                    HeroClassModels hcm = root.GetComponent<HeroClassModels>();
                    var so = new SerializedObject(hcm);
                    SerializedProperty p = so.FindProperty("mageModel");
                    if (p == null) throw new Exception("HeroClassModels.mageModel not found");
                    p.objectReferenceValue = model;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, PlayerHero);
                    sb.AppendLine($"swapped {src} -> {Fbx} at index {index}, scale {ls:F4}, active {active}, layer {layer}, shadows {shadows}, culling {culling}");
                }
                else sb.AppendLine("PlayerHero already holds the Tripo model");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            // ---- 4. staff through the fist ----
            GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            try
            {
                probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Transform hand = HeroWeaponMountsSO.FindDeep(probe.transform, "hand_r");
                Vector3 grip = hand.position + probe.transform.TransformVector(GripFromHand);
                mounts.AttachTo(probe, CharacterClassType.Mage);
                HeroWeaponMountsSO.Mount mount = mounts.mounts.First(m => m.heroClass == CharacterClassType.Mage);
                Transform staff = hand.Find(mount.weaponPrefab.name);
                MeshFilter mf = staff.GetComponentsInChildren<MeshFilter>(true).OrderByDescending(f => f.sharedMesh.bounds.size.magnitude).First();
                Bounds b = mf.sharedMesh.bounds;
                Vector3 axisLocal = b.size.x > b.size.y && b.size.x > b.size.z ? Vector3.right : b.size.y > b.size.z ? Vector3.up : Vector3.forward;
                Vector3 axis = mf.transform.TransformDirection(axisLocal).normalized;
                Vector3 centre = mf.transform.TransformPoint(b.center);
                Vector3 toGrip = grip - centre;
                Vector3 perp = toGrip - axis * Vector3.Dot(toGrip, axis);
                sb.AppendLine($"hand_r {hand.position:F4} rig lossy {hand.lossyScale:F3} grip {grip:F4} staff axis (model space) {axis:F3} centre {centre:F4} off-axis {perp:F4} ({perp.magnitude:F4})");
                if (perp.magnitude > 0.0005f)
                {
                    mount.localPosition += hand.InverseTransformVector(perp);
                    EditorUtility.SetDirty(mounts);
                    AssetDatabase.SaveAssets();
                    sb.AppendLine($"mount moved to {mount.localPosition:F5}");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
            Debug.Log(sb.ToString());
        }

        public static void Inspect()
        {
            var sb = new StringBuilder("[MageTripo] inspect\n");
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerHero);
            try
            {
                Transform model = root.GetComponentsInChildren<Transform>(true).First(t => t.name == ModelChild);
                sb.AppendLine($"root scale {root.transform.localScale} model parent '{model.parent.name}' sibling {model.GetSiblingIndex()} active {model.gameObject.activeSelf}");
                sb.AppendLine($"model local pos {model.localPosition:F4} rot {model.localEulerAngles:F2} scale {model.localScale:F4} lossy {model.lossyScale:F4}");
                sb.AppendLine("prefab source: " + AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject)) +
                              " isPartOfInstance " + PrefabUtility.IsPartOfPrefabInstance(model.gameObject));
                foreach (Component c in model.GetComponents<Component>())
                    sb.AppendLine("  comp " + (c ? c.GetType().Name : "MISSING"));
                Animator an = model.GetComponentInChildren<Animator>(true);
                sb.AppendLine($"animator on '{an.name}' ctrl {AssetDatabase.GetAssetPath(an.runtimeAnimatorController)} avatar {AssetDatabase.GetAssetPath(an.avatar)} rootMotion {an.applyRootMotion} culling {an.cullingMode}");
                for (int i = 0; i < model.childCount; i++)
                {
                    Transform c = model.GetChild(i);
                    sb.AppendLine($"  child '{c.name}' active {c.gameObject.activeSelf} pos {c.localPosition:F4} rot {c.localEulerAngles:F2} scale {c.localScale:F4} comps {string.Join(",", c.GetComponents<Component>().Select(x => x.GetType().Name))}");
                }
                foreach (SkinnedMeshRenderer s in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    sb.AppendLine($"  smr '{s.name}' mesh {s.sharedMesh.name} ({AssetDatabase.GetAssetPath(s.sharedMesh)}) tris {s.sharedMesh.triangles.Length / 3} bounds {s.bounds.size:F3} mats {string.Join(",", s.sharedMaterials.Select(m => m ? m.name : "null"))} shadows {s.shadowCastingMode} layer {s.gameObject.layer} updateOffscreen {s.updateWhenOffscreen}");
                Transform head = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
                Transform hand = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_r");
                Transform low = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "lowerarm_r");
                sb.AppendLine($"head world {head.position:F4} hand_r world {hand.position:F4} forearm len {(hand.position - low.position).magnitude:F4} model world {model.position:F4}");
                sb.AppendLine("hand_r children: " + string.Join(",", hand.Cast<Transform>().Select(t => t.name)));
                // everything in PlayerHero that points into the mage model
                foreach (Component c in root.GetComponentsInChildren<Component>(true))
                {
                    if (c == null || c is Transform || c.transform.IsChildOf(model)) continue;
                    var so = new SerializedObject(c);
                    SerializedProperty p = so.GetIterator();
                    while (p.NextVisible(true))
                    {
                        if (p.propertyType != SerializedPropertyType.ObjectReference || p.objectReferenceValue == null) continue;
                        Transform t = p.objectReferenceValue is Component cc ? cc.transform : p.objectReferenceValue is GameObject g ? g.transform : null;
                        if (t != null && t.IsChildOf(model))
                            sb.AppendLine($"  ref: {c.GetType().Name} on '{c.name}' .{p.propertyPath} -> '{t.name}' ({p.objectReferenceValue.GetType().Name})");
                    }
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            HeroWeaponMountsSO mounts = AssetDatabase.LoadAssetAtPath<HeroWeaponMountsSO>("Assets/Resources/HeroWeaponMounts.asset");
            foreach (HeroWeaponMountsSO.Mount m in mounts.mounts)
                if (m.heroClass == CharacterClassType.Mage)
                    sb.AppendLine($"mount: {AssetDatabase.GetAssetPath(m.weaponPrefab)} bone {m.boneName} pos {m.localPosition:F5} rot {m.localRotation.eulerAngles:F3} scale {m.localScale:F5}");
            Debug.Log(sb.ToString());
        }
    }
}
