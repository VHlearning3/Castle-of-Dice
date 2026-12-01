using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Seated tavern guests (Zone_Tavern). Audit samples each guest's looping state on its real animator and
    /// reports the pelvis and thighs against the nearest chair seat. Batch:
    /// -executeMethod CastleOfTheD20.Editor.TavernPatronSit.Audit
    /// </summary>
    public static class TavernPatronSit
    {
        public const string ScenePath = "Assets/Scenes/Zone_Tavern.unity";
        public const string ShotsDir = "D:/Unity/_shots/2026-12-01_tavern-sit";

        /// <summary>The four guests' own UBC animators (NPC_UBC/NPC_Patron*_Animator, used by the standalone
        /// NPC_Patron* prefabs) lacked the tavern states, so anything using them stood. The game's tavern prefabs
        /// play NPC_Tavern_Patron_Animator; this gives the UBC animators the same four Humanoid clips.</summary>
        public static readonly string[] UbcControllers =
        {
            "Assets/Characters/Animators/NPC_UBC/NPC_PatronFarmer_Animator.controller",
            "Assets/Characters/Animators/NPC_UBC/NPC_PatronElder_Animator.controller",
            "Assets/Characters/Animators/NPC_UBC/NPC_PatronLass_Animator.controller",
            "Assets/Characters/Animators/NPC_UBC/NPC_PatronSellsword_Animator.controller",
        };
        public const string TavernController = "Assets/Characters/Animators/NPC_Tavern_Patron_Animator.controller";
        public static readonly string[] TavernStates =
            { TavernPatron.SitIdle, TavernPatron.SitDrink, TavernPatron.StandIdle, TavernPatron.StandDrink };

        public static void AddSitStates()
        {
            var source = AssetDatabase.LoadAssetAtPath<AnimatorController>(TavernController);
            foreach (string path in UbcControllers)
            {
                var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (ac == null) { Debug.LogError("[TavernPatronSit] missing " + path); continue; }
                AnimatorStateMachine sm = ac.layers[0].stateMachine;
                for (int i = 0; i < TavernStates.Length; i++)
                {
                    string name = TavernStates[i];
                    if (sm.states.Any(s => s.state.name == name)) continue;
                    AnimatorState st = sm.AddState(name, new Vector3(520f, 40f + 60f * i, 0f));
                    st.motion = ClipFor(source, name);
                    st.writeDefaultValues = true;
                }
                EditorUtility.SetDirty(ac);
                Debug.Log("[TavernPatronSit] tavern states in " + ac.name);
            }
            AssetDatabase.SaveAssets();
        }

        public static void SceneAudit()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var sb = new StringBuilder("[TavernPatronSit] scene\n");
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                Dump(root.transform, 0, sb);
            File.WriteAllText(ShotsDir + "/scene_dump.txt", sb.ToString());
            Debug.Log("[TavernPatronSit] scene dump written");
        }

        private static void Dump(Transform t, int depth, StringBuilder sb)
        {
            sb.Append(new string(' ', depth * 2)).Append(t.name)
              .Append($" p={t.position:F2} s={t.lossyScale:F2} r={t.eulerAngles.y:F0}");
            string src = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
            if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) sb.Append(" [prefab ").Append(src).Append(']');
            var r = t.GetComponent<Renderer>();
            if (r != null) sb.Append(" mats=").Append(string.Join("|", r.sharedMaterials.Where(m => m).Select(m => m.name + ":" + m.shader.name)))
                             .Append($" b={r.bounds.min:F1}..{r.bounds.max:F1}");
            var cs = t.GetComponents<Component>().Where(c => c != null && !(c is Transform) && !(c is Renderer) && !(c is MeshFilter)).Select(c => c.GetType().Name);
            sb.Append(" {").Append(string.Join(",", cs)).Append("}\n");
            if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && depth > 0 && t.GetComponentInChildren<SkinnedMeshRenderer>()) return;
            if (t.GetComponent<Animator>() != null) return;
            foreach (Transform c in t) Dump(c, depth + 1, sb);
        }

        public static void Audit()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var sb = new StringBuilder("[TavernPatronSit] audit\n");
            foreach (TavernPatron p in Object.FindObjectsByType<TavernPatron>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                sb.AppendLine(Describe(p));
            Debug.Log(sb.ToString());
        }

        public static string Describe(TavernPatron p)
        {
            Animator a = p.GetComponentInChildren<Animator>(true);
            var sb = new StringBuilder();
            sb.Append($"{p.name} pos={p.transform.position} state={p.State}");
            if (a == null) return sb.Append(" NO ANIMATOR").ToString();
            var ac = a.runtimeAnimatorController as AnimatorController;
            sb.Append($" anim@{a.gameObject.name} ctrl={(ac ? ac.name : "null")} avatar={(a.avatar ? a.avatar.name : "null")} human={(a.avatar && a.avatar.isHuman)} scale={a.transform.lossyScale.y:F3}");
            AnimationClip clip = ClipFor(ac, p.State);
            sb.Append($" clip={(clip ? clip.name : "MISSING STATE")}");
            if (clip == null || a.avatar == null || !a.avatar.isHuman) return sb.ToString();

            AnimationMode.StartAnimationMode();
            try
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(a.gameObject, clip, clip.length * 0.3f);
                AnimationMode.EndSampling();
                Transform hips = a.GetBoneTransform(HumanBodyBones.Hips);
                Transform knee = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                Transform foot = a.GetBoneTransform(HumanBodyBones.LeftFoot);
                Bounds b = Posed(p.gameObject);
                sb.Append($" hipsY={hips.position.y:F2} kneeY={knee.position.y:F2} footY={foot.position.y:F2} meshMinY={b.min.y:F2} topY={b.max.y:F2}");
                Collider seat = NearestSeat(p.transform.position);
                if (seat != null) sb.Append($" seat={seat.name} seatTop={seat.bounds.max.y:F2} seatCentre={seat.bounds.center}");
                else sb.Append(" seat=none");
                Physics.SyncTransforms();
                foreach (Vector3 off in new[] { Vector3.zero, p.transform.forward * 0.3f, -p.transform.forward * 0.3f })
                {
                    Vector3 from = p.transform.position + off + Vector3.up * 1.6f;
                    var hits = Physics.RaycastAll(from, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !h.transform.IsChildOf(p.transform)).OrderBy(h => h.distance).ToArray();
                    sb.Append($"\n    ray{off:F1}: " + string.Join(", ", hits.Select(h => $"{Path(h.collider.transform)}@{h.point.y:F2}")));
                }
                foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.transform.IsChildOf(p.transform)) continue;
                    Vector3 d = r.bounds.center - p.transform.position; d.y = 0f;
                    if (d.magnitude < 2.5f && r.bounds.size.magnitude < 6f)
                        sb.Append($"\n    near {Path(r.transform)} min={r.bounds.min:F2} max={r.bounds.max:F2}");
                }
            }
            finally { AnimationMode.StopAnimationMode(); }
            return sb.ToString();
        }

        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        public static AnimationClip ClipFor(AnimatorController ac, string state)
        {
            if (ac == null) return null;
            var s = ac.layers[0].stateMachine.states.FirstOrDefault(x => x.state.name == state).state;
            return s ? s.motion as AnimationClip : null;
        }

        private static Bounds Posed(GameObject go)
        {
            Bounds b = default; bool any = false;
            foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh(); r.BakeMesh(m, true);
                foreach (Vector3 v in m.vertices)
                {
                    Vector3 w = r.transform.TransformPoint(v);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                }
                Object.DestroyImmediate(m);
            }
            return b;
        }

        /// <summary>Nearest renderer/collider named like a chair or bench within 1.5 m (horizontal).</summary>
        public static Collider NearestSeat(Vector3 at)
        {
            Collider best = null; float bd = 1.5f;
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                string n = c.name.ToLowerInvariant();
                if (!(n.Contains("chair") || n.Contains("bench") || n.Contains("stool") || n.Contains("seat"))) continue;
                Vector3 d = c.bounds.center - at; d.y = 0f;
                if (d.magnitude < bd) { bd = d.magnitude; best = c; }
            }
            return best;
        }

        public static void Shots()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(ShotsDir);
            var patrons = Object.FindObjectsByType<TavernPatron>(FindObjectsSortMode.None);
            AnimationMode.StartAnimationMode();
            try
            {
                // pose every animated character at once (guests in their state, everyone else in their first state)
                AnimationMode.BeginSampling();
                foreach (Animator a in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
                {
                    var ac = a.runtimeAnimatorController as AnimatorController;
                    if (ac == null || a.avatar == null) continue;
                    TavernPatron p = a.GetComponentInParent<TavernPatron>();
                    AnimationClip clip = p != null ? ClipFor(ac, p.State)
                        : ac.layers[0].stateMachine.defaultState?.motion as AnimationClip;
                    if (clip != null) AnimationMode.SampleAnimationClip(a.gameObject, clip, clip.length * 0.3f);
                }
                AnimationMode.EndSampling();
                foreach (TavernPatron p in patrons)
                {
                    Vector3 c = p.transform.position + Vector3.up * 1.4f;
                    Vector3 side = p.transform.right;
                    Render(c + side * 4.2f + Vector3.up * 0.4f, c, $"{ShotsDir}/{p.name}_side.png");
                    Render(c + p.transform.forward * 4.2f + side * 1.5f + Vector3.up * 1.2f, c, $"{ShotsDir}/{p.name}_front.png");
                    Render(c - p.transform.forward * 4.2f - side * 1.5f + Vector3.up * 1.6f, c, $"{ShotsDir}/{p.name}_back.png");
                }
                Render(new Vector3(-3f, 11f, 6f), new Vector3(-4.5f, 1f, -3f), $"{ShotsDir}/_overview.png");
                // the whole room from above each corner, walls of that side hidden like the game camera does
                (string n, Vector3 eye, Vector3 at, string[] hide)[] views =
                {
                    ("_room_SW", new Vector3(-22f, 24f, -22f), new Vector3(0f, 1f, 0f), new[] { "Wall_South_West", "Wall_South_East", "Wall_South_Lintel", "Wall_West" }),
                    ("_room_SE", new Vector3(22f, 24f, -22f), new Vector3(0f, 1f, 0f), new[] { "Wall_South_West", "Wall_South_East", "Wall_South_Lintel", "Wall_East" }),
                    ("_room_NW", new Vector3(-20f, 24f, 22f), new Vector3(0f, 1f, -1f), new[] { "Wall_North", "Wall_West" }),
                    ("_gallery", new Vector3(4f, 15f, -6f), new Vector3(-2f, 5.5f, 8f), new string[0]),
                };
                foreach (var v in views)
                {
                    var hidden = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                        .Where(r => v.hide.Any(h => r.transform.name == h || (r.transform.parent && r.transform.parent.name == h))).ToList();
                    hidden.ForEach(r => r.enabled = false);
                    Render(v.eye, v.at, $"{ShotsDir}/{v.n}.png");
                    hidden.ForEach(r => r.enabled = true);
                }
            }
            finally { AnimationMode.StopAnimationMode(); }
            Debug.Log("[TavernPatronSit] shots -> " + ShotsDir);
        }

        private static void Render(Vector3 from, Vector3 look, string file)
        {
            var go = new GameObject("SitShotCam");
            try
            {
                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = 45f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
                go.transform.position = from; go.transform.LookAt(look);
                var rt = new RenderTexture(1280, 800, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
                File.WriteAllBytes(file, tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
                Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
