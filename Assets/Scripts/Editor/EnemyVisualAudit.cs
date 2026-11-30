using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CastleOfTheD20.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Read-only audit of every enemy in the build scenes (2026-11-30): visual height next to the heroes and whether the
    /// model faces the unit's forward (the direction FaceTowards and grid walking turn it to). Batch:
    /// -executeMethod CastleOfTheD20.Editor.EnemyVisualAudit.Run [-auditShots]. Scenes are never saved.
    /// </summary>
    public static class EnemyVisualAudit
    {
        public const string ShotDir = @"D:\Unity\_shots\2026-11-30_enemy-scale";
        public const string HeroPrefab = "Assets/PREFABS/Players/PlayerHero.prefab";

        /// <summary>Exact skinned/static vertex bounds in world space (manual skinning with the current bone poses).</summary>
        public static Bounds VisualBounds(GameObject go, out bool any)
        {
            any = false; Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SpriteRenderer) continue;
                if (r.GetComponentInParent<Canvas>(true) != null) continue;
                var mat = r.sharedMaterial;
                if (mat != null && mat.shader != null && (mat.shader.name.Contains("Particle") || mat.shader.name.Contains("Sprite"))) continue;
                if (r is SkinnedMeshRenderer smr)
                {
                    var mesh = smr.sharedMesh; if (mesh == null) continue;
                    var bones = smr.bones; var bind = mesh.bindposes; var verts = mesh.vertices;
                    var weights = mesh.boneWeights;
                    if (bones == null || bones.Length == 0 || weights.Length != verts.Length)
                    {
                        var m0 = smr.transform.localToWorldMatrix;
                        foreach (var v in verts) Enc(ref b, ref any, m0.MultiplyPoint3x4(v));
                        continue;
                    }
                    var mats = new Matrix4x4[bones.Length];
                    for (int i = 0; i < bones.Length; i++)
                        mats[i] = bones[i] != null && i < bind.Length ? bones[i].localToWorldMatrix * bind[i] : smr.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i += 2)
                    {
                        var w = weights[i]; var v = verts[i];
                        if (w.weight0 + w.weight1 + w.weight2 + w.weight3 < 0.5f) continue;
                        Vector3 p = mats[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + mats[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                                  + mats[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + mats[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                        Enc(ref b, ref any, p);
                    }
                }
                else
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    var m = r.transform.localToWorldMatrix;
                    foreach (var v in mf.sharedMesh.vertices) Enc(ref b, ref any, m.MultiplyPoint3x4(v));
                }
            }
            return b;
        }

        static void Enc(ref Bounds b, ref bool any, Vector3 p)
        {
            if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
        }

        /// <summary>
        /// Where the model's face points, in world space (Y flattened), or zero when the rig does not tell.
        /// Humanoids: hips-right crossed with up. Other rigs: head ahead of the hips (quadrupeds) or toes ahead of feet.
        /// </summary>
        public static Vector3 ModelForward(GameObject go, out string how)
        {
            how = "none";
            foreach (var anim in go.GetComponentsInChildren<Animator>(false))
            {
                if (anim.avatar == null || !anim.avatar.isHuman) continue;
                var l = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg); var r = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                if (l == null || r == null) continue;
                Vector3 f = Vector3.Cross(r.position - l.position, Vector3.up); f.y = 0;
                if (f.sqrMagnitude > 1e-6f) { how = "human"; return f.normalized; }
            }
            var all = go.GetComponentsInChildren<Transform>(false);
            Transform Find(params string[] keys) => all.FirstOrDefault(t => keys.Any(k => t.name.ToLowerInvariant().Contains(k)));
            var lt = Find("lefttoe", "toe_l", "l_toe", "toe.l", "toes_l"); var lf = Find("leftfoot", "foot_l", "l_foot", "foot.l");
            if (lt != null && lf != null) { var f = lt.position - lf.position; f.y = 0; if (f.sqrMagnitude > 1e-6f) { how = "toe"; return f.normalized; } }
            var head = Find("head"); var hips = Find("hips", "pelvis", "spine", "root");
            if (head != null && hips != null) { var f = head.position - hips.position; f.y = 0; if (f.sqrMagnitude > 0.01f) { how = "head"; return f.normalized; } }
            return Vector3.zero;
        }

        public struct Row { public string scene, name, type, visual, how; public float height, dot; }

        static readonly Vector3 Stage = new Vector3(0f, 600f, 0f);

        /// <summary>Puts the idle pose of the first Idle-like clip on every Animator under go (edit mode, no play).</summary>
        public static void SampleIdle(GameObject go)
        {
            foreach (var anim in go.GetComponentsInChildren<Animator>(false))
            {
                if (anim.runtimeAnimatorController == null) continue;
                anim.enabled = true; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.Rebind(); anim.Update(0f);
                for (int i = 0; i < 6; i++) anim.Update(0.05f);
            }
        }

        static GameObject StageCopy(GameObject src, bool prefab)
        {
            var copy = prefab ? (GameObject)PrefabUtility.InstantiatePrefab(src) : Object.Instantiate(src);
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            copy.SetActive(true);
            copy.transform.SetParent(null);
            copy.transform.SetPositionAndRotation(Stage, Quaternion.identity);
            copy.transform.localScale = src.transform.lossyScale;
            return copy;
        }

        /// <summary>How far above the tile CombatUnit.SnapToTile lifts the unit's root (feet belong this far below it).</summary>
        public static float StandOffset(GameObject go)
        {
            var cc = go.GetComponent<CharacterController>();
            if (cc != null) return Mathf.Max(0f, cc.height * 0.5f - cc.center.y) * go.transform.lossyScale.y;
            var col = go.GetComponent<Collider>();
            if (col is CapsuleCollider cap) return (cap.height * 0.5f - cap.center.y) * go.transform.lossyScale.y;
            if (col is BoxCollider box) return (box.size.y * 0.5f) * go.transform.lossyScale.y;
            return 0f;
        }

        static string Inv(string fmt, params object[] a) => string.Format(System.Globalization.CultureInfo.InvariantCulture, fmt, a);

        public static void Run()
        {
            var args = System.Environment.GetCommandLineArgs();
            bool shots = args.Contains("-auditShots"), npcs = args.Contains("-auditNpcs");
            var sb = new StringBuilder();
            Directory.CreateDirectory(ShotDir);
            var heroAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            bool first = true;
            foreach (var sc in EditorBuildSettings.scenes.Where(s => s.enabled))
            {
                var scene = EditorSceneManager.OpenScene(sc.path, OpenSceneMode.Single);
                string sceneName = Path.GetFileNameWithoutExtension(sc.path);
                if (first)
                {
                    first = false;
                    var hero = StageCopy(heroAsset, true);
                    var hcm = hero.GetComponentInChildren<HeroClassModels>(true);
                    var models = (hcm.transform.Find("Visuals") ?? hcm.transform).Cast<Transform>().ToList();
                    foreach (var m in models) m.gameObject.SetActive(false);
                    foreach (var m in models)
                    {
                        m.gameObject.SetActive(true); SampleIdle(m.gameObject);
                        var b = VisualBounds(m.gameObject, out bool any);
                        var f = ModelForward(m.gameObject, out string how);
                        sb.AppendLine(Inv("HERO\t{0}\th {1:F2}\tdot {2:F2} ({3})", m.name, b.size.y, Vector3.Dot(f, Vector3.forward), how));
                        if (shots && any) Shot("HERO_" + m.name, b, null);
                        m.gameObject.SetActive(false);
                    }
                    Object.DestroyImmediate(hero);
                }
                var targets = new List<(GameObject go, string type)>();
                foreach (var e in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyUnit>(true))) targets.Add((e.gameObject, e.GetType().Name));
                if (npcs)
                    foreach (var t in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
                    {
                        if (t.name != "Visuals" || t.parent == null || t.parent.GetComponent<EnemyUnit>()) continue;
                        var s0 = PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject);
                        string p = s0 ? AssetDatabase.GetAssetPath(s0) : "";
                        bool swapped = p.Contains("NPC_UBC") || p.Contains("NewZones") || p.Contains("Visual_NPC_") || p.Contains("VargraveCharacters")
                                       || t.parent.name == "Pip_The_Peddler" || t.parent.name == "Ghost_Of_Sir_Aldric";
                        if (swapped) targets.Add((t.parent.gameObject, "npc"));
                    }
                foreach (var (go, type) in targets)
                {
                    var copy = StageCopy(go, false);
                    SampleIdle(copy);
                    var b = VisualBounds(copy, out bool any);
                    var f = ModelForward(copy, out string how);
                    var vis = go.transform.Find("Visuals");
                    var src = vis ? PrefabUtility.GetCorrespondingObjectFromOriginalSource(vis.gameObject) : null;
                    string visual = src ? Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(src)) : (vis ? "(scene)" : "(no Visuals)");
                    float dot = f == Vector3.zero ? float.NaN : Vector3.Dot(f, Vector3.forward);
                    sb.AppendLine(Inv("{0}\t{1}\t{2}\t{3}\th {4:F2}\tdot {5:F2} ({6})\tscale {7:F2}\tfeet {8:F2}\tstand {9:F2}", sceneName, go.name, type, visual, any ? b.size.y : 0f, dot, how, go.transform.lossyScale.y, any ? b.min.y - Stage.y : 0f, -StandOffset(go)));
                    if (shots && any) Shot(sceneName + "_" + go.name, b, heroAsset);
                    Object.DestroyImmediate(copy);
                }
            }
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            File.WriteAllText(Path.Combine(ShotDir, "audit.tsv"), sb.ToString());
            Debug.Log("[EnemyAudit]\n" + sb);
        }

        /// <summary>Front and side shots of the staged unit (facing +Z), with Sir Roland in idle beside it for scale.</summary>
        public static void Shot(string file, Bounds b, GameObject heroAsset)
        {
            GameObject heroGo = null;
            float side = Mathf.Max(1.6f, b.extents.x + 1.1f);
            if (heroAsset != null)
            {
                heroGo = StageCopy(heroAsset, true);
                heroGo.transform.position = Stage + Vector3.left * side;
                // Maren (Cleric, 3.2 tall) stands in for the party: the knight's armour gives no reliable bounds
                var hcm = heroGo.GetComponentInChildren<HeroClassModels>(true);
                foreach (Transform m in hcm.transform.Find("Visuals") ?? hcm.transform) m.gameObject.SetActive(m.name == "Cleric_Model");
                SampleIdle(heroGo);
                var hb = VisualBounds(heroGo, out bool hany);
                if (hany) heroGo.transform.position += Vector3.up * (b.min.y - hb.min.y);
            }
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = new Vector3(Stage.x, b.min.y, Stage.z); ground.transform.localScale = Vector3.one * 3f;
            var camGo = new GameObject("AuditCam"); var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 35f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.62f, 0.7f);
            var lightGo = new GameObject("AuditLight"); var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.2f;
            lightGo.transform.rotation = Quaternion.Euler(40f, 200f, 0f);
            float h = Mathf.Max(b.size.y, 3.3f);
            Vector3 mid = new Vector3(Stage.x - (heroGo ? side * 0.5f : 0f), b.min.y + h * 0.5f, Stage.z);
            foreach (var (dir, tag) in new[] { (Vector3.forward, "front"), (Vector3.right, "side") })
            {
                cam.transform.position = mid + dir * (h * 2.0f + side) + Vector3.up * h * 0.15f;
                cam.transform.LookAt(mid);
                var rt = new RenderTexture(800, 640, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(800, 640, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 800, 640), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(ShotDir, file + "_" + tag + ".png"), tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
                Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo); Object.DestroyImmediate(ground);
            if (heroGo) Object.DestroyImmediate(heroGo);
        }
    }
}
