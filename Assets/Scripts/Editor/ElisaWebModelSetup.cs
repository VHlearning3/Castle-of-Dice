using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Scholar Elisa's new model (Gemini, 2026-12-06, "Web new mage.fbx"): UBC skeleton, imported as Humanoid.
    /// Her 13 animator states keep their motion: every state of Hero_Mage_Elira_Animator (with the StaffHand fist
    /// layer on top) is sampled on the old mixamorig model through a temporary Humanoid avatar and written out as a
    /// Humanoid muscle clip, which the new model then plays through a copy of the controller. The staff moves from
    /// mixamorig:RightHand to hand_r with the same grip relative to the palm.
    /// Batch only: -executeMethod CastleOfTheD20.Editor.ElisaWebModelSetup.Inspect / Setup / ShotsAfter.
    /// Not a menu item on purpose (builders are not run from the CastleOfDice menu).
    /// </summary>
    public static class ElisaWebModelSetup
    {
        private const string Dir = "Assets/Characters/Player_mage_web";
        private const string WebFbx = Dir + "/Mage_Elisa_Web.fbx";
        private const string HighFbx = Dir + "/_tmp_HighPoly.fbx";
        private const string OldFbx = "Assets/Characters/Player_mage_new/Mage_Elisa.fbx";
        private const string TmpOldHuman = Dir + "/_tmp_OldElisaHuman.fbx";
        private const string ClipDir = Dir + "/Clips";
        private const string TexDir = Dir + "/Textures";
        private const string MatDir = Dir + "/Materials";
        private const string OldCtrlPath = "Assets/Characters/Animators/Hero_Mage_Elira_Animator.controller";
        private const string NewCtrlPath = "Assets/Characters/Animators/Hero_Mage_Elisa_Web_Animator.controller";
        private const string PlayerHeroPrefab = "Assets/PREFABS/Players/PlayerHero.prefab";
        private const string MountsPath = "Assets/Resources/HeroWeaponMounts.asset";
        private const string FistLayer = "StaffHand";
        private const string NewHandBone = "hand_r";
        private const float Rate = 30f;

        private static string ShotDir => Env("ELISA_SHOT_DIR", @"D:\Unity\_shots\2026-12-06_elisa-web");
        private static string Env(string k, string d) { string v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

        #region Inspect

        public static void Inspect()
        {
            var sb = new StringBuilder();
            foreach (string p in new[] { WebFbx, HighFbx, OldFbx }) Describe(p, sb);
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(ShotDir).FullName, "inspect.txt"), sb.ToString());
            Debug.Log("[ElisaWeb] " + sb);
        }

        private static void Describe(string path, StringBuilder sb)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) { sb.AppendLine(path + ": missing"); return; }
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            var inst = Object.Instantiate(go);
            try
            {
                sb.AppendLine($"== {path}  anim={mi.animationType} scale={mi.globalScale} useFileScale={mi.useFileScale} fileScale={mi.fileScale}");
                int tris = 0;
                var mats = new HashSet<string>();
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    int t = m != null ? m.triangles.Length / 3 : 0;
                    tris += t;
                    string mm = string.Join(",", r.sharedMaterials.Select(x => x == null ? "null" : x.name + "(" + (x.mainTexture ? x.mainTexture.name + " " + x.mainTexture.width : "-") + ")"));
                    foreach (var x in r.sharedMaterials) if (x) mats.Add(x.name);
                    sb.AppendLine($"  {r.name}: {t} tris, bones {(r is SkinnedMeshRenderer s2 ? s2.bones.Length : 0)}, mats [{mm}]");
                }
                Bounds b = new Bounds(inst.transform.position, Vector3.zero);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
                var all = inst.GetComponentsInChildren<Transform>(true);
                sb.AppendLine($"  total tris {tris}, materials {mats.Count}, transforms {all.Length}, bounds size {b.size:F3} center {b.center:F3}");
                foreach (string bn in new[] { "root", "pelvis", "Head", "hand_r", "mixamorig:Hips", "mixamorig:Head", "mixamorig:RightHand" })
                {
                    Transform t = HeroWeaponMountsSO.FindDeep(inst.transform, bn);
                    if (t != null) sb.AppendLine($"  bone {bn}: pos {t.position:F3} lossy {t.lossyScale:F3} rot {t.rotation.eulerAngles:F1}");
                }
                sb.AppendLine("  top children: " + string.Join(", ", Enumerable.Range(0, inst.transform.childCount).Select(i => inst.transform.GetChild(i).name + " s" + inst.transform.GetChild(i).localScale.x.ToString("F3") + " r" + inst.transform.GetChild(i).localEulerAngles.ToString("F0"))));
                var tex = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture>().Select(t => t.name + " " + t.width).ToArray();
                sb.AppendLine("  embedded textures: " + tex.Length + " " + string.Join(", ", tex));
            }
            finally { Object.DestroyImmediate(inst); }
        }

        /// <summary>Inspect + the "before" sheets of the current Elisa (the staff-grip review renderer).</summary>
        public static void InspectAndBefore()
        {
            Inspect();
            Environment.SetEnvironmentVariable("ELISA_SHOT_DIR", Path.Combine(ShotDir, "before"));
            ElisaStaffGripSetup.Shots();
        }

        #endregion

        #region Setup

        public static void SetupAndShots()
        {
            Setup();
            CalmIdle();
            FitStaffToGround();
            ShotsAfter();
        }

        public static void CalmIdleAndShots()
        {
            CalmIdle();
            FitStaffToGround();
            ShotsAfter();
        }

        private const float CalmUpperBody = 0.4f;   // share of the old spine / neck / head sway that stays

        /// <summary>
        /// Vili 2026-12-06: the old 12 s idle swayed the legs slowly through the skirt and cloak. The calm idle holds the
        /// legs and the body root still at the pose the staff is fitted to (half-way) and keeps 40 % of the upper-body sway;
        /// arms (the staff grip) and fingers are unchanged.
        /// </summary>
        public static void CalmIdle()
        {
            string srcPath = ClipDir + "/Elisa_Idle.anim";
            string outPath = ClipDir + "/Elisa_Idle_Calm.anim";
            var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(srcPath);
            var calm = new AnimationClip { name = "Elisa_Idle_Calm", frameRate = src.frameRate };
            float tRef = src.length * 0.5f;
            var sb = new StringBuilder();
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(src))
            {
                AnimationCurve c = AnimationUtility.GetEditorCurve(src, b);
                string n = b.propertyName;
                float refV = c.Evaluate(tRef);
                bool still = n.StartsWith("Root") || n.Contains("Leg") || n.Contains("Foot") || n.Contains("Toes");
                bool sway = n.StartsWith("Spine") || n.StartsWith("Chest") || n.StartsWith("UpperChest") || n.StartsWith("Neck") || n.StartsWith("Head");
                float min = float.MaxValue, max = float.MinValue;
                var keys = c.keys;
                for (int i = 0; i < keys.Length; i++)
                {
                    min = Mathf.Min(min, keys[i].value); max = Mathf.Max(max, keys[i].value);
                    if (still) keys[i].value = refV;
                    else if (sway) keys[i].value = refV + (keys[i].value - refV) * CalmUpperBody;
                    if (still || sway) { keys[i].inTangent = 0f; keys[i].outTangent = 0f; }
                }
                var nc = new AnimationCurve(keys);
                if (still || sway)
                    for (int i = 0; i < nc.keys.Length; i++) AnimationUtility.SetKeyLeftTangentMode(nc, i, AnimationUtility.TangentMode.ClampedAuto);
                if (still || sway)
                    for (int i = 0; i < nc.keys.Length; i++) AnimationUtility.SetKeyRightTangentMode(nc, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetEditorCurve(calm, b, nc);
                if ((still || sway) && max - min > 0.05f) sb.Append($" {n} {max - min:F2}{(still ? "->0" : "")};");
            }
            AnimationUtility.SetAnimationClipSettings(calm, AnimationUtility.GetAnimationClipSettings(src));
            AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(calm, outPath);

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(NewCtrlPath);
            AnimatorState idle = ctrl.layers[0].stateMachine.states.Select(x => x.state).First(x => x.name == "Idle");
            idle.motion = calm;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[ElisaWeb] calm idle (ranges before):" + sb);
        }

        /// <summary>
        /// The new arms are shorter for her height, so the fist sits higher in Idle than on the old model: slide the staff
        /// down through the fist until its foot touches the ground in the middle of Idle (as the old grip did).
        /// </summary>
        public static void FitStaffToGround()
        {
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHeroPrefab));
            try
            {
                hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var models = hero.GetComponent<HeroClassModels>();
                GameObject model = models.ModelOf(CharacterClassType.Mage);
                model.SetActive(true);
                var mounts = AssetDatabase.LoadAssetAtPath<HeroWeaponMountsSO>(MountsPath);
                HeroWeaponMountsSO.Mount mm = mounts.mounts.First(m => m.heroClass == CharacterClassType.Mage);
                mounts.AttachTo(model, CharacterClassType.Mage);
                Animator anim = model.GetComponentInChildren<Animator>(true);
                var ctrl = (AnimatorController)anim.runtimeAnimatorController;
                AnimationClip idle = ctrl.layers[0].stateMachine.states.Select(x => x.state).First(x => x.name == "Idle").motion as AnimationClip;
                AnimationMode.StartAnimationMode();
                try
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(anim.gameObject, idle, idle.length * 0.5f);
                    AnimationMode.EndSampling();
                    Transform hand = HeroWeaponMountsSO.FindDeep(model.transform, mm.boneName);
                    Transform staff = hand.Find(mm.weaponPrefab.name);
                    float minY = float.MaxValue;
                    foreach (var mf in staff.GetComponentsInChildren<MeshFilter>())
                        foreach (Vector3 v in mf.sharedMesh.vertices) minY = Mathf.Min(minY, mf.transform.TransformPoint(v).y);
                    float d = -minY / Mathf.Max(0.5f, staff.up.y);
                    Vector3 shift = hand.InverseTransformVector(staff.up * d);
                    mm.localPosition += shift;
                    EditorUtility.SetDirty(mounts);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[ElisaWeb] staff foot was at y {minY:F3}, slid {d:F3} along the staff -> mount pos {mm.localPosition:F4}");
                }
                finally { AnimationMode.StopAnimationMode(); }
            }
            finally { Object.DestroyImmediate(hero); }
        }

        public static void Setup()
        {
            Directory.CreateDirectory(ClipDir); Directory.CreateDirectory(TexDir); Directory.CreateDirectory(MatDir);
            Avatar newAvatar = ImportWebModel();
            Material[] mats = BuildMaterials();
            Avatar oldAvatar = TempOldHumanAvatar();
            Dictionary<string, AnimationClip> baked = BakeStates(oldAvatar);
            AnimatorController ctrl = BuildController(baked);
            SwapPrefabModel(newAvatar, ctrl, mats);
            AssetDatabase.DeleteAsset(TmpOldHuman);
            AssetDatabase.SaveAssets();
            Debug.Log("[ElisaWeb] Setup done.");
        }

        private static Avatar ImportWebModel()
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(WebFbx);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.importCameras = false; mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(WebFbx).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new Exception("Web model avatar invalid");
            return avatar;
        }

        /// <summary>Extracts the embedded textures and makes URP Lit materials (one per FBX material slot).</summary>
        private static Material[] BuildMaterials()
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(WebFbx);
            // Start from the FBX's own material names (a rerun would otherwise see the remapped ones)
            foreach (var kv in mi.GetExternalObjectMap().ToList())
                if (kv.Key.type == typeof(Material)) mi.RemoveRemap(kv.Key);
            mi.SaveAndReimport();
            if (AssetDatabase.LoadAllAssetsAtPath(WebFbx).OfType<Texture>().Any()) mi.ExtractTextures(TexDir);
            AssetDatabase.Refresh();
            var texs = AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            foreach (string t in texs)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(t);
                bool normal = t.IndexOf("Normal", StringComparison.OrdinalIgnoreCase) >= 0;
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !normal && t.IndexOf("Metal", StringComparison.OrdinalIgnoreCase) < 0 && t.IndexOf("Rough", StringComparison.OrdinalIgnoreCase) < 0;
                ti.maxTextureSize = 2048; ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(WebFbx);
            var slots = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToList();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var made = new List<Material>();
            foreach (Material src in slots)
            {
                string path = $"{MatDir}/M_Elisa_{San(src.name.Replace("M_Mage_", ""))}.mat";   // M_Elisa_WebGL_Character / _Cloak
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = lit;
                Texture baseTex = src.mainTexture ?? FindTex(texs, src.name, "BaseColor");
                mat.SetTexture("_BaseMap", baseTex); mat.SetTexture("_MainTex", baseTex);
                mat.SetColor("_BaseColor", baseTex != null ? Color.white : src.color);
                Texture n = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
                if (n == null && baseTex != null) n = FindTex(texs, baseTex.name.Replace("BaseColor", "Normal"), null);
                if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 0.6f); }
                Texture e = baseTex != null ? FindTex(texs, baseTex.name.Replace("BaseColor", "Emissive"), null) : null;
                if (e != null) { mat.SetTexture("_EmissionMap", e); mat.SetColor("_EmissionColor", Color.white); mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                mat.SetFloat("_Smoothness", 0.18f); mat.SetFloat("_Metallic", 0f);
                mat.name = Path.GetFileNameWithoutExtension(path);
                EditorUtility.SetDirty(mat);
                made.Add(mat);
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), mat);
                Debug.Log($"[ElisaWeb] material {src.name} -> {mat.name} base {(baseTex ? baseTex.name : "none")} normal {(n ? n.name : "none")} emissive {(e ? e.name : "none")}");
            }
            mi.SaveAndReimport();
            return made.ToArray();
        }

        private static Texture FindTex(List<string> texs, string name, string suffix)
        {
            string key = San(name.StartsWith("M_") ? name.Substring(2) : name);
            foreach (string t in texs)
            {
                string f = San(Path.GetFileNameWithoutExtension(t));
                if (f.Equals(key, StringComparison.OrdinalIgnoreCase) || (suffix != null && f.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0 && f.IndexOf(suffix, StringComparison.OrdinalIgnoreCase) >= 0))
                    return AssetDatabase.LoadAssetAtPath<Texture>(t);
            }
            return null;
        }

        private static string San(string s) => new string(s.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

        /// <summary>A copy of the old Elisa FBX imported as Humanoid: only its avatar is used, to read her poses as muscles.</summary>
        private static Avatar TempOldHumanAvatar()
        {
            AssetDatabase.DeleteAsset(TmpOldHuman);
            if (!AssetDatabase.CopyAsset(OldFbx, TmpOldHuman)) throw new Exception("copy failed");
            var mi = (ModelImporter)AssetImporter.GetAtPath(TmpOldHuman);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(TmpOldHuman).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new Exception("Old Elisa humanoid avatar invalid");
            return avatar;
        }

        private static string ClipAttr(string muscle)
        {
            // Finger muscles are named "Left Thumb 1 Stretched" by HumanTrait but "LeftHand.Thumb.1 Stretched" in clips
            string[] parts = muscle.Split(' ');
            if (parts.Length >= 3 && (parts[0] == "Left" || parts[0] == "Right") &&
                new[] { "Thumb", "Index", "Middle", "Ring", "Little" }.Contains(parts[1]))
                return parts[0] + "Hand." + parts[1] + "." + string.Join(" ", parts.Skip(2));
            return muscle;
        }

        private static Dictionary<string, AnimationClip> BakeStates(Avatar oldAvatar)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(OldCtrlPath);
            AnimationClip fist = null;
            foreach (AnimatorControllerLayer l in ctrl.layers)
                if (l.name == FistLayer && l.stateMachine.defaultState != null) fist = l.stateMachine.defaultState.motion as AnimationClip;

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(TmpOldHuman);
            GameObject inst = Object.Instantiate(src);
            var result = new Dictionary<string, AnimationClip>();
            try
            {
                foreach (var a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
                Transform[] all = inst.GetComponentsInChildren<Transform>(true);
                var restP = all.Select(t => t.localPosition).ToArray();
                var restR = all.Select(t => t.localRotation).ToArray();
                Transform rHand = HeroWeaponMountsSO.FindDeep(inst.transform, "mixamorig:RightHand");
                var fingerSet = new HashSet<Transform>(rHand.GetComponentsInChildren<Transform>(true));
                fingerSet.Remove(rHand);
                var handler = new HumanPoseHandler(oldAvatar, inst.transform);
                var pose = new HumanPose();
                int n = HumanTrait.MuscleCount;
                string[] attrs = HumanTrait.MuscleName.Select(ClipAttr).ToArray();

                foreach (ChildAnimatorState cs in ctrl.layers[0].stateMachine.states)
                {
                    var clip = cs.state.motion as AnimationClip;
                    if (clip == null) continue;
                    int frames = Mathf.Max(2, Mathf.RoundToInt(clip.length * Rate) + 1);
                    var curves = new AnimationCurve[n + 7];
                    for (int i = 0; i < curves.Length; i++) curves[i] = new AnimationCurve();
                    Quaternion prevQ = Quaternion.identity;
                    for (int f = 0; f < frames; f++)
                    {
                        float t = Mathf.Min(clip.length, f / Rate);
                        for (int i = 0; i < all.Length; i++) { if (all[i] == inst.transform) continue; all[i].localPosition = restP[i]; all[i].localRotation = restR[i]; }
                        clip.SampleAnimation(inst, t);
                        if (fist != null)
                        {
                            // The fist layer is masked to the right-hand fingers: keep everything else from the state clip
                            var keepP = all.Select(x => x.localPosition).ToArray();
                            var keepR = all.Select(x => x.localRotation).ToArray();
                            fist.SampleAnimation(inst, 0f);
                            for (int i = 0; i < all.Length; i++)
                                if (!fingerSet.Contains(all[i])) { all[i].localPosition = keepP[i]; all[i].localRotation = keepR[i]; }
                        }
                        inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        handler.GetHumanPose(ref pose);
                        Quaternion q = pose.bodyRotation;
                        if (f > 0 && Quaternion.Dot(prevQ, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        prevQ = q;
                        for (int i = 0; i < n; i++) curves[i].AddKey(t, pose.muscles[i]);
                        curves[n].AddKey(t, pose.bodyPosition.x); curves[n + 1].AddKey(t, pose.bodyPosition.y); curves[n + 2].AddKey(t, pose.bodyPosition.z);
                        curves[n + 3].AddKey(t, q.x); curves[n + 4].AddKey(t, q.y); curves[n + 5].AddKey(t, q.z); curves[n + 6].AddKey(t, q.w);
                    }
                    var outClip = new AnimationClip { name = "Elisa_" + cs.state.name, frameRate = Rate };
                    for (int i = 0; i < n; i++) Set(outClip, attrs[i], curves[i]);
                    string[] root = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
                    for (int i = 0; i < 7; i++) Set(outClip, root[i], curves[n + i]);
                    var srcSet = AnimationUtility.GetAnimationClipSettings(clip);
                    var set = AnimationUtility.GetAnimationClipSettings(outClip);
                    set.loopTime = srcSet.loopTime;
                    // The old Generic clips moved the hips freely under a still root: bake all body motion into the pose
                    set.loopBlendOrientation = true; set.loopBlendPositionY = true; set.loopBlendPositionXZ = true;
                    set.keepOriginalOrientation = true; set.keepOriginalPositionY = true; set.keepOriginalPositionXZ = true;
                    AnimationUtility.SetAnimationClipSettings(outClip, set);
                    string path = $"{ClipDir}/Elisa_{cs.state.name}.anim";
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(outClip, path);
                    result[cs.state.name] = outClip;
                    Debug.Log($"[ElisaWeb] baked {cs.state.name}: {clip.name} {clip.length:F2}s, {frames} frames, loop {srcSet.loopTime}, human {outClip.humanMotion}");
                }
                handler.Dispose();
            }
            finally { Object.DestroyImmediate(inst); }
            return result;
        }

        private static void Set(AnimationClip c, string attr, AnimationCurve curve)
        {
            AnimationUtility.SetEditorCurve(c, EditorCurveBinding.FloatCurve("", typeof(Animator), attr), curve);
        }

        private static AnimatorController BuildController(Dictionary<string, AnimationClip> baked)
        {
            AssetDatabase.DeleteAsset(NewCtrlPath);
            if (!AssetDatabase.CopyAsset(OldCtrlPath, NewCtrlPath)) throw new Exception("controller copy failed");
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(NewCtrlPath);
            foreach (ChildAnimatorState cs in ctrl.layers[0].stateMachine.states)
            {
                if (!baked.TryGetValue(cs.state.name, out AnimationClip c)) throw new Exception("no baked clip for " + cs.state.name);
                cs.state.motion = c;
                cs.state.iKOnFeet = false;
            }
            for (int i = ctrl.layers.Length - 1; i >= 0; i--)
                if (ctrl.layers[i].name == FistLayer) ctrl.RemoveLayer(i);   // the fist is baked into every clip
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        private static float Height(GameObject go)
        {
            Transform head = FindHead(go.transform);
            var rs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var r in rs)
            {
                var m = new Mesh();
                r.BakeMesh(m, true);
                foreach (Vector3 v in m.vertices) { float y = r.transform.TransformPoint(v).y; top = Mathf.Max(top, y); bottom = Mathf.Min(bottom, y); }
                Object.DestroyImmediate(m);
            }
            return top - bottom;
        }

        private static Transform FindHead(Transform root) => HeroWeaponMountsSO.FindDeep(root, "Head") ?? HeroWeaponMountsSO.FindDeep(root, "mixamorig:Head");

        private static void SwapPrefabModel(Avatar avatar, AnimatorController ctrl, Material[] mats)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerHeroPrefab);
            try
            {
                var models = root.GetComponent<HeroClassModels>();
                GameObject old = models.ModelOf(CharacterClassType.Mage);
                if (old == null || old.name != "Mage_Model") throw new Exception("Mage_Model not found");
                Animator oldAnim = old.GetComponentInChildren<Animator>(true);

                // Grip of the staff relative to the old hand, measured in the bind pose
                var mounts = AssetDatabase.LoadAssetAtPath<HeroWeaponMountsSO>(MountsPath);
                HeroWeaponMountsSO.Mount mm = mounts.mounts.First(m => m.heroClass == CharacterClassType.Mage);
                Transform oldHand = HeroWeaponMountsSO.FindDeep(old.transform, mm.boneName);
                Matrix4x4 oldFrame = HandFrame(oldHand, "mixamorig:RightHand");
                Matrix4x4 staffWorld = oldHand.localToWorldMatrix * Matrix4x4.TRS(mm.localPosition, mm.localRotation, mm.localScale);
                bool wasActive = old.activeSelf;
                old.SetActive(true);
                float oldH = Height(old);

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WebFbx);
                var web = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.transform.parent);
                web.transform.SetSiblingIndex(old.transform.GetSiblingIndex() + 1);
                web.transform.localPosition = old.transform.localPosition;
                web.transform.localRotation = Quaternion.identity;
                web.transform.localScale = Vector3.one;
                float s = oldH / Height(web);
                web.transform.localScale = Vector3.one * s;
                // Face the hero's forward: compare the direction of the toes with the old model
                Vector3 fwdOld = Forward(old.transform, "mixamorig:Hips", "mixamorig:LeftFoot", "mixamorig:RightFoot", "mixamorig:LeftToeBase");
                Vector3 fwdNew = Forward(web.transform, "pelvis", "foot_l", "foot_r", "ball_l");
                float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(fwdNew, Vector3.up), Vector3.ProjectOnPlane(fwdOld, Vector3.up), Vector3.up);
                yaw = Mathf.Round(yaw / 90f) * 90f;
                web.transform.localRotation = Quaternion.AngleAxis(yaw, Vector3.up);
                Debug.Log($"[ElisaWeb] heights old {oldH:F3} new(raw) {oldH / s:F3} -> scale {s:F4}, yaw {yaw}");

                Animator anim = web.GetComponent<Animator>() ?? web.AddComponent<Animator>();
                anim.avatar = avatar;
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = oldAnim != null && oldAnim.applyRootMotion;
                anim.cullingMode = oldAnim != null ? oldAnim.cullingMode : AnimatorCullingMode.AlwaysAnimate;
                anim.updateMode = oldAnim != null ? oldAnim.updateMode : AnimatorUpdateMode.Normal;
                foreach (var smr in web.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.shadowCastingMode = ShadowCastingMode.On;
                    smr.updateWhenOffscreen = false;
                    if (smr.name.StartsWith("WebGL_Body")) smr.sharedMesh = BodyWithoutHands(smr);
                }

                // New grip: the same transform relative to the palm frame
                Transform newHand = HeroWeaponMountsSO.FindDeep(web.transform, NewHandBone);
                Matrix4x4 rel = oldFrame.inverse * staffWorld;
                Matrix4x4 newFrame = HandFrame(newHand, NewHandBone);
                Matrix4x4 newWorld = newFrame * rel;
                Matrix4x4 local = newHand.worldToLocalMatrix * newWorld;
                mm.boneName = NewHandBone;
                mm.localPosition = local.GetColumn(3);
                mm.localRotation = Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1));
                Vector3 ws = staffWorld.lossyScale;
                Vector3 hs = newHand.lossyScale;
                float frameScale = newFrame.lossyScale.x / oldFrame.lossyScale.x;
                mm.localScale = new Vector3(ws.x / hs.x, ws.y / hs.y, ws.z / hs.z);   // same staff size: Elisa keeps her height
                EditorUtility.SetDirty(mounts);
                Debug.Log($"[ElisaWeb] staff mount {mm.boneName} pos {mm.localPosition:F4} rot {mm.localRotation:F4} scale {mm.localScale:F3} (frame scale {frameScale:F3})");

                old.SetActive(wasActive);
                web.SetActive(wasActive);
                string oldName = old.name;
                Object.DestroyImmediate(old);
                web.name = oldName;
                var so = new SerializedObject(models);
                so.FindProperty("mageModel").objectReferenceValue = web;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerHeroPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// The body's hands sit inside the low-poly gloves; in the staff fist the finer finger mesh pokes through them.
        /// A copy of the body mesh without the triangles skinned to the hands (the gloves cover them) fixes that.
        /// </summary>
        private static Mesh BodyWithoutHands(SkinnedMeshRenderer smr)
        {
            Mesh src = smr.sharedMesh;
            string path = $"{Dir}/Mage_Elisa_Web_Body_NoHands.asset";
            var handBones = new HashSet<int>();
            for (int i = 0; i < smr.bones.Length; i++)
            {
                string n = smr.bones[i] != null ? smr.bones[i].name : "";
                if (n == "hand_l" || n == "hand_r" || n.StartsWith("thumb_") || n.StartsWith("index_") || n.StartsWith("middle_") || n.StartsWith("ring_") || n.StartsWith("pinky_"))
                    handBones.Add(i);
            }
            BoneWeight[] bw = src.boneWeights;
            var hand = new bool[bw.Length];
            for (int v = 0; v < bw.Length; v++)
            {
                float w = 0f;
                if (handBones.Contains(bw[v].boneIndex0)) w += bw[v].weight0;
                if (handBones.Contains(bw[v].boneIndex1)) w += bw[v].weight1;
                if (handBones.Contains(bw[v].boneIndex2)) w += bw[v].weight2;
                if (handBones.Contains(bw[v].boneIndex3)) w += bw[v].weight3;
                hand[v] = w > 0.5f;
            }
            Mesh m = Object.Instantiate(src);
            m.name = "WebGL_Body_NoHands";
            int removed = 0;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                int[] t = src.GetTriangles(s);
                var keep = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (hand[t[i]] && hand[t[i + 1]] && hand[t[i + 2]]) { removed++; continue; }
                    keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
                }
                m.SetTriangles(keep, s);
            }
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            Debug.Log($"[ElisaWeb] body: removed {removed} hand triangles of {src.triangles.Length / 3}");
            return m;
        }

        private static Vector3 Forward(Transform root, string hips, string lFoot, string rFoot, string toe)
        {
            Transform h = HeroWeaponMountsSO.FindDeep(root, hips), t = HeroWeaponMountsSO.FindDeep(root, toe), f = HeroWeaponMountsSO.FindDeep(root, lFoot);
            return t.position - f.position;
        }

        /// <summary>Palm frame of a right hand: origin at the wrist, x across (pinky -> index), z along (wrist -> middle knuckle), scaled by the hand length.</summary>
        private static Matrix4x4 HandFrame(Transform hand, string handName)
        {
            bool mixamo = handName.StartsWith("mixamorig:");
            Transform mid = Find(hand, mixamo ? "mixamorig:RightHandMiddle1" : "middle_01_r");
            Transform idx = Find(hand, mixamo ? "mixamorig:RightHandIndex1" : "index_01_r");
            Transform pin = Find(hand, mixamo ? "mixamorig:RightHandPinky1" : "pinky_01_r");
            Vector3 along = mid.position - hand.position;
            float len = along.magnitude;
            Vector3 across = (idx.position - pin.position).normalized;
            Vector3 z = Vector3.ProjectOnPlane(along, across).normalized;
            Vector3 y = Vector3.Cross(z, across).normalized;
            Vector3 x = Vector3.Cross(y, z);
            var m = Matrix4x4.identity;
            m.SetColumn(0, x * len); m.SetColumn(1, y * len); m.SetColumn(2, z * len);
            m.SetColumn(3, new Vector4(hand.position.x, hand.position.y, hand.position.z, 1f));
            return m;
        }

        private static Transform Find(Transform root, string name)
        {
            Transform t = HeroWeaponMountsSO.FindDeep(root, name);
            if (t == null) throw new Exception("bone not found: " + name);
            return t;
        }

        #endregion

        #region Shots

        /// <summary>State sheets of the new Elisa (6 views x 4 times per state) and grip close-ups, through the real prefab.</summary>
        public static void ShotsAfter()
        {
            string dir = Path.Combine(ShotDir, Env("ELISA_SHOT_SUB", "after"));
            Directory.CreateDirectory(dir);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHeroPrefab);
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var made = new List<Object> { hero };
            try
            {
                hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var models = hero.GetComponent<HeroClassModels>();
                GameObject model = models.ModelOf(CharacterClassType.Mage);
                foreach (CharacterClassType t in Enum.GetValues(typeof(CharacterClassType)))
                {
                    GameObject m = models.ModelOf(t);
                    if (m != null && m != model) m.SetActive(false);
                }
                model.SetActive(true);
                AssetDatabase.LoadAssetAtPath<HeroWeaponMountsSO>(MountsPath).AttachTo(model, CharacterClassType.Mage);
                foreach (var smr in hero.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { smr.updateWhenOffscreen = true; smr.forceMatrixRecalculationPerRender = true; }
                Animator anim = model.GetComponentInChildren<Animator>(true);
                var ctrl = (AnimatorController)anim.runtimeAnimatorController;

                var key = new GameObject("Key").AddComponent<Light>();
                key.type = LightType.Directional; key.intensity = 1.5f; key.color = new Color(1f, 0.97f, 0.92f);
                key.transform.rotation = Quaternion.Euler(42f, 155f, 0f);
                var fill = new GameObject("Fill").AddComponent<Light>();
                fill.type = LightType.Directional; fill.intensity = 0.7f; fill.color = new Color(0.85f, 0.9f, 1f);
                fill.transform.rotation = Quaternion.Euler(30f, -35f, 0f);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.52f);
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.66f, 0.71f);
                cam.fieldOfView = 25f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.transform.localScale = Vector3.one * 0.5f;
                made.Add(key.gameObject); made.Add(fill.gameObject); made.Add(cam.gameObject); made.Add(ground);

                float H = 2.93f;
                var views = new (float yaw, float pitch)[] { (180f, 8f), (225f, 8f), (270f, 8f), (0f, 8f), (90f, 8f), (210f, 48f) };
                const int TW = 420, TH = 560;
                float[] times = { 0f, 0.25f, 0.5f, 0.75f };
                Transform hips = HeroWeaponMountsSO.FindDeep(model.transform, "pelvis") ?? HeroWeaponMountsSO.FindDeep(model.transform, "mixamorig:Hips");
                Transform hand = HeroWeaponMountsSO.FindDeep(model.transform, NewHandBone) ?? HeroWeaponMountsSO.FindDeep(model.transform, "mixamorig:RightHand");
                var sb = new StringBuilder();
                foreach (ChildAnimatorState cs in ctrl.layers[0].stateMachine.states)
                {
                    var clip = cs.state.motion as AnimationClip;
                    if (clip == null) continue;
                    var sheet = new Texture2D(TW * views.Length, TH * times.Length, TextureFormat.RGB24, false);
                    for (int k = 0; k < times.Length; k++)
                    {
                        PoseWithGraph(anim, clip, clip.length * times[k]);
                        Transform head = FindHead(model.transform);
                        sb.AppendLine($"{cs.state.name} t{times[k]:F2}: head {head.position:F2} hips {hips.position:F2} hand {hand.position:F2}");
                        Vector3 target = new Vector3(hips.position.x, H * 0.5f, hips.position.z);
                        for (int v = 0; v < views.Length; v++)
                            Render(cam, target, views[v].yaw, views[v].pitch, H * 3.3f, sheet, v * TW, (times.Length - 1 - k) * TH, TW, TH);
                    }
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "state_" + cs.state.name + ".png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                }
                cam.fieldOfView = 20f;
                foreach (string stateName in new[] { "Idle", "Walk", "Run", "mage_frostbite", "mage_fireball" })
                {
                    AnimationClip clip = ctrl.layers[0].stateMachine.states.Select(x => x.state).Where(x => x.name == stateName).Select(x => x.motion as AnimationClip).FirstOrDefault();
                    if (clip == null) continue;
                    PoseWithGraph(anim, clip, clip.length * 0.5f);
                    var sheet = new Texture2D(700 * 4, 700, TextureFormat.RGB24, false);
                    float[] yaws = { 180f, 250f, 320f, 60f };
                    for (int v = 0; v < 4; v++) Render(cam, hand.position, yaws[v], 12f, 2.4f, sheet, v * 700, 0, 700, 700);
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "grip_" + stateName + ".png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                }
                // Face close-up in Idle
                {
                    AnimationClip idle = ctrl.layers[0].stateMachine.states.Select(x => x.state).First(x => x.name == "Idle").motion as AnimationClip;
                    PoseWithGraph(anim, idle, 0f);
                    Transform head = FindHead(model.transform);
                    var sheet = new Texture2D(700 * 3, 700, TextureFormat.RGB24, false);
                    float[] yaws = { 180f, 215f, 145f };
                    for (int v = 0; v < 3; v++) Render(cam, head.position + Vector3.up * 0.1f, yaws[v], 5f, 2.0f, sheet, v * 700, 0, 700, 700);
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "face.png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                }
                File.WriteAllText(Path.Combine(dir, "poses.txt"), sb.ToString());
                Debug.Log("[ElisaWeb] Shots written to " + dir);
            }
            finally
            {
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                foreach (Object o in made) if (o) Object.DestroyImmediate(o);
            }
        }

        private static void PoseWithGraph(Animator anim, AnimationClip clip, float time)
        {
            // AnimationMode samples Humanoid clips reliably in edit mode (a fresh PlayableGraph sometimes leaves the bind pose)
            if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(anim.gameObject, clip, time);
            AnimationMode.EndSampling();
        }

        private static void Render(Camera cam, Vector3 lookAt, float yaw, float pitch, float dist, Texture2D sheet, int x, int y, int w, int h)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.SetPositionAndRotation(lookAt - rot * Vector3.forward * dist, rot);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.aspect = (float)w / h;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, w, h), x, y);
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt);
        }

        #endregion
    }
}
