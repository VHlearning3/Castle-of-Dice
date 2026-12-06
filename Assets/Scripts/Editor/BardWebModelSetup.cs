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
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Fennick Larkspur's new model (Gemini, 2026-12-06, "Web new bard.fbx" + "Web bard lute.fbx").
    /// Batch only: -executeMethod CastleOfTheD20.Editor.BardWebModelSetup.Inspect / ShotsBefore / Setup / ShotsAfter.
    /// Not a menu item on purpose (builders are not run from the CastleOfDice menu).
    /// </summary>
    public static class BardWebModelSetup
    {
        private const string Dir = "Assets/Characters/Heroes/Bard_Fennick_Web";
        private const string WebFbx = Dir + "/Bard_Fennick_Web.fbx";
        private const string LuteFbx = Dir + "/Bard_Lute_Web.fbx";
        private const string OldFbx = "Assets/Characters/Heroes/Bard_Fennick/Bard_Fennick.fbx";
        private const string OldLuteFbx = "Assets/Characters/Heroes/Bard_Fennick/Bard_Lute.fbx";
        private const string PlayerHeroPrefab = "Assets/PREFABS/Players/PlayerHero.prefab";

        private static string ShotDir => Env("BARD_SHOT_DIR", @"D:\Unity\_shots\2026-12-06_bard-web");
        private static string Env(string k, string d) { string v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

        #region Inspect

        public static void Inspect()
        {
            var sb = new StringBuilder();
            foreach (string p in new[] { WebFbx, LuteFbx, OldFbx, OldLuteFbx }) Describe(p, sb);
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(ShotDir).FullName, "inspect.txt"), sb.ToString());
            Debug.Log("[BardWeb] " + sb);
        }

        private static void Describe(string path, StringBuilder sb)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) { sb.AppendLine(path + ": missing"); return; }
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            var inst = Object.Instantiate(go);
            try
            {
                sb.AppendLine($"== {path}  anim={mi.animationType} scale={mi.globalScale} useFileScale={mi.useFileScale} fileScale={mi.fileScale} clips={AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Count(c => !c.name.StartsWith("__preview__"))}");
                int tris = 0;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    int t = m != null ? m.triangles.Length / 3 : 0;
                    tris += t;
                    string mm = string.Join(",", r.sharedMaterials.Select(x => x == null ? "null" : x.name + "(" + (x.mainTexture ? x.mainTexture.name + " " + x.mainTexture.width : "-") + ")"));
                    sb.AppendLine($"  {r.name}: {t} tris, verts {(m ? m.vertexCount : 0)}, bones {(r is SkinnedMeshRenderer s2 ? s2.bones.Length : 0)}, mats [{mm}]");
                }
                Bounds b = new Bounds(inst.transform.position, Vector3.zero);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
                var all = inst.GetComponentsInChildren<Transform>(true);
                sb.AppendLine($"  total tris {tris}, transforms {all.Length}, bounds size {b.size:F3} center {b.center:F3}");
                foreach (string bn in new[] { "root", "pelvis", "head", "Head", "hand_r", "hand_l" })
                {
                    Transform t = HeroWeaponMountsSO.FindDeep(inst.transform, bn);
                    if (t != null) sb.AppendLine($"  bone {bn}: pos {t.position:F3} lossy {t.lossyScale:F3} rot {t.rotation.eulerAngles:F1}");
                }
                sb.AppendLine("  top children: " + string.Join(", ", Enumerable.Range(0, inst.transform.childCount).Select(i => inst.transform.GetChild(i).name + " s" + inst.transform.GetChild(i).localScale.x.ToString("F3") + " r" + inst.transform.GetChild(i).localEulerAngles.ToString("F0"))));
                var smr0 = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault();
                if (smr0 != null) sb.AppendLine("  bones: " + string.Join(" ", smr0.bones.Where(x => x).Select(x => x.name)));
                var tex = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Texture>().Select(t => t.name + " " + t.width).ToArray();
                sb.AppendLine("  embedded textures: " + tex.Length + " " + string.Join(", ", tex));
            }
            finally { Object.DestroyImmediate(inst); }
        }

        #endregion

        #region Setup

        private const string TexDir = Dir + "/Textures";
        private const string MatDir = Dir + "/Materials";
        private const string ClipDir = Dir + "/Clips";
        private const string LutePrefabPath = Dir + "/Bard_Lute_Web.prefab";
        private const string CtrlPath = "Assets/Characters/Animators/Hero_Bard_Fennick_Animator.controller";
        private const string FennickPrefab = "Assets/PREFABS/Players/Hero_Bard_Fennick.prefab";
        private const string UalIdle = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
        private const string UalConsume = "Assets/Characters/Animations/UAL/UAL2_Standard.fbx";
        private const string LuteName = "Bard_Lute";
        private const string LuteBone = "spine_03";
        private const float LuteScale = 1.1f;   // 0.66 m raw lute -> ~0.73 m, the old lute's size next to Fennick
        private const float Rate = 30f;

        public static void SetupAndShots() { Setup(); ShotsAfter(); }
        public static void DebugPoses() => ComputeLutePoses();

        public static void Setup()
        {
            Directory.CreateDirectory(MatDir); Directory.CreateDirectory(ClipDir);
            Avatar avatar = ImportWebModel();
            Material[] mats = BuildMaterials();
            GameObject lutePrefab = BuildLutePrefab();
            LutePoses poses = ComputeLutePoses();
            var clips = new Dictionary<string, AnimationClip>
            {
                ["Song"] = BakeLuteClip("Fennick_LuteSong", poses, duration: 2.6f, swingIn: 0.4f, swingOut: 0.4f, strumHz: 2.2f, lean: 0.0f, bob: 0.12f),
                ["Strike"] = BakeLuteClip("Fennick_LuteStrike", poses, duration: 1.6f, swingIn: 0.3f, swingOut: 0.35f, strumHz: 2.6f, lean: 0.35f, bob: 0.05f),
            };
            WireController(clips);
            SwapModel(PlayerHeroPrefab, avatar, lutePrefab, poses);
            SwapModel(FennickPrefab, avatar, lutePrefab, poses);
            AssetDatabase.SaveAssets();
            Debug.Log("[BardWeb] Setup done, materials " + string.Join(", ", mats.Select(m => m.name)));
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
            if (avatar == null || !avatar.isValid || !avatar.isHuman) throw new Exception("Bard web avatar invalid");

            var li = (ModelImporter)AssetImporter.GetAtPath(LuteFbx);
            li.animationType = ModelImporterAnimationType.None;
            li.importAnimation = false; li.importCameras = false; li.importLights = false;
            li.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            li.materialLocation = ModelImporterMaterialLocation.InPrefab;
            li.SaveAndReimport();
            return avatar;
        }

        /// <summary>URP Lit per FBX slot: BaseColor, Normal, MetallicSmoothness (R metal, A smooth), AO from Gemini's WebGL bake.</summary>
        private static Material[] BuildMaterials()
        {
            foreach (string t in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(t);
                bool normal = t.Contains("_Normal");
                bool linear = normal || t.Contains("_MetallicSmoothness") || t.Contains("_AO");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !linear;
                ti.maxTextureSize = t.Contains("_Character_") ? 2048 : 1024;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var made = new List<Material>();
            foreach (string fbx in new[] { WebFbx, LuteFbx })
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                foreach (var kv in mi.GetExternalObjectMap().ToList())
                    if (kv.Key.type == typeof(Material)) mi.RemoveRemap(kv.Key);
                mi.SaveAndReimport();
                var slots = AssetDatabase.LoadAssetAtPath<GameObject>(fbx).GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).Distinct().ToList();
                foreach (string slot in slots)
                {
                    string part = slot.Replace("M_Bard_WebGL_", "").Split('.')[0];   // the re-exported lute slot is "M_Bard_WebGL_Lute.001"      // Character / Cape / Lute
                    string path = $"{MatDir}/M_Bard_WebGL_{part}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, path); }
                    mat.shader = lit;
                    string tp = $"{TexDir}/T_Bard_WebGL_{part}_";
                    var baseTex = AssetDatabase.LoadAssetAtPath<Texture>(tp + "BaseColor.png");
                    var nrm = AssetDatabase.LoadAssetAtPath<Texture>(tp + "Normal.png");
                    var ao = AssetDatabase.LoadAssetAtPath<Texture>(tp + "AO.png");
                    if (part == "Lute")
                    {
                        // Gemini's WebGL lute had broken UVs (a few huge overlapping triangles) and a flat grey bake. Bard_Lute_Web.fbx here
                        // is re-unwrapped in Blender with the hero lute's colours baked onto it (Tools/Animation/bard_lute_rebake.py);
                        // the old normal / AO bakes do not fit the new UVs.
                        baseTex = AssetDatabase.LoadAssetAtPath<Texture>(TexDir + "/T_Bard_WebGL_Lute_BaseColor_Rebaked.png");
                        nrm = null; ao = null;
                    }
                    if (baseTex == null) throw new Exception("missing base color for " + slot);
                    mat.SetTexture("_BaseMap", baseTex); mat.SetTexture("_MainTex", baseTex); mat.SetColor("_BaseColor", Color.white);
                    if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 0.7f); } else { mat.SetTexture("_BumpMap", null); mat.DisableKeyword("_NORMALMAP"); }
                    // Gemini's MetallicSmoothness bake turns the whole lute into chrome: no metal map, a low flat smoothness (hand-painted look)
                    mat.SetTexture("_MetallicGlossMap", null); mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Smoothness", part == "Lute" ? 0.35f : 0.2f);
                    mat.SetFloat("_Metallic", 0f);
                    if (ao) { mat.SetTexture("_OcclusionMap", ao); mat.EnableKeyword("_OCCLUSIONMAP"); mat.SetFloat("_OcclusionStrength", 0.8f); } else { mat.SetTexture("_OcclusionMap", null); mat.DisableKeyword("_OCCLUSIONMAP"); }
                    EditorUtility.SetDirty(mat);
                    made.Add(mat);
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
                    Debug.Log($"[BardWeb] material {slot} -> {mat.name} base {baseTex.name} normal {(nrm ? "y" : "n")} ao {(ao ? "y" : "n")}");
                }
                mi.SaveAndReimport();
            }
            return made.ToArray();
        }

        /// <summary>"Bard_Lute" (the name the hero tests look for): plain mesh renderer, origin at the bottom of the body, neck along +Y.</summary>
        private static GameObject BuildLutePrefab()
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(LuteFbx);
            var mf0 = fbx.GetComponentInChildren<MeshFilter>(true);
            var mr0 = fbx.GetComponentInChildren<MeshRenderer>(true);
            var go = new GameObject(LuteName);
            var mesh = new GameObject("Bard_Lute_Mesh");
            mesh.transform.SetParent(go.transform, false);
            mesh.transform.localRotation = mf0.transform.localRotation;   // the FBX's Z-up -> Y-up turn
            mesh.transform.localScale = mf0.transform.localScale;
            mesh.AddComponent<MeshFilter>().sharedMesh = mf0.sharedMesh;
            var mr = mesh.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mr0.sharedMaterials;
            mr.shadowCastingMode = ShadowCastingMode.On;
            try { return PrefabUtility.SaveAsPrefabAsset(go, LutePrefabPath); }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Lute axes in its own mesh space: neck along +Y; "board" is the soundboard side (away from the deep bowl).</summary>
        private static Vector3 LuteBoardLocal()
        {
            var mf = AssetDatabase.LoadAssetAtPath<GameObject>(LuteFbx).GetComponentInChildren<MeshFilter>(true);
            Mesh m = mf.sharedMesh;
            Matrix4x4 toRoot = Matrix4x4.TRS(Vector3.zero, mf.transform.localRotation, mf.transform.localScale);
            // The bowl is ~0.13 deep on one side of the soundboard plane; find which side holds the deep vertices at belly height
            float minZ = 0, maxZ = 0, minX = 0, maxX = 0;
            foreach (Vector3 v0 in m.vertices)
            {
                Vector3 v = toRoot.MultiplyPoint3x4(v0);
                if (v.y < 0.05f || v.y > 0.3f) continue;
                minZ = Mathf.Min(minZ, v.z); maxZ = Mathf.Max(maxZ, v.z); minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
            }
            Debug.Log($"[BardWeb] lute belly extents x {minX:F3}..{maxX:F3} z {minZ:F3}..{maxZ:F3}");
            return Mathf.Abs(minZ) > Mathf.Abs(maxZ) ? Vector3.forward : Vector3.back;
        }

        private struct LutePoses
        {
            public Vector3 backPos, sidePos, frontPos;          // spine_03 local (lute origin)
            public Quaternion backRot, sideRot, frontRot;       // spine_03 local
            public Vector3 boardLocal;
            public string lutePath;
        }

        /// <summary>A raw instance of the web model posed in Idle frame 0 (the bake / pose space: hero faces "fwd").</summary>
        private sealed class Rig : IDisposable
        {
            public GameObject go; public Animator anim; public HumanPoseHandler handler;
            public Transform chest, pelvis, head, uaL, laL, hL, uaR, laR, hR, midL, midR, idxL, idxR, pinL, pinR;
            public Vector3 fwd, right;
            public Rig(Avatar avatar)
            {
                go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WebFbx));
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                anim = go.GetComponent<Animator>();
                handler = new HumanPoseHandler(avatar, go.transform);
                Transform F(string n) => HeroWeaponMountsSO.FindDeep(go.transform, n) ?? throw new Exception("bone " + n);
                chest = F(LuteBone); pelvis = F("pelvis"); head = F("Head");
                uaL = F("upperarm_l"); laL = F("lowerarm_l"); hL = F("hand_l"); uaR = F("upperarm_r"); laR = F("lowerarm_r"); hR = F("hand_r");
                midL = F("middle_01_l"); midR = F("middle_01_r"); idxL = F("index_01_l"); idxR = F("index_01_r"); pinL = F("pinky_01_l"); pinR = F("pinky_01_r");
                toe = F("ball_l"); foot = F("foot_l");
                UpdateFrame();
            }
            private readonly Transform toe, foot;
            /// <summary>Body frame from the current pose (a Humanoid pose turns the raw model round, so call it after posing).</summary>
            public void UpdateFrame()
            {
                right = (uaR.position - uaL.position); right.y = 0; right.Normalize();
                fwd = Vector3.Cross(right, Vector3.up).normalized;
                Vector3 toeDir = toe.position - foot.position; toeDir.y = 0;
                if (Vector3.Dot(toeDir, fwd) < 0) fwd = -fwd;
            }
            public void Dispose() { handler?.Dispose(); if (go) Object.DestroyImmediate(go); }
        }

        private static AnimationClip UalClip(string fbx, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().First(c => c.name == name);

        private static string ClipAttr(string muscle)
        {
            string[] parts = muscle.Split(' ');
            if (parts.Length >= 3 && (parts[0] == "Left" || parts[0] == "Right") &&
                new[] { "Thumb", "Index", "Middle", "Ring", "Little" }.Contains(parts[1]))
                return parts[0] + "Hand." + parts[1] + "." + string.Join(" ", parts.Skip(2));
            return muscle;
        }

        /// <summary>Muscle curves of a Humanoid clip, indexed like HumanTrait.MuscleName, plus RootT/RootQ (7).</summary>
        private static AnimationCurve[] MuscleCurves(AnimationClip clip)
        {
            int n = HumanTrait.MuscleCount;
            var byName = AnimationUtility.GetCurveBindings(clip).ToDictionary(b => b.propertyName, b => AnimationUtility.GetEditorCurve(clip, b));
            var res = new AnimationCurve[n + 7];
            for (int i = 0; i < n; i++) byName.TryGetValue(ClipAttr(HumanTrait.MuscleName[i]), out res[i]);
            string[] root = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            for (int i = 0; i < 7; i++) byName.TryGetValue(root[i], out res[n + i]);
            return res;
        }

        private static void PoseFrom(Rig rig, AnimationCurve[] c, float t, ref HumanPose pose)
        {
            int n = HumanTrait.MuscleCount;
            if (pose.muscles == null || pose.muscles.Length != n) pose.muscles = new float[n];
            for (int i = 0; i < n; i++) pose.muscles[i] = c[i] != null ? c[i].Evaluate(t) : 0f;
            pose.bodyPosition = new Vector3(Ev(c[n], t, 0), Ev(c[n + 1], t, 1), Ev(c[n + 2], t, 0));
            pose.bodyRotation = new Quaternion(Ev(c[n + 3], t, 0), Ev(c[n + 4], t, 0), Ev(c[n + 5], t, 0), Ev(c[n + 6], t, 1)).normalized;
            rig.handler.SetHumanPose(ref pose);
        }

        private static float Ev(AnimationCurve c, float t, float d) => c != null ? c.Evaluate(t) : d;

        private static Quaternion LuteRot(Vector3 axisW, Vector3 boardW, Vector3 boardLocal) =>
            Quaternion.LookRotation(Vector3.ProjectOnPlane(boardW, axisW).normalized, axisW) * Quaternion.Inverse(Quaternion.LookRotation(boardLocal, Vector3.up));

        private static LutePoses ComputeLutePoses()
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath(WebFbx).OfType<Avatar>().First();
            using var rig = new Rig(avatar);
            var pose = new HumanPose();
            PoseFrom(rig, MuscleCurves(UalClip(UalIdle, "Idle_Loop")), 0f, ref pose);
            rig.UpdateFrame();
            Vector3 up = Vector3.up, fwd = rig.fwd, right = rig.right;
            Vector3 board = LuteBoardLocal();
            float s = LuteScale;

            // Body surface at the back (cape) and front (belly) from the skinned meshes in this pose
            float backMost = float.MaxValue, frontMost = float.MinValue; string frontWho = "";
            Vector3 chestP = rig.chest.position, pelvisP = rig.pelvis.position;
            foreach (var smr in rig.go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = new Mesh(); smr.BakeMesh(m, true);
                foreach (Vector3 lv in m.vertices)
                {
                    Vector3 v = smr.transform.TransformPoint(lv);
                    float side = Vector3.Dot(v - pelvisP, right);
                    if (Mathf.Abs(side) > 0.22f) continue;
                    float d = Vector3.Dot(v - pelvisP, fwd);
                    if (v.y > pelvisP.y + 0.22f && v.y < pelvisP.y + 0.45f && !smr.name.Contains("Cape") && !smr.name.Contains("Hair")) backMost = Mathf.Min(backMost, d);
                    if (v.y > pelvisP.y - 0.05f && v.y < pelvisP.y + 0.25f && !smr.name.Contains("Satchel") && !smr.name.Contains("Tools") && d > frontMost) { frontMost = d; frontWho = smr.name + " " + v.ToString("F2"); }
                }
                Object.DestroyImmediate(m);
            }
            const float bowl = 0.13f, belly = 0.15f;   // lute depth behind the soundboard, belly centre height (mesh units)
            Vector3 P(float r, float u, float f) => pelvisP + right * r + up * u + fwd * f;

            // Back: bowl against the doublet on the right of the back (the half-cape hangs from the left shoulder), neck up over the left shoulder, soundboard facing out
            Vector3 axisB = (-right * 0.42f + up * 0.9f).normalized;
            Vector3 bellyB = P(0.1f, 0.3f, backMost - bowl * s + 0.03f);   // the bowl is round: its deepest point sinks a little into the doublet folds
            Quaternion rotB = LuteRot(axisB, -fwd, board);
            // Side: on the right hip, neck up and back (half-way round the body)
            Vector3 axisS = (up * 0.92f - fwd * 0.3f).normalized;
            Vector3 bellyS = P(0.5f, 0.15f, -0.05f);
            Quaternion rotS = LuteRot(axisS, right, board);
            // Front: playing position across the belly, body in front of the right hip, neck to the left and up
            Vector3 axisF = (-right * 0.82f + up * 0.52f + fwd * 0.12f).normalized;
            Vector3 boardF = (fwd + up * 0.2f).normalized;
            Vector3 bellyF = P(0.15f, 0.17f, frontMost + bowl * s * 0.8f + 0.02f);
            Quaternion rotF = LuteRot(axisF, boardF, board);

            Vector3 Origin(Vector3 bellyW, Quaternion rot) => bellyW - rot * Vector3.up * (belly * s);
            Matrix4x4 toChest = rig.chest.worldToLocalMatrix;
            Quaternion chestInv = Quaternion.Inverse(rig.chest.rotation);
            var lp = new LutePoses
            {
                backPos = toChest.MultiplyPoint3x4(Origin(bellyB, rotB)), backRot = chestInv * rotB,
                sidePos = toChest.MultiplyPoint3x4(Origin(bellyS, rotS)), sideRot = chestInv * rotS,
                frontPos = toChest.MultiplyPoint3x4(Origin(bellyF, rotF)), frontRot = chestInv * rotF,
                boardLocal = board,
            };
            var tmp = new GameObject(LuteName).transform;
            tmp.SetParent(rig.chest, false);
            lp.lutePath = AnimationUtility.CalculateTransformPath(tmp, rig.go.transform);
            Object.DestroyImmediate(tmp.gameObject);
            Debug.Log($"[BardWeb] fwd {fwd:F2} right {right:F2} pelvis {pelvisP:F2} chest {chestP:F2} uaR {rig.uaR.position:F2} hR {rig.hR.position:F2}; surfaces back {backMost:F3} front {frontMost:F3} ({frontWho}); lute path {lp.lutePath}; back {lp.backPos:F3} front {lp.frontPos:F3}");
            return lp;
        }

        private static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-4f, b - a)); return t * t * (3f - 2f * t); }

        /// <summary>
        /// A lute clip on the web model: the body comes from Idle_Loop (plus a nod and a lean on the strums), the lute swings from the
        /// back round the right hip to the playing position, the arms reach it by two-bone IK and strum, then it swings back.
        /// Written as Humanoid muscles plus generic curves for the lute transform under spine_03.
        /// </summary>
        private static AnimationClip BakeLuteClip(string name, LutePoses lp, float duration, float swingIn, float swingOut, float strumHz, float lean, float bob)
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath(WebFbx).OfType<Avatar>().First();
            using var rig = new Rig(avatar);
            AnimationCurve[] baseC = MuscleCurves(UalClip(UalIdle, "Idle_Loop"));
            float baseLen = UalClip(UalIdle, "Idle_Loop").length;
            int n = HumanTrait.MuscleCount;
            string[] attrs = HumanTrait.MuscleName.Select(ClipAttr).ToArray();
            int Mi(string m) { int i = Array.IndexOf(HumanTrait.MuscleName, m); if (i < 0) throw new Exception("muscle " + m); return i; }
            int spineFB = Mi("Spine Front-Back"), chestFB = Mi("Chest Front-Back"), headNod = Mi("Head Nod Down-Up"), spineLR = Mi("Spine Left-Right");
            var curves = new AnimationCurve[n + 7 + 7];
            for (int i = 0; i < curves.Length; i++) curves[i] = new AnimationCurve();
            var pose = new HumanPose();
            float s = LuteScale;
            int frames = Mathf.RoundToInt(duration * Rate) + 1;
            float handLenL = (rig.midL.position - rig.hL.position).magnitude, handLenR = (rig.midR.position - rig.hR.position).magnitude;
            Quaternion prevQ = Quaternion.identity;
            var sb = new StringBuilder();
            for (int f = 0; f < frames; f++)
            {
                float t = f / Rate;
                float playEnd = duration - swingOut;
                float wIn = Smooth(0f, swingIn, t), wOut = Smooth(playEnd, duration, t);
                float on = wIn * (1f - wOut);                                  // 1 while playing
                float strumPhase = Mathf.Max(0f, t - swingIn) * strumHz;
                float strumPulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * strumPhase)), 3f);

                // Body: idle + rhythm
                PoseFrom(rig, baseC, Mathf.Repeat(t, baseLen), ref pose);
                if (f == 0) rig.UpdateFrame();
                pose.muscles[headNod] += on * bob * Mathf.Sin(2f * Mathf.PI * strumPhase * 0.5f);
                pose.muscles[spineLR] += on * 0.06f * Mathf.Sin(Mathf.PI * strumPhase * 0.5f);
                pose.muscles[spineFB] += on * (0.08f + lean * strumPulse);
                pose.muscles[chestFB] += on * lean * 0.5f * strumPulse;
                rig.handler.SetHumanPose(ref pose);
                Vector3 idleHandL = rig.hL.position, idleHandR = rig.hR.position;
                Quaternion idleRotL = rig.hL.rotation, idleRotR = rig.hR.rotation;

                // Lute pose under the chest: back -> side -> front, and back again
                float k = t < playEnd ? wIn : 1f - wOut;                     // 0 back, 1 front
                Vector3 lpos; Quaternion lrot;
                if (k < 0.5f) { float u = k * 2f; lpos = Vector3.Lerp(lp.backPos, lp.sidePos, u); lrot = Quaternion.Slerp(lp.backRot, lp.sideRot, u); }
                else { float u = k * 2f - 1f; lpos = Vector3.Lerp(lp.sidePos, lp.frontPos, u); lrot = Quaternion.Slerp(lp.sideRot, lp.frontRot, u); }
                Vector3 lW = rig.chest.TransformPoint(lpos);
                Quaternion rW = rig.chest.rotation * lrot;
                Vector3 axis = rW * Vector3.up, board = rW * lp.boardLocal, across = Vector3.Cross(axis, board).normalized;
                if (Vector3.Dot(across, Vector3.up) < 0) across = -across;   // "up the strings" side, used for the strum

                // Right hand: carries the lute round in the swing, then strums over the rosette
                Vector3 strum = lW + axis * (0.2f * s) + board * 0.07f + across * (on * 0.05f * Mathf.Sin(2f * Mathf.PI * strumPhase));
                Vector3 fingersR = (-board * 0.55f - across * 0.8f).normalized;
                Vector3 wristR = strum - fingersR * handLenR * 1.3f;
                float wR = Smooth(0f, swingIn * 0.5f, t) * (1f - Smooth(playEnd + swingOut * 0.5f, duration, t));
                TwoBone(rig.uaR, rig.laR, rig.hR, Vector3.Lerp(idleHandR, wristR, wR), rig.uaR.position + rig.right * 0.3f - Vector3.up * 0.5f - rig.fwd * 0.2f);
                AimHand(rig.hR, rig.midR, rig.idxR, rig.pinR, fingersR, axis, wR, idleRotR);

                // Left hand: on the neck from below, fingers over the board; a small slide along the neck for chord changes
                float chord = Mathf.Sin(Mathf.PI * Mathf.Floor(strumPhase) * 0.7f) * 0.025f;
                Vector3 neck = lW + axis * ((0.5f + chord) * s);
                Vector3 perp = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
                Vector3 fingersL = (board * 0.7f + perp * 0.7f).normalized;
                Vector3 wristL = neck - fingersL * handLenL * 1.3f - board * 0.02f;
                float wL = Smooth(swingIn * 0.45f, swingIn, t) * (1f - Smooth(playEnd, playEnd + swingOut * 0.55f, t));
                TwoBone(rig.uaL, rig.laL, rig.hL, Vector3.Lerp(idleHandL, wristL, wL), rig.uaL.position - rig.right * 0.3f - Vector3.up * 0.5f - rig.fwd * 0.25f);
                AimHand(rig.hL, rig.midL, rig.idxL, rig.pinL, fingersL, axis, wL, idleRotL);

                rig.go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                rig.handler.GetHumanPose(ref pose);
                // Fingers: left curls round the neck, right holds a pick
                for (int i = 0; i < n; i++)
                {
                    string m = HumanTrait.MuscleName[i];
                    bool left = m.StartsWith("Left "), rightF = m.StartsWith("Right ");
                    if (!(left || rightF) || !(m.Contains("Index") || m.Contains("Middle") || m.Contains("Ring") || m.Contains("Little") || m.Contains("Thumb"))) continue;
                    float target;
                    if (m.Contains("Spread")) target = 0f;
                    else if (left) target = m.Contains("Thumb") ? 0.2f : -0.55f;
                    else target = m.Contains("Thumb") ? -0.1f : m.Contains("Index") ? -0.5f : -0.85f;
                    float w = left ? wL : wR;
                    pose.muscles[i] = Mathf.Lerp(pose.muscles[i], target, w);
                }
                Quaternion q = pose.bodyRotation;
                if (f > 0 && Quaternion.Dot(prevQ, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                prevQ = q;
                for (int i = 0; i < n; i++) curves[i].AddKey(t, pose.muscles[i]);
                curves[n].AddKey(t, pose.bodyPosition.x); curves[n + 1].AddKey(t, pose.bodyPosition.y); curves[n + 2].AddKey(t, pose.bodyPosition.z);
                curves[n + 3].AddKey(t, q.x); curves[n + 4].AddKey(t, q.y); curves[n + 5].AddKey(t, q.z); curves[n + 6].AddKey(t, q.w);
                curves[n + 7].AddKey(t, lpos.x); curves[n + 8].AddKey(t, lpos.y); curves[n + 9].AddKey(t, lpos.z);
                curves[n + 10].AddKey(t, lrot.x); curves[n + 11].AddKey(t, lrot.y); curves[n + 12].AddKey(t, lrot.z); curves[n + 13].AddKey(t, lrot.w);
                if (f % 6 == 0) sb.Append($" t{t:F1}: missR {(rig.hR.position - Vector3.Lerp(idleHandR, wristR, wR)).magnitude:F3} reachR {(wristR - rig.uaR.position).magnitude:F2}/{(rig.laR.position - rig.uaR.position).magnitude + (rig.hR.position - rig.laR.position).magnitude:F2} missL {(rig.hL.position - Vector3.Lerp(idleHandL, wristL, wL)).magnitude:F3} reachL {(wristL - rig.uaL.position).magnitude:F2};");
            }
            var clip = new AnimationClip { name = name, frameRate = Rate };
            for (int i = 0; i < n; i++) clip.SetCurve("", typeof(Animator), attrs[i], curves[i]);
            string[] root = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            for (int i = 0; i < 7; i++) clip.SetCurve("", typeof(Animator), root[i], curves[n + i]);
            string[] tr = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z", "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
            for (int i = 0; i < 7; i++) clip.SetCurve(lp.lutePath, typeof(Transform), tr[i], curves[n + 7 + i]);
            var set = AnimationUtility.GetAnimationClipSettings(clip);
            set.loopTime = false;
            set.loopBlendOrientation = true; set.loopBlendPositionY = true; set.loopBlendPositionXZ = true;
            set.keepOriginalOrientation = true; set.keepOriginalPositionY = true; set.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, set);
            string path = $"{ClipDir}/{name}.anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            Debug.Log($"[BardWeb] baked {name} {duration}s, IK miss (m):{sb}");
            return clip;
        }

        private static void TwoBone(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint)
        {
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            float la = (b - a).magnitude, lb = (c - b).magnitude;
            Vector3 toT = target - a;
            float dist = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 dir = toT.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(hint - a, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(b - a, dir);
            bend.Normalize();
            float cosA = Mathf.Clamp((la * la + dist * dist - lb * lb) / (2f * la * dist), -1f, 1f);
            Vector3 elbow = a + dir * (cosA * la) + bend * (Mathf.Sqrt(1f - cosA * cosA) * la);
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            Vector3 handPos = a + dir * dist;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, handPos - lower.position) * lower.rotation;
        }

        /// <summary>Turns the hand so the fingers point along fingersW and the knuckle line (pinky -> index) lies along acrossW; blended by w from keepRot.</summary>
        private static void AimHand(Transform hand, Transform mid, Transform idx, Transform pin, Vector3 fingersW, Vector3 acrossW, float w, Quaternion keepRot)
        {
            Vector3 f0 = (mid.position - hand.position).normalized;
            Vector3 n0 = Vector3.Cross(f0, (idx.position - pin.position).normalized).normalized;
            Vector3 nT = Vector3.Cross(fingersW, acrossW).normalized;
            Quaternion target = Quaternion.LookRotation(fingersW, nT) * Quaternion.Inverse(Quaternion.LookRotation(f0, n0)) * hand.rotation;
            hand.rotation = Quaternion.Slerp(keepRot, target, w);
        }

        private static void WireController(Dictionary<string, AnimationClip> clips)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
            foreach (ChildAnimatorState cs in ctrl.layers[0].stateMachine.states)
            {
                switch (cs.state.name)
                {
                    case "Attack": cs.state.motion = clips["Strike"]; break;
                    case "CastSpell": cs.state.motion = clips["Song"]; break;
                    case "Victory": cs.state.motion = clips["Song"]; break;
                    case "DrinkPotion": cs.state.motion = UalClip(UalConsume, "Consume"); break;
                }
                cs.state.writeDefaultValues = true;   // states without lute curves put the lute back on his back
            }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }

        private static void SwapModel(string prefabPath, Avatar avatar, GameObject lutePrefab, LutePoses lp)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var oldFbx = AssetDatabase.LoadAssetAtPath<GameObject>(OldFbx);
                var webFbx = AssetDatabase.LoadAssetAtPath<GameObject>(WebFbx);   // rerun: replace the web model again
                GameObject old = root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject)
                    .FirstOrDefault(g => PrefabUtility.IsAnyPrefabInstanceRoot(g) &&
                        (PrefabUtility.GetCorrespondingObjectFromSource(g) == oldFbx || PrefabUtility.GetCorrespondingObjectFromSource(g) == webFbx));
                if (old == null) throw new Exception("old Fennick model not found in " + prefabPath);
                Animator oldAnim = old.GetComponent<Animator>();
                var web = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WebFbx), old.transform.parent);
                web.transform.SetSiblingIndex(old.transform.GetSiblingIndex() + 1);
                web.transform.localPosition = old.transform.localPosition;
                web.transform.localRotation = old.transform.localRotation;
                web.transform.localScale = old.transform.localScale;
                Animator anim = web.GetComponent<Animator>() ?? web.AddComponent<Animator>();
                anim.avatar = avatar;
                anim.runtimeAnimatorController = oldAnim.runtimeAnimatorController;
                anim.applyRootMotion = oldAnim.applyRootMotion;
                anim.cullingMode = oldAnim.cullingMode;
                anim.updateMode = oldAnim.updateMode;
                foreach (var smr in web.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { smr.shadowCastingMode = ShadowCastingMode.On; smr.updateWhenOffscreen = false; }

                Transform chest = HeroWeaponMountsSO.FindDeep(web.transform, LuteBone);
                var lute = (GameObject)PrefabUtility.InstantiatePrefab(lutePrefab, chest);
                lute.name = LuteName;
                lute.transform.localPosition = lp.backPos;
                lute.transform.localRotation = lp.backRot;
                lute.transform.localScale = Vector3.one * LuteScale;
                if (AnimationUtility.CalculateTransformPath(lute.transform, web.transform) != lp.lutePath) throw new Exception("lute path mismatch");

                bool active = old.activeSelf;
                string name = old.name;
                var models = root.GetComponent<HeroClassModels>();
                Object.DestroyImmediate(old);
                web.name = name;
                web.SetActive(active);
                if (models != null)
                {
                    var so = new SerializedObject(models);
                    SerializedProperty list = so.FindProperty("extraModels");
                    bool swapped = false;
                    for (int i = 0; i < list.arraySize; i++)
                    {
                        SerializedProperty e = list.GetArrayElementAtIndex(i);
                        if (e.FindPropertyRelative("classType").intValue != (int)CharacterClassType.Bard) continue;
                        e.FindPropertyRelative("model").objectReferenceValue = web; swapped = true;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    if (!swapped) throw new Exception("HeroClassModels bard field not re-pointed");
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"[BardWeb] swapped model in {prefabPath} (scale {web.transform.localScale.x:F3})");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        #endregion

        #region Shots

        public static void ShotsBefore() { Environment.SetEnvironmentVariable("BARD_SHOT_SUB", "before"); Shots(); }
        public static void ShotsAfter() { Environment.SetEnvironmentVariable("BARD_SHOT_SUB", "after"); Shots(); }

        /// <summary>State sheets of Fennick on PlayerHero (6 views x 4 times per state), lute close-ups and a face close-up.</summary>
        public static void Shots()
        {
            string dir = Path.Combine(ShotDir, Env("BARD_SHOT_SUB", "after"));
            Directory.CreateDirectory(dir);
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHeroPrefab));
            var made = new List<Object> { hero };
            try
            {
                hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var models = hero.GetComponent<HeroClassModels>();
                GameObject model = models.ModelOf(CharacterClassType.Bard);
                foreach (CharacterClassType t in Enum.GetValues(typeof(CharacterClassType)))
                {
                    GameObject m = models.ModelOf(t);
                    if (m != null && m != model) m.SetActive(false);
                }
                model.SetActive(true);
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

                Transform hips = HeroWeaponMountsSO.FindDeep(model.transform, "pelvis");
                Transform head = HeroWeaponMountsSO.FindDeep(model.transform, "Head") ?? HeroWeaponMountsSO.FindDeep(model.transform, "head");
                Transform lute = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Bard_Lute"));
                // AnimationMode keeps the lute where the last lute clip left it: put it back on his back (Write Defaults does that in game)
                Vector3 luteP = lute ? lute.localPosition : Vector3.zero; Quaternion luteR = lute ? lute.localRotation : Quaternion.identity;
                void ResetLute() { if (lute) { lute.localPosition = luteP; lute.localRotation = luteR; } }
                AnimationClip idle0 = ctrl.layers[0].stateMachine.states.Select(x => x.state).First(x => x.name == "Idle").motion as AnimationClip;
                Pose(anim, idle0, 0f);
                float H = Mathf.Max(1f, head.position.y * 1.12f);
                var sb = new StringBuilder($"height(head*1.12) {H:F3} model scale {model.transform.lossyScale.x:F3}\n");
                var views = new (float yaw, float pitch)[] { (180f, 8f), (225f, 8f), (270f, 8f), (0f, 8f), (90f, 8f), (210f, 48f) };
                const int TW = 420, TH = 560;
                float[] times = { 0f, 0.25f, 0.5f, 0.75f };
                foreach (ChildAnimatorState cs in ctrl.layers[0].stateMachine.states)
                {
                    var clip = cs.state.motion as AnimationClip;
                    if (clip == null) continue;
                    var sheet = new Texture2D(TW * views.Length, TH * times.Length, TextureFormat.RGB24, false);
                    for (int k = 0; k < times.Length; k++)
                    {
                        ResetLute(); Pose(anim, clip, clip.length * times[k]);
                        sb.AppendLine($"{cs.state.name} ({clip.name} {clip.length:F2}s) t{times[k]:F2}: head {head.position:F2} hips {hips.position:F2} lute {(lute ? lute.position.ToString("F2") : "-")}");
                        Vector3 target = new Vector3(hips.position.x, H * 0.5f, hips.position.z);
                        for (int v = 0; v < views.Length; v++)
                            Render(cam, target, views[v].yaw, views[v].pitch, H * 3.3f, sheet, v * TW, (times.Length - 1 - k) * TH, TW, TH);
                    }
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "state_" + cs.state.name + ".png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                }
                cam.fieldOfView = 20f;
                if (lute != null)
                    foreach (string stateName in new[] { "Idle", "Walk", "CastSpell", "Attack" })
                    {
                        AnimationClip clip = ctrl.layers[0].stateMachine.states.Select(x => x.state).Where(x => x.name == stateName).Select(x => x.motion as AnimationClip).FirstOrDefault();
                        if (clip == null) continue;
                        ResetLute(); Pose(anim, clip, clip.length * 0.5f);
                        var sheet = new Texture2D(700 * 4, 700, TextureFormat.RGB24, false);
                        float[] yaws = { 180f, 250f, 320f, 60f };
                        Vector3 c = (lute.position + hips.position) * 0.5f + Vector3.up * 0.3f;
                        for (int v = 0; v < 4; v++) Render(cam, c, yaws[v], 12f, H * 1.1f, sheet, v * 700, 0, 700, 700);
                        sheet.Apply();
                        File.WriteAllBytes(Path.Combine(dir, "lute_" + stateName + ".png"), sheet.EncodeToPNG());
                        Object.DestroyImmediate(sheet);
                    }
                {
                    ResetLute(); Pose(anim, idle0, 0f);
                    var sheet = new Texture2D(700 * 3, 700, TextureFormat.RGB24, false);
                    float[] yaws = { 180f, 215f, 145f };
                    for (int v = 0; v < 3; v++) Render(cam, head.position + Vector3.up * 0.05f * H, yaws[v], 5f, H * 0.65f, sheet, v * 700, 0, 700, 700);
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "face.png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                }
                File.WriteAllText(Path.Combine(dir, "poses.txt"), sb.ToString());
                Debug.Log("[BardWeb] Shots written to " + dir);
            }
            finally
            {
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                foreach (Object o in made) if (o) Object.DestroyImmediate(o);
            }
        }

        private static void Pose(Animator anim, AnimationClip clip, float time)
        {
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
