using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CastleOfTheD20.Combat;
using CastleOfTheD20.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Village NPCs next to the heroes (Vili 2026-11-30: "kaikki kylän NPC:t ovat liian lyhyitä"). Audit is read-only:
    /// it opens the village and tavern scenes, never saves them, and lists every character (Animator) that is not a hero
    /// or an enemy with its height, prefab source and scales.
    /// Batch: -executeMethod CastleOfTheD20.Editor.VillageNpcScale.Audit. Not a CastleOfDice menu builder.
    /// </summary>
    public static class VillageNpcScale
    {
        public const string ShotDir = @"D:\Unity\_shots\2026-11-30_village-npc-scale";
        public static readonly string[] Scenes = { "Assets/Scenes/Zone_1_VillageAndCellar.unity", "Assets/Scenes/Zone_Tavern.unity" };

        static string Inv(string fmt, params object[] a) => string.Format(System.Globalization.CultureInfo.InvariantCulture, fmt, a);

        static string PathOf(Transform t) { var s = t.name; for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s; return s; }

        /// <summary>The character roots in a scene: the topmost object above each Animator that is not a hero or enemy.</summary>
        public static List<GameObject> Characters(UnityEngine.SceneManagement.Scene scene)
        {
            var list = new List<GameObject>();
            foreach (var anim in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Animator>(true)))
            {
                if (anim.GetComponentInParent<CombatUnit>(true) != null && anim.GetComponentInParent<NpcBrawlerUnit>(true) == null) continue;
                if (anim.GetComponentInParent<HeroClassModels>(true) != null) continue;
                // the unit: the nearest parent carrying an Interactable, otherwise the outermost prefab instance root
                Transform root = anim.GetComponentInParent<Interactable>(true)?.transform;
                if (root == null) root = PrefabUtility.GetOutermostPrefabInstanceRoot(anim.gameObject)?.transform ?? anim.transform;
                if (!list.Contains(root.gameObject)) list.Add(root.gameObject);
            }
            return list;
        }

        const string N = "Assets/PREFABS/NPCs/", T = N + "Tavern/";

        /// <summary>Target heights in world units (heroes ≈ 3.1–3.3). Elders a little shorter, the smith and the sellsword tallest.</summary>
        public static readonly Dictionary<string, float> PrefabTargets = new Dictionary<string, float>
        {
            { N + "NPC_Baldur_Smith.prefab", 3.1f },
            { N + "NPC_Barnaby_3dmodel.prefab", 3.1f },
            { N + "NPC_Mirabel_3dmodel.prefab", 3.0f },
            { N + "NPC_Othelia_3dmodel.prefab", 2.95f },
            { N + "NPC_Elf_Waitress.prefab", 3.0f },
            { T + "Patron_Farmer.prefab", 3.0f },
            { T + "Patron_Elder.prefab", 2.9f },
            { T + "Patron_Lass.prefab", 2.95f },
            { T + "Patron_Sellsword.prefab", 3.1f },
        };

        /// <summary>Kept at their own feet offset: the waitress walks on the NavMesh (her root follows it) and the
        /// sellsword already stands within 0.04 of the floor.</summary>
        static readonly HashSet<string> Floating = new HashSet<string> { N + "NPC_Elf_Waitress.prefab", T + "Patron_Sellsword.prefab" };

        /// <summary>What gets scaled: the "Visuals" child, else the child holding the Animator.</summary>
        public static Transform ScaledPart(Transform root)
        {
            var v = root.Find("Visuals");
            if (v != null) return v;
            foreach (Transform c in root) if (c.GetComponentInChildren<Animator>(true) != null) return c;
            return null;
        }

        static string RelPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) parts.Insert(0, x.name);
            return string.Join("/", parts);
        }

        static Bounds Posed(GameObject go) { EnemyVisualAudit.SampleIdle(go); return EnemyVisualAudit.VisualBounds(go, out _); }

        /// <summary>Scale and feet shift (in the part's parent space) that bring the idle pose to the target height.</summary>
        static (float scale, float feet, float before, float after) Measure(GameObject root, string partPath, float target, bool ground)
        {
            var copy = Object.Instantiate(root); copy.hideFlags = HideFlags.DontSave;
            try
            {
                foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                copy.SetActive(true);
                copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var part = copy.transform.Find(partPath);
                var b0 = Posed(copy);
                float s = b0.size.y > 0.05f ? target / b0.size.y : 1f;
                part.localScale *= s;
                var b1 = Posed(copy);
                float shift = b0.min.y - b1.min.y;
                part.position += Vector3.up * shift;
                var b2 = Posed(copy);
                // standing NPCs were placed with their root on the ground but the soles hovered 0.1-0.2 above it
                if (ground && b2.min.y > 0.03f) { part.position += Vector3.down * (b2.min.y - 0.01f); shift -= b2.min.y - 0.01f; b2 = Posed(copy); }
                return (s, shift / Mathf.Max(1e-4f, part.parent.lossyScale.y), b0.size.y, b2.size.y);
            }
            finally { Object.DestroyImmediate(copy); }
        }

        /// <summary>Scales the prefabs' visuals (feet kept) and grows their click capsules to the new height.
        /// Batch: -executeMethod CastleOfTheD20.Editor.VillageNpcScale.Apply. Scenes are not saved.</summary>
        public static void Apply()
        {
            AssetDatabase.Refresh();
            var log = new StringBuilder();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var kv in PrefabTargets)
            {
                var root = PrefabUtility.LoadPrefabContents(kv.Key);
                try
                {
                    var part = ScaledPart(root.transform);
                    if (part == null) { log.AppendLine("MISSING visuals in " + kv.Key); continue; }
                    var tmp = Object.Instantiate(root); tmp.name = root.name;
                    var m = Measure(tmp, RelPath(root.transform, part), kv.Value, !Floating.Contains(kv.Key));
                    Object.DestroyImmediate(tmp);
                    bool noop = Mathf.Abs(m.scale - 1f) < 0.005f && Mathf.Abs(m.feet) < 0.005f;
                    if (!noop)
                    {
                        part.localScale *= m.scale;
                        part.localPosition += Vector3.up * m.feet;
                    }
                    // the click capsule covers the whole body: same bottom, top at the new height
                    string colNote = "";
                    var cap = root.GetComponent<CapsuleCollider>();
                    if (cap != null && cap.direction == 1)
                    {
                        float bottom = cap.center.y - cap.height * 0.5f;
                        float h = Mathf.Round(kv.Value * 100f) / 100f;
                        if (Mathf.Abs(cap.height - h) > 0.01f)
                        {
                            colNote = Inv(" capsule {0:F2} -> {1:F2}", cap.height, h);
                            cap.height = h; cap.center = new Vector3(cap.center.x, bottom + h * 0.5f, cap.center.z);
                            noop = false;
                        }
                    }
                    if (noop) { log.AppendLine(Inv("{0}: ok ({1:F2})", Path.GetFileName(kv.Key), m.before)); continue; }
                    PrefabUtility.SaveAsPrefabAsset(root, kv.Key);
                    log.AppendLine(Inv("{0}: {1:F2} -> {2:F2} (x{3:F3}) feet {4:+0.000;-0.000}{5}", Path.GetFileName(kv.Key), m.before, m.after, m.scale, m.feet, colNote));
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(ShotDir, "apply.txt"), log.ToString());
            Debug.Log("[VillageNpcScale] Apply\n" + log);
        }

        /// <summary>
        /// Clearance and review shots, scenes never saved: every static mesh gets a throw-away MeshCollider so roofs and
        /// awnings without colliders count too. For each character it reports what is above its head up to the new height
        /// (and what was above the old head), the ground gap under the feet, and for the tavern waitress the overhead
        /// along her walk between the stops. Shots: the character in place with Maren (Cleric, 3.2) beside it.
        /// Batch: -executeMethod CastleOfTheD20.Editor.VillageNpcScale.Check [-before]
        /// </summary>
        public static void Check()
        {
            bool before = System.Environment.GetCommandLineArgs().Contains("-before");
            var sb = new StringBuilder();
            Directory.CreateDirectory(ShotDir);
            var heroAsset = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyVisualAudit.HeroPrefab);
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string sn = Path.GetFileNameWithoutExtension(path);
                var chars = Characters(scene);
                if (before)
                    foreach (var go in chars)
                    {
                        // the village prefabs had their visuals at scale 1 / position 0, the blonde elf at root scale 1.5
                        var part = ScaledPart(go.transform);
                        if (go.name == "NPC_Blonde_Elf") go.transform.localScale = Vector3.one * 1.5f;
                        else if (part != null && part.name == "Visuals") { part.localScale = Vector3.one; part.localPosition = Vector3.zero; }
                    }
                foreach (var go in chars) EnemyVisualAudit.SampleIdle(go);
                // temporary colliders on everything that renders but cannot be hit
                var charSet = new HashSet<Transform>(chars.SelectMany(c => c.GetComponentsInChildren<Transform>(true)));
                foreach (var mf in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>(false)))
                {
                    if (charSet.Contains(mf.transform) || mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                    var r = mf.GetComponent<MeshRenderer>(); if (r == null || !r.enabled) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
                }
                Physics.SyncTransforms();
                foreach (var go in chars)
                {
                    var b = EnemyVisualAudit.VisualBounds(go, out bool any); if (!any) continue;
                    var own = new HashSet<Collider>(go.GetComponentsInChildren<Collider>(true));
                    var centre = new Vector3(go.transform.position.x, 0f, go.transform.position.z);
                    string over = Overhead(centre, b.min.y, b.max.y, own);
                    float gap = GroundGap(centre, b.min.y, own);
                    sb.AppendLine(Inv("{0}\t{1}\th {2:F2}\ttop {3:F2}\tground gap {4:F2}\toverhead {5}", sn, go.name, b.size.y, b.max.y, gap, over));
                    Shot(sn, go, b, heroAsset, before ? "before" : "after");
                    var waitress = go.GetComponent<TavernWaitress>();
                    if (waitress != null && waitress.Stops != null)
                    {
                        var pts = waitress.Stops.Where(s => s != null).Select(s => s.position).ToList();
                        float h = b.size.y; int blocked = 0; var names = new HashSet<string>();
                        for (int i = 0; i < pts.Count; i++)
                            for (float t = 0f; t < 1f; t += 0.1f)
                            {
                                var p = Vector3.Lerp(pts[i], pts[(i + 1) % pts.Count], t);
                                if (!Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var gh, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                                string o = Overhead(new Vector3(p.x, 0f, p.z), gh.point.y, gh.point.y + h, own);
                                if (o != "clear") { blocked++; names.Add(o); }
                            }
                        sb.AppendLine(Inv("{0}\t{1} walk\tsamples blocked {2}\t{3}", sn, go.name, blocked, string.Join(" | ", names)));
                    }
                }
            }
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            File.WriteAllText(Path.Combine(ShotDir, before ? "check_before.tsv" : "check.tsv"), sb.ToString());
            Debug.Log("[VillageNpcScale] Check\n" + sb);
        }

        /// <summary>The lowest thing above the head column (five rays, 0.3 apart) between knee height and the top, or "clear".</summary>
        static string Overhead(Vector3 xz, float feet, float top, HashSet<Collider> own)
        {
            float bestY = float.MaxValue; string best = "clear";
            foreach (var off in new[] { Vector3.zero, Vector3.right * 0.3f, Vector3.left * 0.3f, Vector3.forward * 0.3f, Vector3.back * 0.3f })
            {
                var from = new Vector3(xz.x, feet + 1.2f, xz.z) + off;
                foreach (var h in Physics.RaycastAll(from, Vector3.up, top + 0.05f - from.y, ~0, QueryTriggerInteraction.Ignore))
                    if (!own.Contains(h.collider) && h.point.y < bestY) { bestY = h.point.y; best = Inv("{0} at {1:F2} above feet", h.collider.name, h.point.y - feet); }
            }
            return best;
        }

        static float GroundGap(Vector3 xz, float feet, HashSet<Collider> own)
        {
            var from = new Vector3(xz.x, feet + 0.6f, xz.z);
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!own.Contains(h.collider)) return feet - h.point.y;
            return float.NaN;
        }

        /// <summary>Two shots of the character in its own scene: a game-like three-quarter view and a level side view,
        /// with Maren (Cleric, 3.2 tall) standing 1.8 m to its right on the same ground.</summary>
        static void Shot(string sn, GameObject go, Bounds b, GameObject heroAsset, string tag)
        {
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroAsset);
            foreach (var mb in hero.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            foreach (var c in hero.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var hcm = hero.GetComponentInChildren<HeroClassModels>(true);
            foreach (Transform m in hcm.transform.Find("Visuals") ?? hcm.transform) m.gameObject.SetActive(m.name == "Cleric_Model");
            var right = go.transform.right; right.y = 0; right.Normalize();
            hero.transform.SetPositionAndRotation(go.transform.position + right * 1.8f, go.transform.rotation);
            EnemyVisualAudit.SampleIdle(hero);
            var hb = EnemyVisualAudit.VisualBounds(hero, out bool hany);
            if (hany) hero.transform.position += Vector3.up * (b.min.y - hb.min.y);
            var fwd = go.transform.forward; fwd.y = 0; fwd.Normalize();
            Vector3 mid = new Vector3(b.center.x, b.min.y + 1.6f, b.center.z) + right * 0.9f;
            var camGo = new GameObject("CheckCam") { hideFlags = HideFlags.DontSave };
            var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 40f; cam.nearClipPlane = 0.1f;
            foreach (var (dir, up, dist, view) in new[] { (fwd + right * 0.5f, 0.55f, 9f, "game"), (fwd, 0.05f, 7.5f, "front") })
            {
                var d = dir.normalized;
                cam.transform.position = mid + d * dist + Vector3.up * dist * up;
                cam.transform.LookAt(mid);
                var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(ShotDir, $"{sn}_{go.name}_{view}_{tag}.png"), tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
                Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(hero);
        }

        public static void Audit()
        {
            var sb = new StringBuilder();
            Directory.CreateDirectory(ShotDir);
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var go in Characters(scene))
                {
                    var copy = Object.Instantiate(go); copy.hideFlags = HideFlags.DontSave;
                    foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                    copy.SetActive(true);
                    copy.transform.SetPositionAndRotation(new Vector3(0, 600, 0), Quaternion.identity);
                    copy.transform.localScale = go.transform.lossyScale;
                    EnemyVisualAudit.SampleIdle(copy);
                    var b = EnemyVisualAudit.VisualBounds(copy, out bool any);
                    Object.DestroyImmediate(copy);
                    var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                    var anim = go.GetComponentInChildren<Animator>(true);
                    var asrc = anim ? PrefabUtility.GetCorrespondingObjectFromOriginalSource(anim.gameObject) : null;
                    var col = go.GetComponent<Collider>();
                    sb.AppendLine(Inv("{0}\t{1}\th {2:F2}\tfeet {3:F2}\tlossy {4:F3}\tprefab {5}\tanimPrefab {6}\tanimPath {7}\tcol {8}\tactive {9}",
                        Path.GetFileNameWithoutExtension(path), PathOf(go.transform), any ? b.size.y : 0f, any ? b.min.y - 600f : 0f,
                        go.transform.lossyScale.y, src ? AssetDatabase.GetAssetPath(src) : "-", asrc ? AssetDatabase.GetAssetPath(asrc) : "-",
                        anim ? PathOf(anim.transform).Substring(PathOf(go.transform).Length) : "-",
                        col ? col.GetType().Name + " " + col.bounds.size.ToString("F2") : "-", go.activeInHierarchy));
                }
            }
            File.WriteAllText(Path.Combine(ShotDir, "audit.tsv"), sb.ToString());
            Debug.Log("[VillageNpcScale]\n" + sb);
        }
    }
}
