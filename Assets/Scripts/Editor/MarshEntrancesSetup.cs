using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Believable entrances for Blackfen Marsh and Vargrave Manor (Vili 2026-11-30): the marsh's ferry gets a landing
    /// stage with a moored punt, the way to Elowen's Tower leaves through a timber gate in the east palisade (with a
    /// torch-lit path to it and a water gate where the stream leaves the fen), and the manor gains its grounds: the
    /// ferry lands at a dock, a path climbs through the walled forecourt and the front door stands open.
    /// <para>Batch only, not in the CastleOfDice menu:
    /// <c>-executeMethod CastleOfTheD20.Editor.MarshEntrancesSetup.BatchSetup</c> (add <c>-shots &lt;folder&gt;</c>
    /// for review shots). It edits the two scenes in place and touches only its own roots
    /// (<see cref="MarshRoot"/>, <see cref="ManorRoot"/>), the doors and spawn points it moves, the marsh's old ferry
    /// boat and east palisade run, and the manor's front door leaf. Re-running rebuilds its own roots only.</para>
    /// </summary>
    public static class MarshEntrancesSetup
    {
        public const string MarshScene = "Assets/Scenes/Zone_8_BlackfenMarsh.unity";
        public const string ManorScene = "Assets/Scenes/Zone_9_VargraveManor.unity";
        public const string MarshRoot = "Marsh_Entrances";
        public const string ManorRoot = "Manor_Grounds";
        private const string MeshFolder = "Assets/Models/MarshEntrances";
        private const string SwampFbx = "Assets/Models/NewZones/Swamp.fbx";

        private static Transform root;
        private static System.Random rng;

        public static void BatchSetup()
        {
            bool ok = true;
            try
            {
                BuildMarsh();
                BuildManor();
                AssetDatabase.SaveAssets();
                string shots = MarshEntrancesSurvey.Arg("-shots", null);
                if (!string.IsNullOrEmpty(shots)) MarshEntrancesShots.Capture(shots);
            }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        #region Shared helpers

        private static Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/NewZones/" + n + ".mat");
        private static Material PM(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/LowPolyVillageAll/Omat Materials/" + n + ".mat");

        private static readonly Dictionary<string, string> PackMaterials = new Dictionary<string, string>
        {
            { "Stone_fence", "M_Stone_fence" }, { "Pillars_arch", "M_Pillars_arch" }, { "Lampposts", "M_LampPost" },
            { "Streetlight", "M_Street_light" }, { "Well", "M_Well" }, { "Plants", "M_BushesJAflowers" },
            { "Fence_wooden", "M_Fence" }, { "Barrel", "M_Barrel" }, { "Boxes", "M_BoxeS" }, { "Ruined_walls", "M_Ruined_walls" },
            { "Tiles", "M_Stone_tiles" }, { "Stairs_amall", "M_Stairs_small" }, { "Plant", "M_Plant" }, { "Rocks_1_2", "M_Rocks_1_2" },
            { "Rocks_3_4", "M_Rocks_3_4" },
        };

        private static Transform Root(Scene scene, string name)
        {
            foreach (GameObject g in scene.GetRootGameObjects())
            {
                if (g.name != name) continue;
                // doors and spawn points living in the old root go back to the zone content before it is rebuilt
                Transform content = GameObject.Find("Vargrave_Content").transform;
                foreach (DoorTeleporter d in g.GetComponentsInChildren<DoorTeleporter>(true)) d.transform.SetParent(content, true);
                Object.DestroyImmediate(g);
            }
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        private static Transform Group(string name, Transform parent)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        private static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat, bool collider = false, float yaw = 0f, float pitch = 0f, float roll = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(pitch, yaw, roll));
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>An invisible wall on layer 2 (no clicks, not in the NavMesh) that the hero still bumps into.</summary>
        private static GameObject Blocker(string name, Transform parent, Vector3 center, Vector3 size, float yaw = 0f)
        {
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// <summary>Solid (navigable) collider without a renderer.</summary>
        private static GameObject Solid(string name, Transform parent, Vector3 center, Vector3 size, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private static float Ground(float x, float z)
        {
            float best = float.MinValue;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(x, 40f, z), Vector3.down, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (root != null && h.collider.transform.IsChildOf(root)) continue;
                if (h.collider.name == "Safety_Floor") continue;
                if (h.point.y > best) best = h.point.y;
            }
            return best == float.MinValue ? 0f : best;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>Places a LowPolyVillageAll model with its pack material, standing on <paramref name="floorY"/>.</summary>
        private static GameObject Pack(string model, string name, Transform parent, Vector3 at, float yaw, float scale, bool boxCollider = false)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LowPolyVillageAll/Models/" + model + ".FBX");
            if (src == null) { Debug.LogWarning("[MarshEntrances] missing pack model " + model); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            foreach (Transform c in go.GetComponentsInChildren<Transform>(true))
            {
                if (c != go.transform && c.name.StartsWith("UCX_")) c.gameObject.SetActive(false);
            }
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (PackMaterials.TryGetValue(mats[i].name, out string own) && PM(own) != null) mats[i] = PM(own);
                }
                r.sharedMaterials = mats;
            }
            Bounds b = WorldBounds(go);
            go.transform.position += Vector3.up * (at.y - b.min.y);
            if (boxCollider)
            {
                b = WorldBounds(go);
                var box = go.AddComponent<BoxCollider>();
                box.center = go.transform.InverseTransformPoint(b.center);
                Vector3 s = go.transform.lossyScale;
                Vector3 local = Quaternion.Inverse(go.transform.rotation) * b.size;
                box.size = new Vector3(Mathf.Abs(local.x) / s.x, b.size.y / s.y, Mathf.Abs(local.z) / s.z);
            }
            return go;
        }

        private static GameObject swampAsset;

        /// <summary>A copy of one part of the marsh's own Blender model (trees, torches, rocks), centred on x/z, on the ground.</summary>
        private static GameObject SwampPiece(string child, string name, Transform parent, float x, float z, float groundY, float yaw, float scale = 1f, float sink = 0.1f)
        {
            if (swampAsset == null) swampAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SwampFbx);
            Transform src = swampAsset != null ? swampAsset.transform.Find(child) : null;
            if (src == null) { Debug.LogWarning("[MarshEntrances] missing swamp part " + child); return null; }
            GameObject go = Object.Instantiate(src.gameObject);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * src.localRotation;
            go.transform.localScale = src.localScale * 1.5f * scale; // the marsh model is imported at 1.5
            go.transform.position = Vector3.zero;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Bounds b = WorldBounds(go);
            go.transform.position = new Vector3(x - b.center.x, groundY - sink - b.min.y, z - b.center.z);
            return go;
        }

        private static GameObject Light(string name, Transform parent, Vector3 at, float range, float intensity, bool flicker = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.66f, 0.32f);
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            if (flicker) go.AddComponent<LightFlicker>().Amount = 0.08f;
            return go;
        }

        /// <summary>An iron lantern with warm glass and its own light.</summary>
        private static Transform Lantern(string name, Transform parent, Vector3 at, float size = 1f, float range = 7f, float intensity = 1.8f)
        {
            Transform g = Group(name, parent);
            g.position = at;
            Material iron = M("M_Manor_Iron"), glass = M("M_Manor_LanternGlass");
            Box("Cap", g, at + new Vector3(0f, 0.36f, 0f) * size, new Vector3(0.42f, 0.08f, 0.42f) * size, iron);
            Box("Roof", g, at + new Vector3(0f, 0.44f, 0f) * size, new Vector3(0.26f, 0.12f, 0.26f) * size, iron, false, 45f);
            Box("Glass", g, at, new Vector3(0.3f, 0.6f, 0.3f) * size, glass);
            Box("Base", g, at - new Vector3(0f, 0.34f, 0f) * size, new Vector3(0.38f, 0.08f, 0.38f) * size, iron);
            Light("Light", g, at, range, intensity);
            return g;
        }

        private static void SaveMesh(Mesh mesh, string name)
        {
            System.IO.Directory.CreateDirectory(MeshFolder);
            string path = MeshFolder + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
        }

        /// <summary>A flat-shaded mesh object (each quad its own vertices) saved as an asset.</summary>
        private class MeshBuild
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int k = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                UV.Add(new Vector2(a.x + a.z, a.y)); UV.Add(new Vector2(b.x + b.z, b.y)); UV.Add(new Vector2(c.x + c.z, c.y)); UV.Add(new Vector2(d.x + d.z, d.y));
                T.Add(k); T.Add(k + 1); T.Add(k + 2); T.Add(k); T.Add(k + 2); T.Add(k + 3);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int k = V.Count;
                V.Add(a); V.Add(b); V.Add(c);
                UV.Add(new Vector2(a.x + a.z, a.y)); UV.Add(new Vector2(b.x + b.z, b.y)); UV.Add(new Vector2(c.x + c.z, c.y));
                T.Add(k); T.Add(k + 1); T.Add(k + 2);
            }

            public GameObject Make(string name, Transform parent, Material mat, Vector3 position, Quaternion rotation, bool collider = false)
            {
                var mesh = new Mesh { name = name + "_Mesh" };
                mesh.SetVertices(V);
                mesh.SetUVs(0, UV);
                mesh.SetTriangles(T, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                SaveMesh(mesh, name);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(position, rotation);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return go;
            }
        }

        /// <summary>
        /// A low-poly flat-bottomed punt (the ferry): plank hull open at the top, floor boards, two thwarts, a lantern
        /// pole at the bow and a punting pole. Its bow points along local +z.
        /// </summary>
        private static Transform Punt(string name, Transform parent, Vector3 at, float yaw)
        {
            Transform boat = Group(name, parent);
            boat.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            const float L = 5.4f, B = 0.9f, D = 0.62f;
            const int N = 10;
            var hull = new MeshBuild();
            var stations = new List<Vector3[]>();
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N;
                float z = -L / 2f + L * t;
                float u = 2f * t - 1f;
                float w = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(u), 3f)));
                w = Mathf.Max(w, 0.32f);
                float rise = 0.22f * Mathf.Pow(Mathf.Abs(u), 3f); // the ends sweep up
                float bottom = 0.05f + rise * 1.6f;
                stations.Add(new[]
                {
                    new Vector3(-B * w, D + rise, z), new Vector3(-B * w * 0.72f, bottom, z),
                    new Vector3(B * w * 0.72f, bottom, z), new Vector3(B * w, D + rise, z),
                });
            }
            for (int i = 0; i < N; i++)
            {
                Vector3[] a = stations[i], b = stations[i + 1];
                // outside (left side, bottom, right side) and the same faces turned inward
                hull.Quad(a[0], b[0], b[1], a[1]); hull.Quad(a[1], b[1], b[0], a[0]);
                hull.Quad(a[1], b[1], b[2], a[2]); hull.Quad(a[2], b[2], b[1], a[1]);
                hull.Quad(a[2], b[2], b[3], a[3]); hull.Quad(a[3], b[3], b[2], a[2]);
            }
            foreach (int e in new[] { 0, N })
            {
                Vector3[] s = stations[e];
                hull.Quad(s[0], s[1], s[2], s[3]); hull.Quad(s[3], s[2], s[1], s[0]);
            }
            hull.Make(name + "_Hull", boat, M("M_Manor_Wood"), at, boat.rotation);
            Material light = M("M_Manor_LightWood"), timber = M("M_Manor_Timber");
            Vector3 P(float x, float y, float z) => boat.TransformPoint(new Vector3(x, y, z));
            Box("Floorboards", boat, P(0f, 0.12f, 0f), new Vector3(1.05f, 0.06f, 4.2f), light, false, yaw);
            Box("Thwart_Fore", boat, P(0f, 0.5f, 1.2f), new Vector3(1.6f, 0.08f, 0.34f), light, false, yaw);
            Box("Thwart_Aft", boat, P(0f, 0.5f, -1.4f), new Vector3(1.6f, 0.08f, 0.34f), light, false, yaw);
            Box("Gunwale_L", boat, P(-0.86f, 0.66f, 0f), new Vector3(0.1f, 0.08f, 4.0f), timber, false, yaw);
            Box("Gunwale_R", boat, P(0.86f, 0.66f, 0f), new Vector3(0.1f, 0.08f, 4.0f), timber, false, yaw);
            Box("Lantern_Pole", boat, P(0f, 1.45f, 2.25f), new Vector3(0.1f, 2.5f, 0.1f), timber, false, yaw);
            Box("Lantern_Arm", boat, P(0f, 2.62f, 2.5f), new Vector3(0.07f, 0.07f, 0.6f), timber, false, yaw);
            Transform lantern = Lantern("Ferry_Lantern", boat, P(0f, 2.3f, 2.76f), 0.7f, 7f, 2.0f);
            Box("Punting_Pole", boat, P(0.55f, 0.72f, -0.2f), new Vector3(0.07f, 0.07f, 5.6f), timber, false, yaw, -4f);
            Box("Rope_Coil", boat, P(-0.35f, 0.2f, -2.0f), new Vector3(0.5f, 0.14f, 0.5f), M("M_Dun_Sack") ?? light, false, yaw + 20f);
            return boat;
        }

        /// <summary>
        /// A plank deck on posts: planks across the walk direction with small gaps and a slight wobble, two stringers,
        /// posts down into the mud or water, and one walkable box collider whose top is the deck.
        /// </summary>
        private static Transform Deck(string name, Transform parent, Vector3 from, Vector3 to, float width, float deckY, float postBottom, bool rails)
        {
            Transform g = Group(name, parent);
            Vector3 a = new Vector3(from.x, deckY, from.z), b = new Vector3(to.x, deckY, to.z);
            Vector3 dir = (b - a);
            float len = dir.magnitude;
            dir /= len;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Material wood = M("M_Manor_Wood"), timber = M("M_Manor_Timber"), light = M("M_Manor_LightWood");
            const float Plank = 0.42f, Gap = 0.05f;
            int n = Mathf.Max(1, Mathf.FloorToInt(len / (Plank + Gap)));
            for (int i = 0; i < n; i++)
            {
                Vector3 c = a + dir * ((i + 0.5f) * len / n) + Vector3.down * 0.06f;
                float wob = (float)(rng.NextDouble() - 0.5) * 3f;
                float dw = (float)(rng.NextDouble() - 0.5) * 0.25f;
                Box("Plank_" + i, g, c + side * dw * 0.5f, new Vector3(width + dw, 0.1f + (float)rng.NextDouble() * 0.03f, Plank), (i % 5 == 3) ? light : wood, false, yaw + wob);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Stringer", g, (a + b) * 0.5f + side * s * (width * 0.5f - 0.2f) + Vector3.down * 0.22f, new Vector3(0.18f, 0.22f, len), timber, false, yaw);
                int posts = Mathf.Max(2, Mathf.CeilToInt(len / 2.2f) + 1);
                for (int i = 0; i < posts; i++)
                {
                    Vector3 p = a + dir * (len * i / (posts - 1)) + side * s * (width * 0.5f + 0.05f);
                    float top = rails ? deckY + 1.0f : deckY + 0.12f;
                    Box("Post", g, new Vector3(p.x, (top + postBottom) * 0.5f, p.z), new Vector3(0.24f, top - postBottom, 0.24f), timber, false, yaw + (float)rng.NextDouble() * 20f);
                }
                if (rails)
                {
                    Box("Rail", g, (a + b) * 0.5f + side * s * (width * 0.5f + 0.05f) + Vector3.up * 0.92f, new Vector3(0.08f, 0.08f, len), light, false, yaw);
                    Blocker("Rail_Block", g, (a + b) * 0.5f + side * s * (width * 0.5f + 0.15f) + Vector3.up * 0.6f, new Vector3(0.3f, 2.4f, len), yaw);
                }
            }
            var deck = Solid("Deck_Collider", g, (a + b) * 0.5f + Vector3.down * 0.15f, new Vector3(width, 0.3f, len), yaw);
            return g;
        }

        /// <summary>A ribbon of path following the ground (village path stone), with planks laid across now and then.</summary>
        private static void PathRibbon(string name, Transform parent, IList<Vector2> points, float width, Material stone, float plankEvery)
        {
            var samples = new List<Vector2>();
            for (int i = 0; i < points.Count - 1; i++)
            {
                float seg = Vector2.Distance(points[i], points[i + 1]);
                int n = Mathf.Max(1, Mathf.CeilToInt(seg / 0.6f));
                for (int k = 0; k < n; k++) samples.Add(Vector2.Lerp(points[i], points[i + 1], k / (float)n));
            }
            samples.Add(points[points.Count - 1]);
            var mb = new MeshBuild();
            var left = new List<Vector3>();
            var right = new List<Vector3>();
            for (int i = 0; i < samples.Count; i++)
            {
                Vector2 d = (i < samples.Count - 1 ? samples[i + 1] - samples[i] : samples[i] - samples[i - 1]).normalized;
                Vector2 s = new Vector2(d.y, -d.x) * (width * 0.5f);
                Vector2 l2 = samples[i] - s, r2 = samples[i] + s;
                float y = Mathf.Max(Ground(l2.x, l2.y), Mathf.Max(Ground(r2.x, r2.y), Ground(samples[i].x, samples[i].y))) + 0.05f;
                left.Add(new Vector3(l2.x, y, l2.y));
                right.Add(new Vector3(r2.x, y, r2.y));
            }
            for (int i = 0; i < samples.Count - 1; i++) mb.Quad(left[i], left[i + 1], right[i + 1], right[i]);
            mb.Make(name, parent, stone, Vector3.zero, Quaternion.identity);

            if (plankEvery <= 0f) return;
            Material wood = M("M_Manor_Wood");
            float run = 0f, next = plankEvery * 0.5f;
            for (int i = 0; i < samples.Count - 1; i++)
            {
                float seg = Vector2.Distance(samples[i], samples[i + 1]);
                while (run + seg >= next)
                {
                    float t = (next - run) / seg;
                    Vector3 c = Vector3.Lerp((left[i] + right[i]) * 0.5f, (left[i + 1] + right[i + 1]) * 0.5f, t);
                    Vector2 d = (samples[i + 1] - samples[i]).normalized;
                    float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + (float)(rng.NextDouble() - 0.5) * 8f;
                    if (rng.NextDouble() > 0.25)
                        Box("Path_Plank", parent, c + Vector3.up * 0.03f, new Vector3(width * (0.75f + (float)rng.NextDouble() * 0.3f), 0.07f, 0.34f), wood, false, yaw);
                    next += plankEvery * (0.8f + (float)rng.NextDouble() * 0.4f);
                }
                run += seg;
            }
        }

        /// <summary>A gate leaf of upright pointed planks on two rails (the palisade's wood), hinged at <paramref name="hinge"/>.</summary>
        private static void TimberLeaf(string name, Transform parent, Vector3 hinge, float width, float height, float yaw)
        {
            Transform pivot = Group(name, parent);
            pivot.SetPositionAndRotation(hinge, Quaternion.Euler(0f, yaw, 0f));
            Material wood = PM("M_Fence");
            int n = Mathf.RoundToInt(width / 0.42f);
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f) * width / n;
                float h = height + (i % 2 == 0 ? 0.15f : 0f);
                var plank = Box("Plank", pivot, pivot.TransformPoint(new Vector3(x, h * 0.5f, 0f)), new Vector3(width / n - 0.04f, h, 0.14f), wood, false, yaw);
                Box("Tip", pivot, pivot.TransformPoint(new Vector3(x, h, 0f)), new Vector3((width / n) * 0.7f, (width / n) * 0.7f, 0.13f), wood, false, yaw, 0f, 45f);
            }
            foreach (float y in new[] { 0.7f, height - 0.7f })
                Box("Rail", pivot, pivot.TransformPoint(new Vector3(width * 0.5f, y, -0.12f)), new Vector3(width, 0.2f, 0.12f), wood, false, yaw);
            Box("Brace", pivot, pivot.TransformPoint(new Vector3(width * 0.5f, height * 0.5f, -0.13f)), new Vector3(0.16f, Mathf.Sqrt(width * width + (height - 1.4f) * (height - 1.4f)), 0.1f), wood, false, yaw, 0f, Mathf.Atan2(width, height - 1.4f) * Mathf.Rad2Deg);
        }

        private static void StakeRun(Transform parent, string name, Vector3 a, Vector3 b)
        {
            MethodInfo m = typeof(NewZonesContent).GetMethod("StakeRun", BindingFlags.NonPublic | BindingFlags.Static);
            m.Invoke(null, new object[] { parent, name, a, b, PM("M_Fence") });
        }

        #endregion

        #region Blackfen Marsh

        private static void BuildMarsh()
        {
            Scene scene = EditorSceneManager.OpenScene(MarshScene, OpenSceneMode.Single);
            rng = new System.Random(20261130);
            root = null;
            Transform content = GameObject.Find("Vargrave_Content").transform;
            // the old placeholder boat (primitive cubes beside the bank)
            Transform oldBoat = content.Find("Ferry_Boat");
            if (oldBoat != null) Object.DestroyImmediate(oldBoat.gameObject);
            root = Root(scene, MarshRoot);
            Physics.SyncTransforms();

            BuildFerryLanding(content);
            BuildEastGate(content);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[MarshEntrances] Blackfen Marsh done");
        }

        /// <summary>
        /// The ferry stage: a plank walk from the main path round the bank rock, a jetty out into the stream with two
        /// tall mooring posts and a lantern beam at its end, and the punt moored alongside. The ferry trigger sits on the
        /// jetty's end, so the hero boards by walking (or clicking) out to the boat.
        /// </summary>
        private static void BuildFerryLanding(Transform content)
        {
            Transform g = Group("Ferry_Landing", root);
            const float deckY = 0.52f;
            const float jx = 9.6f, jw = 2.6f;
            Deck("Landing_Walk", g, new Vector3(4.2f, 0f, -17.2f), new Vector3(jx + jw * 0.5f, 0f, -17.2f), 1.8f, deckY, -0.6f, false);
            Deck("Jetty", g, new Vector3(jx, 0f, -18.1f), new Vector3(jx, 0f, -9.0f), jw, deckY, -1.4f, false);
            // a step from the path up onto the walk
            Box("Step", g, new Vector3(3.6f, Ground(3.6f, -17.2f) + 0.1f, -17.2f), new Vector3(0.7f, 0.2f, 1.7f), M("M_Manor_Timber"), true);

            // the landing gate: two tall mooring posts with braziers and a beam with the lantern
            Transform gate = Group("Door_Marsh_FerryLanding", root);
            Material timber = M("M_Manor_Timber");
            foreach (float s in new[] { -1f, 1f })
            {
                float x = jx + s * (jw * 0.5f + 0.1f);
                Box(s < 0 ? "DecoPillar_W" : "DecoPillar_E", gate, new Vector3(x, (2.9f - 1.4f) * 0.5f, -9.3f), new Vector3(0.42f, 2.9f + 1.4f, 0.42f), timber);
            }
            Box("Arch_Model", gate, new Vector3(jx, 2.75f, -9.3f), new Vector3(jw + 0.9f, 0.26f, 0.3f), timber);
            Box("Beam_Brace_W", gate, new Vector3(jx - jw * 0.5f + 0.25f, 2.45f, -9.3f), new Vector3(0.14f, 0.7f, 0.14f), timber, false, 0f, 0f, -45f);
            Box("Beam_Brace_E", gate, new Vector3(jx + jw * 0.5f - 0.25f, 2.45f, -9.3f), new Vector3(0.14f, 0.7f, 0.14f), timber, false, 0f, 0f, 45f);
            Lantern("Landing_Lantern", gate, new Vector3(jx, 2.15f, -9.3f), 0.8f, 8f, 2.2f);

            GameObject door = GameObject.Find("Door_Marsh_Ferry");
            door.transform.SetParent(gate, true);
            door.transform.SetPositionAndRotation(new Vector3(jx, deckY + 1.5f, -10.2f), Quaternion.Euler(0f, 180f, 0f));
            var box = door.GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(jw, 3f, 2.0f);

            GameObject spawn = GameObject.Find(VargraveZones.SpawnMarshFromManor);
            spawn.transform.SetPositionAndRotation(new Vector3(jx, deckY + 0.05f, -14.2f), Quaternion.Euler(0f, 180f, 0f));

            // the punt waits alongside, bow downstream (east)
            Punt("Ferry_Boat", g, new Vector3(jx + 4.0f, -0.42f, -9.7f), 90f);
            Box("Mooring_Line", g, new Vector3(jx + 1.45f, 0.62f, -9.8f), new Vector3(0.05f, 0.05f, 1.0f), M("M_Manor_LightWood"), false, 55f);

            // dressing on the landing
            Pack("Barrel", "Landing_Barrel", g, new Vector3(jx + 0.7f, deckY, -16.9f), 20f, 0.55f);
            Pack("Box_1", "Landing_Crate", g, new Vector3(jx - 0.6f, deckY, -17.6f), 8f, 0.5f);
            Pack("Box_1", "Landing_Crate_2", g, new Vector3(jx - 0.55f, deckY + 0.74f, -17.55f), 35f, 0.38f);
            Box("Landing_PostLamp", g, new Vector3(4.9f, deckY + 0.9f, -16.25f), new Vector3(0.18f, 2.4f, 0.18f), timber);
            Lantern("Landing_PostLantern", g, new Vector3(4.9f, deckY + 2.35f, -16.25f), 0.6f, 6f, 1.4f);

            // the ferryman's note now lies on the crate
            GameObject note = GameObject.Find("LoreNote_swamp_ferryman");
            if (note != null)
            {
                Bounds crate = WorldBounds(g.Find("Landing_Crate").gameObject);
                note.transform.position = new Vector3(crate.center.x, crate.max.y + 0.02f, crate.center.z + 0.15f);
            }
        }

        /// <summary>
        /// The east gate: the palisade's east run is rebuilt with an opening where the road to Elowen's Tower leaves
        /// (a timber gate standing open, braziers on its posts) and a water gate over the stream with its grate drawn up.
        /// A torch-lit path runs to it from the bridge.
        /// </summary>
        private static void BuildEastGate(Transform content)
        {
            Transform g = Group("East_Gate", root);
            const float X = 41.25f, Edge = 44.25f;
            const float landN = -0.8f, landS = -5.2f, waterN = -6.8f, waterS = -13.8f;

            Transform palisade = GameObject.Find("Marsh_Palisade").transform;
            Transform oldEast = palisade.Find("Palisade_1");
            if (oldEast != null) Object.DestroyImmediate(oldEast.gameObject);
            Transform stakes = Group("East_Palisade", g);
            StakeRun(stakes, "Palisade_E_North", new Vector3(X, 0f, X), new Vector3(X, 0f, landN));
            StakeRun(stakes, "Palisade_E_Mid", new Vector3(X, 0f, landS), new Vector3(X, 0f, waterN));
            StakeRun(stakes, "Palisade_E_South", new Vector3(X, 0f, waterS), new Vector3(X, 0f, -X));
            StakeRun(stakes, "Palisade_E_WingN", new Vector3(X, 0f, landN), new Vector3(Edge, 0f, landN));
            StakeRun(stakes, "Palisade_E_WingS", new Vector3(X, 0f, waterS), new Vector3(Edge, 0f, waterS));
            Physics.SyncTransforms();

            Material wood = PM("M_Fence"), timber = M("M_Manor_Timber"), iron = M("M_Manor_Iron");
            float gy = Mathf.Max(Ground(X, landN), Ground(X, landS));

            // the road gate
            Transform gate = Group("Door_Marsh_TowerGate", g);
            foreach (var (name, z) in new[] { ("DecoPillar_N", landN), ("DecoPillar_S", landS) })
                Box(name, gate, new Vector3(X, gy + 2.3f, z), new Vector3(0.8f, 5.2f, 0.8f), wood, true);
            Box("Arch_Model", gate, new Vector3(X, gy + 4.35f, (landN + landS) * 0.5f), new Vector3(0.6f, 0.45f, landN - landS + 1.2f), wood);
            Box("Lintel_Under", gate, new Vector3(X - 0.05f, gy + 4.0f, (landN + landS) * 0.5f), new Vector3(0.4f, 0.25f, landN - landS - 0.3f), timber);
            float leaf = (landN - landS) * 0.5f - 0.35f;
            TimberLeaf("Gate_Leaf_N", gate, new Vector3(X + 0.3f, gy, landN - 0.42f), leaf, 3.4f, -18f);
            TimberLeaf("Gate_Leaf_S", gate, new Vector3(X + 0.3f, gy, landS + 0.42f), leaf, 3.4f, 18f);
            Lantern("Gate_Lantern", gate, new Vector3(X - 0.55f, gy + 3.2f, landN - 0.75f), 0.7f, 8f, 1.8f);

            GameObject door = GameObject.Find("Door_Marsh_Tower");
            door.transform.SetParent(gate, true);
            door.transform.SetPositionAndRotation(new Vector3(X + 1.3f, gy + 1.6f, (landN + landS) * 0.5f), Quaternion.Euler(0f, 90f, 0f));
            var box = door.GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(landN - landS, 3.6f, 1.6f);

            GameObject spawn = GameObject.Find(VargraveZones.SpawnMarshFromTower);
            float sx = X - 4.2f, sz = (landN + landS) * 0.5f;
            spawn.transform.SetPositionAndRotation(new Vector3(sx, Ground(sx, sz) + 0.05f, sz), Quaternion.Euler(0f, 270f, 0f));

            // the water gate where the stream leaves the fen: posts in the water, beam, grate drawn up
            Transform wg = Group("Water_Gate", g);
            float wy = -0.2f;
            foreach (var (name, z) in new[] { ("Post_N", waterN), ("Post_S", waterS) })
                Box(name, wg, new Vector3(X, wy + 2.1f, z), new Vector3(0.85f, 5.4f, 0.85f), wood, true);
            Box("Beam", wg, new Vector3(X, wy + 4.55f, (waterN + waterS) * 0.5f), new Vector3(0.6f, 0.5f, waterN - waterS + 1.3f), wood);
            float span = waterN - waterS - 0.9f;
            for (int i = 0; i <= 9; i++)
            {
                float z = waterS + 0.45f + span * i / 9f;
                Box("Grate_Bar", wg, new Vector3(X, wy + 3.25f, z), new Vector3(0.14f, 2.3f, 0.14f), timber);
                Box("Grate_Tooth", wg, new Vector3(X, wy + 2.05f, z), new Vector3(0.1f, 0.18f, 0.1f), iron, false, 0f, 45f, 0f);
            }
            foreach (float y in new[] { 2.4f, 3.3f, 4.1f })
                Box("Grate_Rail", wg, new Vector3(X, wy + y, (waterN + waterS) * 0.5f), new Vector3(0.16f, 0.14f, span + 0.2f), timber);
            Box("Chain_N", wg, new Vector3(X - 0.15f, wy + 4.45f, waterN - 0.7f), new Vector3(0.05f, 0.5f, 0.05f), iron);
            Box("Chain_S", wg, new Vector3(X - 0.15f, wy + 4.45f, waterS + 0.7f), new Vector3(0.05f, 0.5f, 0.05f), iron);
            Blocker("Water_Gate_Block", wg, new Vector3(X, 1.2f, (waterN + waterS) * 0.5f), new Vector3(1.2f, 4f, waterN - waterS));

            // outside: the road and the stream carry on into the fog
            Transform outside = Group("Beyond", g);
            Box("Stream_Beyond", outside, new Vector3(56f, -0.22f, (waterN + waterS) * 0.5f + 0.3f), new Vector3(24f, 0.05f, waterN - waterS + 0.6f), M("M_Swamp_Water"));
            {
                // the road runs down off the fen's rim to the flat land beyond, on a grassy causeway
                float x0 = X + 1.2f, x1 = 62f, top0 = gy - 0.02f, top1 = -0.36f;
                float run = x1 - x0, drop = top0 - top1, slope = Mathf.Atan2(drop, run) * Mathf.Rad2Deg, len = Mathf.Sqrt(run * run + drop * drop);
                float zc = (landN + landS) * 0.5f;
                Box("Road_Beyond", outside, new Vector3((x0 + x1) * 0.5f, (top0 + top1) * 0.5f - 0.25f, zc), new Vector3(len, 0.5f, 2.6f), M("M_Swamp_Path"), false, 0f, 0f, -slope);
                Box("Causeway_Beyond", outside, new Vector3((x0 + x1) * 0.5f - 0.6f, (top0 + top1) * 0.5f - 0.75f, zc + 0.6f), new Vector3(len + 1.5f, 1.2f, 7.4f), M("M_Swamp_Ground"), false, 0f, 0f, -slope);
            }
            SwampPiece("Tree_Back_15", "Beyond_Tree_1", outside, 50f, 7f, gy - 0.4f, 140f, 0.9f);
            SwampPiece("Tree_Back_08", "Beyond_Tree_2", outside, 53f, -24f, gy - 0.4f, 30f, 0.9f);

            // the torch-lit path from the bridge to the gate, along the stream's north bank
            Transform path = Group("Tower_Path", g);
            var points = new List<Vector2>
            {
                new Vector2(6.4f, -3.4f), new Vector2(10f, -2.6f), new Vector2(14.2f, -1.75f), new Vector2(18.2f, -1.75f),
                new Vector2(22.5f, -2.4f), new Vector2(27f, -3.2f), new Vector2(32f, -3.3f), new Vector2(36.5f, -3.0f),
                new Vector2(X + 0.6f, (landN + landS) * 0.5f),
            };
            PathRibbon("Tower_Path_Stone", path, points, 2.3f, M("M_Swamp_Path"), 1.7f);
            var torches = new[] { new Vector2(12f, -0.4f), new Vector2(20.5f, -3.9f), new Vector2(28.5f, -1.6f), new Vector2(36.5f, -4.6f) };
            for (int i = 0; i < torches.Length; i++)
            {
                float y = Ground(torches[i].x, torches[i].y);
                GameObject torch = SwampPiece(i % 2 == 0 ? "Torch_Path_1" : "Torch_Path_2", "Path_Torch_" + i, path, torches[i].x, torches[i].y, y, i * 50f);
                if (torch != null)
                {
                    Bounds b = WorldBounds(torch);
                    Light("Torch_Light_" + i, path, new Vector3(b.center.x, b.max.y - 0.2f, b.center.z), 7f, 2.0f);
                }
            }
        }

        #endregion

        #region Vargrave Manor

        private static void BuildManor()
        {
            Scene scene = EditorSceneManager.OpenScene(ManorScene, OpenSceneMode.Single);
            rng = new System.Random(1130);
            root = null;
            root = Root(scene, ManorRoot);
            Physics.SyncTransforms();

            Material grass = M("M_Swamp_Ground"), path = M("M_Swamp_Path"), stone = M("M_Manor_StoneBase");
            const float doorX = 17.4f;
            const float courtS = -20f, shore = -28f;
            const float wallW = 0.3f, wallE = 38.7f;
            const float gateHalf = 2.4f;

            // ground: lawn round the house (its top a hair under the hall floor), the lake beyond the shore
            Transform land = Group("Land", root);
            var lawn = Box("Lawn", land, new Vector3(20f, -0.27f, (shore + 60f) * 0.5f), new Vector3(140f, 0.5f, 60f - shore), grass, true);
            Box("Lake", land, new Vector3(20f, -0.32f, (shore - 110f) * 0.5f), new Vector3(220f, 0.1f, 110f + shore), M("M_Swamp_Water"));
            Box("Lake_Bed", land, new Vector3(20f, -1.6f, (shore - 110f) * 0.5f), new Vector3(220f, 0.2f, 110f + shore), M("M_Swamp_Ground"));
            for (int i = 0; i < 22; i++)
            {
                float x = -24f + i * 3.1f + (float)rng.NextDouble();
                if (x > doorX - 2.6f && x < doorX + 2.6f) continue;
                Box("Shore_Stone", land, new Vector3(x, -0.25f, shore + (float)(rng.NextDouble() - 0.5) * 0.6f),
                    new Vector3(1.2f + (float)rng.NextDouble(), 0.35f, 0.9f + (float)rng.NextDouble() * 0.5f), M("M_Swamp_Rock"), false, (float)rng.NextDouble() * 90f);
            }

            // the forecourt: drive and porch paving, flower beds, lamps, a well
            Transform court = Group("Forecourt", root);
            Box("Drive", court, new Vector3(doorX, -0.02f, (courtS + 0f) * 0.5f), new Vector3(3.8f, 0.06f, -courtS), path, true);
            Box("Porch_Paving", court, new Vector3(doorX, -0.01f, -3.0f), new Vector3(10f, 0.06f, 6f), path, true);
            Box("Porch_Step", court, new Vector3(doorX, 0.06f, -0.75f), new Vector3(4.2f, 0.14f, 1.4f), stone, true);
            Lantern("Door_Lantern_W", court, new Vector3(doorX - 2.0f, 3.1f, -0.42f), 0.8f, 7f, 1.6f);
            Lantern("Door_Lantern_E", court, new Vector3(doorX + 2.0f, 3.1f, -0.42f), 0.8f, 7f, 1.6f);
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Lantern_Bracket", court, new Vector3(doorX + s * 2.0f, 3.55f, -0.22f), new Vector3(0.08f, 0.08f, 0.45f), M("M_Manor_Iron"));
                float bedX = doorX + s * 4.6f;
                Box("Bed_Kerb", court, new Vector3(bedX, 0.08f, -12.5f), new Vector3(3.2f, 0.22f, 11f), stone, true);
                Box("Bed_Soil", court, new Vector3(bedX, 0.2f, -12.5f), new Vector3(2.7f, 0.05f, 10.5f), M("M_Swamp_Ground"));
                for (int i = 0; i < 4; i++)
                {
                    float z = -8.4f - i * 2.75f;
                    Pack(i % 2 == 0 ? "Bush_1" : "Bush_2", "Rose_Bush", court, new Vector3(bedX, 0.22f, z), (float)rng.NextDouble() * 360f, 0.75f);
                    Pack("Flowers_2", "Roses", court, new Vector3(bedX + (float)(rng.NextDouble() - 0.5), 0.22f, z - 1.2f), (float)rng.NextDouble() * 360f, 0.7f);
                }
                Pack("Lamppost", "Drive_Lamp", court, new Vector3(doorX + s * 2.7f, 0f, -6.5f), 0f, 0.8f, true);
                Light("Drive_Lamp_Light", court, new Vector3(doorX + s * 2.7f, 3.75f, -6.5f), 9f, 1.8f, false);
            }
            Pack("Well", "Court_Well", court, new Vector3(6.5f, 0f, -9.5f), 30f, 1f, true);
            Pack("Bush_1", "Court_Bush", court, new Vector3(3f, 0f, -16f), 0f, 1f);
            Pack("Bush_2", "Court_Bush", court, new Vector3(34f, 0f, -3f), 80f, 1.1f);
            Pack("Flowers_1", "Court_Flowers", court, new Vector3(30f, 0f, -14f), 10f, 1f);
            SwampPiece("Tree_05", "Court_Tree", court, 31f, -10f, 0f, 200f, 0.75f);
            Solid("Court_Tree_Trunk", court, new Vector3(31f, 1.5f, -10f), new Vector3(1.2f, 3f, 1.2f));
            Pack("Barrel", "Court_Barrel", court, new Vector3(36.6f, 0f, 3.2f), 0f, 0.9f, true);
            Pack("Box_1", "Court_Crate", court, new Vector3(35f, 0f, 3.4f), 15f, 0.8f, true);

            // the courtyard wall: the village pack's stone fence from the house corners, a gate on the drive
            Transform walls = Group("Court_Walls", root);
            StoneRun(walls, "Wall_West", new Vector3(wallW, 0f, -0.3f), new Vector3(wallW, 0f, courtS));
            StoneRun(walls, "Wall_East", new Vector3(wallE, 0f, 4.5f), new Vector3(wallE, 0f, courtS));
            StoneRun(walls, "Wall_South_W", new Vector3(wallW, 0f, courtS), new Vector3(doorX - gateHalf - 0.7f, 0f, courtS));
            StoneRun(walls, "Wall_South_E", new Vector3(doorX + gateHalf + 0.7f, 0f, courtS), new Vector3(wallE, 0f, courtS));
            foreach (var c in new[] { new Vector3(wallW, 0f, courtS), new Vector3(wallE, 0f, courtS) })
                Pack("Pillar", "Corner_Pillar", walls, c, 0f, 0.62f, true);

            Transform gate = Group("Court_Gate", root);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 p = new Vector3(doorX + s * (gateHalf + 0.25f), 0f, courtS);
                Pack("Pillar", s < 0 ? "Gate_Pillar_W" : "Gate_Pillar_E", gate, p, 0f, 0.85f, true);
                Lantern("Gate_Lantern", gate, p + new Vector3(0f, 3.0f, -0.95f), 0.8f, 9f, 2.0f);
                IronLeaf(s < 0 ? "Gate_Leaf_W" : "Gate_Leaf_E", gate, new Vector3(doorX + s * (gateHalf - 0.2f), 0f, courtS + 0.1f), gateHalf - 0.25f, 2.6f, s < 0 ? -80f : 260f);
            }
            Pack("Arch", "Gate_Arch", gate, new Vector3(doorX, 3.95f, courtS), 0f, 0.92f);

            // the approach from the dock: path, a low fence each side and reeds along the bank
            Transform approach = Group("Approach", root);
            Box("Dock_Path", approach, new Vector3(doorX, -0.02f, (courtS + shore) * 0.5f), new Vector3(3.6f, 0.06f, courtS - shore), path, true);
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 3; i++)
                    Pack(i == 1 ? "Fence_1" : "Fence", "Approach_Fence", approach, new Vector3(doorX + s * 6.5f, 0f, courtS - 1.4f - i * 2.3f), 90f, 1f);
                Blocker("Approach_Block", approach, new Vector3(doorX + s * 6.5f, 1f, (courtS + shore) * 0.5f), new Vector3(0.4f, 2.5f, courtS - shore + 0.5f));
                Blocker("Shore_Block", approach, new Vector3(doorX + s * 4.15f, 1f, shore - 0.2f), new Vector3(4.7f, 2.5f, 0.4f));
                for (int i = 0; i < 3; i++)
                    Pack(i == 1 ? "Plant" : "Bush_2", "Bank_Reeds", approach, new Vector3(doorX + s * (3.2f + i * 1.3f), 0f, shore + 0.9f + (float)rng.NextDouble() * 0.8f), (float)rng.NextDouble() * 360f, 0.8f);
            }

            // the dock: a jetty out into the lake, rails both sides, two mooring posts and a lantern beam at its end
            Transform dock = Group("Dock", root);
            const float deckY = 0.24f, dockEnd = -38.4f, dw = 2.8f;
            Deck("Jetty", dock, new Vector3(doorX, 0f, shore + 1.2f), new Vector3(doorX, 0f, dockEnd), dw, deckY, -1.7f, true);
            Pack("Barrel", "Dock_Barrel", dock, new Vector3(doorX - 0.85f, deckY, shore - 1.5f), 10f, 0.5f);
            Punt("Ferry_Boat", dock, new Vector3(doorX + 2.45f, -0.46f, dockEnd + 2.6f), 180f);
            Box("Mooring_Line", dock, new Vector3(doorX + 1.6f, 0.45f, dockEnd + 1.2f), new Vector3(0.05f, 0.05f, 1.2f), M("M_Manor_LightWood"), false, -40f);

            Transform stage = Group("Door_Manor_Dock", root);
            Material timber = M("M_Manor_Timber");
            foreach (float s in new[] { -1f, 1f })
            {
                float x = doorX + s * (dw * 0.5f + 0.1f);
                Box(s < 0 ? "DecoPillar_W" : "DecoPillar_E", stage, new Vector3(x, (2.6f - 1.7f) * 0.5f, dockEnd + 0.25f), new Vector3(0.42f, 2.6f + 1.7f, 0.42f), timber);
            }
            Box("Arch_Model", stage, new Vector3(doorX, 2.45f, dockEnd + 0.25f), new Vector3(dw + 0.9f, 0.26f, 0.3f), timber);
            Lantern("Dock_Lantern", stage, new Vector3(doorX, 1.85f, dockEnd + 0.25f), 0.8f, 8f, 2.2f);

            GameObject door = GameObject.Find("Door_Manor_Marsh");
            Transform anchor = door.transform.Find(ZoneExitSign.SignAnchorName);
            if (anchor != null) Object.DestroyImmediate(anchor.gameObject);
            door.transform.SetParent(stage, true);
            door.transform.SetPositionAndRotation(new Vector3(doorX, deckY + 1.5f, dockEnd + 1.2f), Quaternion.Euler(0f, 0f, 0f));
            var box = door.GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(dw, 3f, 1.8f);

            GameObject spawn = GameObject.Find(VargraveZones.SpawnManorFromMarsh);
            spawn.transform.SetPositionAndRotation(new Vector3(doorX, deckY + 0.3f, dockEnd + 5.6f), Quaternion.Euler(0f, 0f, 0f));

            // the front door stands open for the invited guest
            Transform frontDoor = GameObject.Find("Manor_Model").transform.Find("Door_Front");
            if (frontDoor != null)
            {
                Transform source = PrefabUtility.GetCorrespondingObjectFromSource(frontDoor);
                if (source != null)
                {
                    frontDoor.localPosition = source.localPosition;
                    frontDoor.localRotation = source.localRotation;
                }
                Bounds b = WorldBounds(frontDoor.gameObject);
                frontDoor.RotateAround(new Vector3(b.min.x + 0.1f, 0f, b.center.z), Vector3.up, -100f);
            }

            // swamp trees round the grounds, outside the walls
            Transform trees = Group("Grounds_Trees", root);
            var spots = new[]
            {
                ("Tree_05", -6f, -8f, 30f), ("Tree_11", -7f, -24f, 120f), ("Tree_07", 46f, -6f, 200f), ("Tree_12", 45f, -22f, 300f),
                ("Tree_02", -8f, 14f, 60f), ("Tree_08", 46f, 16f, 10f), ("Tree_Back_15", 2f, -33f, 90f), ("Tree_Back_08", 33f, -33f, 250f),
                ("Tree_Back_06", 20f, 34f, 0f), ("Tree_04", 6f, -24.5f, 160f), ("Tree_09", -12f, -15f, 220f), ("Tree_03", 50f, 4f, 75f),
                ("Tree_10", 27f, -25f, 330f), ("Tree_06", -14f, 2f, 15f), ("Tree_Back_13", -20f, 26f, 120f), ("Tree_Back_16", 56f, 30f, 200f),
            };
            foreach (var (part, x, z, yaw) in spots) SwampPiece(part, "Tree_" + part, trees, x, z, 0f, yaw, 0.9f);
            var shrubs = new[] { new Vector2(-3f, -4f), new Vector2(-4f, -18f), new Vector2(-2.5f, 8f), new Vector2(42f, -12f), new Vector2(41.5f, 0f),
                new Vector2(42f, 10f), new Vector2(3f, -23f), new Vector2(30f, -23.5f), new Vector2(36f, -25f), new Vector2(-9f, -27f), new Vector2(47f, -27f) };
            for (int i = 0; i < shrubs.Length; i++)
                Pack(i % 3 == 0 ? "Plant" : (i % 3 == 1 ? "Bush_1" : "Bush_2"), "Grounds_Shrub", trees, new Vector3(shrubs[i].x, 0f, shrubs[i].y), i * 47f, 1.1f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[MarshEntrances] Vargrave Manor done");
        }

        /// <summary>A run of the village stone fence from a to b, each 4 m piece stretched a little to fit, with one collider.</summary>
        private static void StoneRun(Transform parent, string name, Vector3 a, Vector3 b)
        {
            Transform g = Group(name, parent);
            Vector3 d = b - a;
            float len = d.magnitude;
            float yaw = Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 4f));
            for (int i = 0; i < n; i++)
            {
                Vector3 c = a + d * ((i + 0.5f) / n);
                GameObject piece = Pack("Stone_fence", "Stone_Fence", g, c, yaw, 1f);
                if (piece != null) piece.transform.localScale = new Vector3(len / n / 4f + 0.01f, 1f, 1f);
            }
            Solid("Wall_Collider", g, (a + b) * 0.5f + Vector3.up * 1.2f, new Vector3(len, 2.4f, 1.1f), yaw);
        }

        /// <summary>A wrought-iron gate leaf: uprights with spear tips between two rails, hinged at <paramref name="hinge"/>.</summary>
        private static void IronLeaf(string name, Transform parent, Vector3 hinge, float width, float height, float yaw)
        {
            Transform pivot = Group(name, parent);
            pivot.SetPositionAndRotation(hinge, Quaternion.Euler(0f, yaw, 0f));
            Material iron = M("M_Manor_Iron");
            int n = Mathf.RoundToInt(width / 0.24f);
            for (int i = 0; i <= n; i++)
            {
                float x = i * width / n;
                float h = height - Mathf.Abs(i - n * 0.5f) / (n * 0.5f) * 0.4f;
                Box("Bar", pivot, pivot.TransformPoint(new Vector3(x, h * 0.5f, 0f)), new Vector3(0.05f, h, 0.05f), iron, false, yaw);
                Box("Tip", pivot, pivot.TransformPoint(new Vector3(x, h + 0.05f, 0f)), new Vector3(0.09f, 0.09f, 0.05f), iron, false, yaw, 0f, 45f);
            }
            foreach (float y in new[] { 0.35f, 1.3f, height - 0.55f })
                Box("Rail", pivot, pivot.TransformPoint(new Vector3(width * 0.5f, y, 0f)), new Vector3(width, 0.07f, 0.07f), iron, false, yaw);
        }

        #endregion
    }
}
