using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Fix for the NPC-kit swap of 2026-11-30 (806dc2a): the kit characters were sized for a 1.8 m world while the
    /// heroes stand about 3.2 units tall, and once their humanoid idle plays they turn their back to the unit's forward
    /// (FaceTowards / grid walking). Scales the "Model" child to a target height, turns it 180° when the animated
    /// body faces backwards, and keeps the feet where they were. Idempotent; measured on an animated copy so no pose
    /// is saved. Batch: -executeMethod CastleOfTheD20.Editor.EnemyVisualFix.Apply. Not a CastleOfDice menu builder.
    /// </summary>
    public static class EnemyVisualFix
    {
        const string V = "Assets/PREFABS/Characters/", VN = V + "NewZones/", VU = V + "NPC_UBC/";

        /// <summary>Target heights in world units (heroes ≈ 3.1–3.3, zombie 2.95, skeleton 2.7).</summary>
        public static readonly Dictionary<string, float> PrefabTargets = new Dictionary<string, float>
        {
            { V + "Visual_Enemy_Cultist.prefab", 3.1f },
            { V + "Visual_Boss_Malakor.prefab", 3.4f },        // Shadow Witch (boss and her decoy)
            { V + "Visual_NPC_Pip_Ghost.prefab", 3.0f },
            { V + "Visual_NPC_Aldric_Ghost.prefab", 3.4f },
            { VU + "Visual_HollowReaper.prefab", 3.4f },
            { VU + "Visual_LanternAcolyte.prefab", 3.1f },
            { VU + "Visual_Gourdling.prefab", 2.2f },
            { VU + "Visual_PumpkinBrute.prefab", 4.3f },
            { VN + "Visual_MotherHollow.prefab", 3.0f },
            { VN + "Visual_Mummy.prefab", 3.2f },              // Lord Aldous
            { VN + "Visual_Casimir.prefab", 3.2f },
            // Gemini's NPCs (facing was already right, size was ~2.2; Vili 2026-11-30: "kasvata")
            { VN + "Visual_GrannyBramble.prefab", 2.9f },     // old and stooped
            { VN + "Visual_Elowen.prefab", 3.1f },
            { VN + "Visual_PrisonerA.prefab", 3.1f },
            { VN + "Visual_PrisonerB.prefab", 3.1f },
        };

        /// <summary>Scene-only kit models (SwapSceneModelInside): scene, owner, target height.</summary>
        public static readonly (string scene, string owner, float height)[] SceneTargets =
        {
            ("Assets/Scenes/Zone_5_CastleHall.unity", "Pip_The_Peddler", 3.0f),
            ("Assets/Scenes/Zone_5_CastleHall.unity", "Ghost_Of_Sir_Aldric", 3.4f),
        };

        public struct Plan { public bool flip; public float scale; public float feetShift; public float before, after; }

        /// <summary>Works out the fix for one Model on an animated throw-away copy of its unit.</summary>
        static Plan Measure(GameObject root, Transform model, float target)
        {
            var copy = Object.Instantiate(root);
            copy.hideFlags = HideFlags.DontSave;
            try
            {
                foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                copy.SetActive(true);
                copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var cm = copy.transform.Find(PathFrom(root.transform, model));
                EnemyVisualAudit.SampleIdle(copy);
                var b0 = EnemyVisualAudit.VisualBounds(copy, out _);
                var f = EnemyVisualAudit.ModelForward(copy, out string how);
                var plan = new Plan { flip = how == "human" && Vector3.Dot(f, Vector3.forward) < -0.5f, before = b0.size.y };
                if (plan.flip) cm.localRotation = Quaternion.Euler(0f, 180f, 0f) * cm.localRotation;
                plan.scale = b0.size.y > 0.05f ? target / b0.size.y : 1f;
                cm.localScale *= plan.scale;
                EnemyVisualAudit.SampleIdle(copy);
                var b1 = EnemyVisualAudit.VisualBounds(copy, out _);
                plan.feetShift = b0.min.y - b1.min.y;
                cm.position += Vector3.up * plan.feetShift;
                EnemyVisualAudit.SampleIdle(copy);
                var b2 = EnemyVisualAudit.VisualBounds(copy, out _);
                plan.after = b2.size.y;
                // feet shift in the model parent's space
                plan.feetShift /= Mathf.Max(1e-4f, cm.parent.lossyScale.y);
                return plan;
            }
            finally { Object.DestroyImmediate(copy); }
        }

        /// <summary>The model under a Visual_* root: "Model" (Claude's swap) or the child holding the Animator (Gemini's).</summary>
        public static Transform ModelOf(Transform root)
        {
            var m = root.Find("Model");
            if (m != null) return m;
            foreach (Transform c in root) if (c.GetComponentInChildren<Animator>(true) != null) return c;
            return null;
        }

        static string PathFrom(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) parts.Insert(0, x.name);
            return string.Join("/", parts);
        }

        static void ApplyPlan(Transform model, Plan p)
        {
            if (p.flip) model.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.localRotation;
            model.localScale *= p.scale;
            model.localPosition += Vector3.up * p.feetShift;
        }

        /// <summary>The four visuals made by the swap (MakeVisual) got a per-instance scale in the scenes; the prefab
        /// now carries the height, so those instances go back to scale 1 with their feet where they were.</summary>
        static void NormalizeSceneInstances(System.Text.StringBuilder log)
        {
            var made = PrefabTargets.Keys.Where(k => k.StartsWith(VU)).ToList();
            foreach (var sc in EditorBuildSettings.scenes.Where(s => s.enabled))
            {
                if (sc.path.Contains("Zone_1_")) continue;   // the hand-made village is never saved by a tool
                var scene = EditorSceneManager.OpenScene(sc.path, OpenSceneMode.Single);
                int n = 0;
                foreach (var vis in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "Visuals").ToList())
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(vis.gameObject);
                    if (src == null || !made.Contains(AssetDatabase.GetAssetPath(src))) continue;
                    if ((vis.localScale - Vector3.one).sqrMagnitude < 1e-6f) continue;
                    var unit = vis.parent.gameObject;
                    var copy = Object.Instantiate(unit); copy.hideFlags = HideFlags.DontSave;
                    float before, after;
                    try
                    {
                        foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                        copy.SetActive(true); copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        var cv = copy.transform.Find("Visuals");
                        EnemyVisualAudit.SampleIdle(copy); before = EnemyVisualAudit.VisualBounds(copy, out _).min.y;
                        cv.localScale = Vector3.one;
                        EnemyVisualAudit.SampleIdle(copy); var b = EnemyVisualAudit.VisualBounds(copy, out _); after = b.min.y;
                        log.AppendLine($"  {Path.GetFileNameWithoutExtension(sc.path)}/{unit.name}: scale {vis.localScale.y:F3} -> 1, height now {b.size.y:F2}");
                    }
                    finally { Object.DestroyImmediate(copy); }
                    vis.localScale = Vector3.one;
                    vis.localPosition += Vector3.up * ((before - after) / Mathf.Max(1e-4f, unit.transform.lossyScale.y));
                    n++;
                }
                if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            }
        }

        public static void Apply()
        {
            AssetDatabase.Refresh();
            var log = new System.Text.StringBuilder();
            // a scene to stage the measuring copies in
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var kv in PrefabTargets)
            {
                var root = PrefabUtility.LoadPrefabContents(kv.Key);
                try
                {
                    var model = ModelOf(root.transform);
                    if (model == null) { log.AppendLine("MISSING Model in " + kv.Key); continue; }
                    // measure on a copy in the staging scene
                    var tmp = Object.Instantiate(root); tmp.name = root.name;
                    var plan = Measure(tmp, ModelOf(tmp.transform), kv.Value);
                    Object.DestroyImmediate(tmp);
                    if (IsNoOp(plan)) { log.AppendLine($"{Path.GetFileName(kv.Key)}: ok ({plan.before:F2})"); continue; }
                    ApplyPlan(model, plan);
                    PrefabUtility.SaveAsPrefabAsset(root, kv.Key);
                    log.AppendLine($"{Path.GetFileName(kv.Key)}: {plan.before:F2} -> {plan.after:F2} (x{plan.scale:F3}) flip {plan.flip} feet {plan.feetShift:+0.00;-0.00}");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            NormalizeSceneInstances(log);
            foreach (var group in SceneTargets.GroupBy(t => t.scene))
            {
                var scene = EditorSceneManager.OpenScene(group.Key, OpenSceneMode.Single);
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
                int changed = 0;
                foreach (var (_, owner, h) in group)
                {
                    var unit = all.FirstOrDefault(t => t.name == owner);
                    var model = unit ? unit.Find("Visuals/Model") : null;
                    if (model == null) { log.AppendLine("MISSING " + owner + "/Visuals/Model"); continue; }
                    var plan = Measure(unit.gameObject, model, h);
                    if (IsNoOp(plan)) { log.AppendLine($"{owner}: ok ({plan.before:F2})"); continue; }
                    ApplyPlan(model, plan); changed++;
                    log.AppendLine($"{owner}: {plan.before:F2} -> {plan.after:F2} (x{plan.scale:F3}) flip {plan.flip} feet {plan.feetShift:+0.00;-0.00}");
                }
                if (changed > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            }
            WriteLog(log);
        }

        /// <summary>Already right: nothing to save (avoids float-noise rewrites).</summary>
        static bool IsNoOp(Plan p) => !p.flip && Mathf.Abs(p.scale - 1f) < 0.005f && Mathf.Abs(p.feetShift) < 0.005f;

        static void WriteLog(System.Text.StringBuilder log)
        {
            Debug.Log("[EnemyVisualFix]\n" + log);
            Directory.CreateDirectory(EnemyVisualAudit.ShotDir);
            File.WriteAllText(Path.Combine(EnemyVisualAudit.ShotDir, "fix.txt"), log.ToString());
        }
    }
}
