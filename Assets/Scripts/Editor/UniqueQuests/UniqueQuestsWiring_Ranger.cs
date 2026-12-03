using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// The ranger's station (The White Hart's Trail, 2026-12-03): hoofprints from the entrance through three
    /// forks to the cache tree, a stump marker per fork, a poacher's snare at the end of each false branch, and
    /// the cache chest hanging by a rope from the tree. Anchors: Spawn_UQ_Ranger, Fork_1..3, Fork_n_L / Fork_n_R,
    /// CacheTree (optional child named "...Branch..."), ChestSpot.
    /// </summary>
    public static partial class UniqueQuestsWiring
    {
        /// <summary>True branch per fork (0 = left, 1 = right), fixed here so the trail can't be learned by rule.</summary>
        public static readonly int[] RangerTrueBranches = { HartTrailState.Left, HartTrailState.Right, HartTrailState.Left };

        private const string RangerRootName = "Ranger_Quest";
        private const float RangerPrintSpacing = 0.75f;

        static partial void Ranger(Transform station)
        {
            if (station == null) return;
            Transform entrance = RbKit.Find(station, "Spawn_UQ_Ranger");
            Transform chestSpot = RbKit.Find(station, "ChestSpot");
            Transform cacheTree = RbKit.Find(station, "CacheTree");
            Transform[] forks = new Transform[HartTrailState.ForkCount];
            Transform[,] ends = new Transform[HartTrailState.ForkCount, 2];
            for (int f = 0; f < forks.Length; f++)
            {
                forks[f] = RbKit.Find(station, "Fork_" + (f + 1));
                ends[f, 0] = RbKit.Find(station, "Fork_" + (f + 1) + "_L");
                ends[f, 1] = RbKit.Find(station, "Fork_" + (f + 1) + "_R");
                if (forks[f] == null || ends[f, 0] == null || ends[f, 1] == null)
                {
                    Debug.LogWarning("[UniqueQuestsWiring] Ranger station is missing fork anchors; skipped.");
                    return;
                }
            }
            if (chestSpot == null) return;

            RbKit.RemoveOld(station, RangerRootName);
            GameObject root = new GameObject(RangerRootName);
            root.transform.SetParent(station, false);
            Physics.SyncTransforms();

            Material plain = RbKit.Mat("Ranger", "M_UQ_Ranger_Print", VillageStyleMaterials.Kind.Plaster, new Color(0.16f, 0.11f, 0.07f), 0f);
            Material lit = RbKit.Mat("Ranger", "M_UQ_Ranger_PrintTrue", VillageStyleMaterials.Kind.Plaster, new Color(1f, 0.82f, 0.38f), 0.9f);
            Material unsure = RbKit.Mat("Ranger", "M_UQ_Ranger_PrintUncertain", VillageStyleMaterials.Kind.Plaster, new Color(0.62f, 0.72f, 0.88f), 0.45f);
            Material wood = RbKit.Mat("Ranger", "M_UQ_Ranger_Rope", VillageStyleMaterials.Kind.Wood, new Color(0.62f, 0.50f, 0.32f), -1f);

            HartTrail trail = root.AddComponent<HartTrail>();

            // Hoofprints
            GameObject printsRoot = new GameObject("Hoofprints");
            printsRoot.layer = 2;
            printsRoot.transform.SetParent(root.transform, false);
            List<HartTrail.PrintGroup> groups = new List<HartTrail.PrintGroup>();
            Vector3 start = entrance != null ? entrance.position : station.TransformPoint(new Vector3(0f, 0f, -10f));
            groups.Add(RangerGroup(-1, 0, printsRoot.transform, plain, start, forks[0].position));
            for (int f = 0; f < forks.Length; f++)
            {
                Vector3 next = f + 1 < forks.Length ? forks[f + 1].position : chestSpot.position;
                for (int b = 0; b < 2; b++)
                {
                    if (b == RangerTrueBranches[f]) groups.Add(RangerGroup(f, b, printsRoot.transform, plain, forks[f].position, ends[f, b].position, next));
                    else groups.Add(RangerGroup(f, b, printsRoot.transform, plain, forks[f].position, ends[f, b].position));
                }
            }

            // Fork markers: an old stump just past each split
            HartForkMarker[] markers = new HartForkMarker[forks.Length];
            for (int f = 0; f < forks.Length; f++)
            {
                GameObject marker = new GameObject("Fork_" + (f + 1) + "_Marker");
                marker.transform.SetParent(root.transform, false);
                Vector3 pos = forks[f].position + station.forward * 1.2f;
                pos.y = RbKit.GroundY(pos, forks[f].position.y);
                marker.transform.position = pos;
                marker.transform.rotation = station.rotation * Quaternion.Euler(0f, 35f * f, 0f);
                if (RbKit.Prefab("Assets/PREFABS/Stump.prefab", marker.transform) == null)
                {
                    RbKit.Primitive(PrimitiveType.Cylinder, "Stump", marker.transform, new Vector3(0f, 0.25f, 0f), Quaternion.identity, new Vector3(0.7f, 0.25f, 0.7f), wood, 8);
                }
                RbKit.MakeClickable(marker, new Vector3(0.9f, 0.8f, 0.9f));
                markers[f] = marker.AddComponent<HartForkMarker>();
                markers[f].Configure(trail, f);
            }

            trail.Configure((int[])RangerTrueBranches.Clone(), groups.ToArray(), markers, plain, lit, unsure);

            // Snares at the ends of the false branches
            for (int f = 0; f < forks.Length; f++)
            {
                Transform end = ends[f, 1 - RangerTrueBranches[f]];
                GameObject snare = new GameObject("Fork_" + (f + 1) + "_Snare");
                snare.layer = 2;
                snare.transform.SetParent(root.transform, false);
                Vector3 pos = end.position;
                pos.y = RbKit.GroundY(pos, end.position.y);
                snare.transform.position = pos;
                snare.transform.rotation = station.rotation;
                BoxCollider trigger = snare.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.center = new Vector3(0f, 1f, 0f);
                trigger.size = new Vector3(1.6f, 2f, 1.6f);
                RbKit.Primitive(PrimitiveType.Cylinder, "Stake", snare.transform, new Vector3(0.35f, 0.18f, 0.1f), Quaternion.Euler(0f, 0f, 12f), new Vector3(0.06f, 0.18f, 0.06f), wood, 2);
                RbKit.Primitive(PrimitiveType.Cylinder, "Noose", snare.transform, new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.6f, 0.005f, 0.6f), wood, 2);
                snare.AddComponent<HartSnare>().Configure(trail, f, forks[f]);
            }

            // The cache: a chest hanging by a rope from the old tree
            Vector3 ground = chestSpot.position;
            ground.y = RbKit.GroundY(ground, chestSpot.position.y);
            Vector3 hang = ground + Vector3.up * 2.8f;
            Transform branch = cacheTree != null ? RbKit.FindContaining(cacheTree, "Branch") : null;
            float branchY = branch != null ? branch.position.y : ground.y + 4.4f;
            if (branchY < hang.y + 1.2f) branchY = hang.y + 1.6f;

            Quaternion chestRot = station.rotation * Quaternion.Euler(0f, 180f, 0f);
            ChestRewardInteraction reward = RbKit.Chest(root.transform, "Ranger_Hart_Cache", hang, chestRot, CharacterClassType.Ranger, 40);
            float chestTop = hang.y + 0.8f;
            Bounds chestBounds;
            if (RbKit.RendererBounds(reward.gameObject, out chestBounds)) chestTop = chestBounds.max.y;

            float ropeLength = Mathf.Max(0.4f, branchY - chestTop);
            GameObject rope = RbKit.Primitive(PrimitiveType.Cylinder, "Cache_Rope_Line", root.transform, Vector3.zero, Quaternion.identity, Vector3.one, wood, 2);
            rope.transform.position = new Vector3(hang.x, chestTop + ropeLength * 0.5f, hang.z);
            rope.transform.rotation = Quaternion.identity;
            rope.transform.localScale = new Vector3(0.05f, ropeLength * 0.5f, 0.05f);

            GameObject click = new GameObject("Cache_Rope");
            click.layer = 8;
            click.transform.SetParent(root.transform, false);
            click.transform.position = new Vector3(hang.x, (hang.y + branchY) * 0.5f, hang.z);
            click.transform.rotation = station.rotation;
            BoxCollider box = click.AddComponent<BoxCollider>();
            box.size = new Vector3(1.8f, branchY - hang.y + 0.4f, 1.8f);
            HartCacheRope cache = click.AddComponent<HartCacheRope>();
            cache.Configure(trail, reward.transform, reward, rope.transform, ground);

            Debug.Log($"[UniqueQuestsWiring] Ranger: {groups.Count} print stretches, 3 forks, cache over {ground}.");
        }

        /// <summary>A stretch of hoofprints along the points <paramref name="path"/>.</summary>
        private static HartTrail.PrintGroup RangerGroup(int fork, int branch, Transform parent, Material mat, params Vector3[] path)
        {
            List<Renderer> renderers = new List<Renderer>();
            string label = fork < 0 ? "Approach" : "Fork" + (fork + 1) + (branch == 0 ? "_L" : "_R");
            GameObject stretch = new GameObject("Prints_" + label);
            stretch.layer = 2;
            stretch.transform.SetParent(parent, false);
            int n = 0;
            for (int i = 0; i + 1 < path.Length; i++)
            {
                Vector3 a = path[i];
                Vector3 b = path[i + 1];
                Vector3 dir = b - a;
                dir.y = 0f;
                float length = dir.magnitude;
                if (length < 0.5f) continue;
                dir /= length;
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Quaternion rot = Quaternion.LookRotation(dir);
                for (float d = 0.8f; d < length - 0.4f; d += RangerPrintSpacing)
                {
                    Vector3 p = a + dir * d + side * ((n % 2 == 0) ? 0.13f : -0.13f);
                    p.y = RbKit.GroundY(p, Mathf.Lerp(a.y, b.y, d / length)) + 0.012f;
                    GameObject print = new GameObject("Hoofprint");
                    print.layer = 2;
                    print.transform.SetParent(stretch.transform, false);
                    print.transform.position = p;
                    print.transform.rotation = rot * Quaternion.Euler(0f, (n % 3 - 1) * 6f, 0f);
                    for (int h = 0; h < 2; h++)
                    {
                        GameObject half = RbKit.Primitive(PrimitiveType.Cylinder, h == 0 ? "Left" : "Right", print.transform,
                            new Vector3(h == 0 ? -0.05f : 0.05f, 0f, 0f), Quaternion.identity, new Vector3(0.08f, 0.004f, 0.13f), mat, 2);
                        Renderer r = half.GetComponent<Renderer>();
                        if (r != null)
                        {
                            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            r.receiveShadows = false;
                            renderers.Add(r);
                        }
                    }
                    n++;
                }
            }
            return new HartTrail.PrintGroup { fork = fork, branch = branch, renderers = renderers.ToArray() };
        }

        /// <summary>Editor helpers shared by the ranger's and the barbarian's stations.</summary>
        private static class RbKit
        {
            private const string ChestPrefabPath = "Assets/PREFABS/Chest.prefab";
            private const string ChestLidPrefabPath = "Assets/PREFABS/Chest_cover.prefab";

            /// <summary>A named anchor under the station (direct child first, then anywhere below), with a warning when missing.</summary>
            public static Transform Find(Transform station, string name)
            {
                Transform t = station.Find(name);
                if (t == null) t = FindDeep(station, name);
                if (t == null) Debug.LogWarning($"[UniqueQuestsWiring] '{station.name}' has no anchor '{name}'.");
                return t;
            }

            private static Transform FindDeep(Transform parent, string name)
            {
                for (int i = 0; i < parent.childCount; i++)
                {
                    Transform c = parent.GetChild(i);
                    if (c.name == name) return c;
                    Transform deeper = FindDeep(c, name);
                    if (deeper != null) return deeper;
                }
                return null;
            }

            /// <summary>The first child (any depth) whose name contains <paramref name="part"/>.</summary>
            public static Transform FindContaining(Transform parent, string part)
            {
                for (int i = 0; i < parent.childCount; i++)
                {
                    Transform c = parent.GetChild(i);
                    if (c.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0) return c;
                    Transform deeper = FindContaining(c, part);
                    if (deeper != null) return deeper;
                }
                return null;
            }

            /// <summary>Removes an earlier wiring root so the wiring can run again.</summary>
            public static void RemoveOld(Transform station, string name)
            {
                Transform old = station.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            /// <summary>Sets the layer of <paramref name="go"/> and everything under it.</summary>
            public static void SetLayer(GameObject go, int layer)
            {
                go.layer = layer;
                foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            }

            /// <summary>
            /// Makes <paramref name="go"/> a click target: layer 8 for it and its children, the children's own colliders
            /// switched off, and one BoxCollider on <paramref name="go"/> fitted to its renderers (or <paramref name="fallback"/>).
            /// </summary>
            public static BoxCollider MakeClickable(GameObject go, Vector3 fallback)
            {
                SetLayer(go, 8);
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                {
                    if (c.gameObject != go) c.enabled = false;
                }
                BoxCollider box = go.GetComponent<BoxCollider>();
                if (box == null) box = go.AddComponent<BoxCollider>();
                box.isTrigger = false;
                Bounds world;
                Vector3 s = go.transform.lossyScale;
                if (RendererBounds(go, out world) && Mathf.Abs(s.x) > 0.0001f && Mathf.Abs(s.y) > 0.0001f && Mathf.Abs(s.z) > 0.0001f)
                {
                    box.center = go.transform.InverseTransformPoint(world.center);
                    Vector3 size = world.size;
                    box.size = new Vector3(size.x / Mathf.Abs(s.x), size.y / Mathf.Abs(s.y), size.z / Mathf.Abs(s.z));
                }
                else
                {
                    box.center = new Vector3(0f, fallback.y * 0.5f, 0f);
                    box.size = fallback;
                }
                return box;
            }

            /// <summary>World bounds of every renderer under <paramref name="go"/>, beacons left out.</summary>
            public static bool RendererBounds(GameObject go, out Bounds bounds)
            {
                bounds = default;
                bool any = false;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    if (!any) bounds = r.bounds;
                    else bounds.Encapsulate(r.bounds);
                    any = true;
                }
                return any;
            }

            /// <summary>Ground height under <paramref name="p"/> (walkable colliders only), or <paramref name="fallback"/>.</summary>
            public static float GroundY(Vector3 p, float fallback)
            {
                int mask = ~((1 << 2) | (1 << 8) | (1 << 9));
                RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, fallback + 3f, p.z), Vector3.down, 6f, mask, QueryTriggerInteraction.Ignore);
                float best = float.NegativeInfinity;
                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i].normal.y < 0.7f) continue;
                    if (hits[i].point.y > fallback + 0.6f) continue; // a roof or a branch, not the ground
                    if (hits[i].point.y > best) best = hits[i].point.y;
                }
                return float.IsNegativeInfinity(best) ? fallback : best;
            }

            /// <summary>An asset material (CastleOfDice/Village Triplanar) under Assets/Materials/UniqueQuests/&lt;folder&gt;.</summary>
            public static Material Mat(string folder, string name, VillageStyleMaterials.Kind kind, Color color, float glow)
            {
                const string rootFolder = "Assets/Materials/UniqueQuests";
                if (!AssetDatabase.IsValidFolder(rootFolder)) AssetDatabase.CreateFolder("Assets/Materials", "UniqueQuests");
                string dir = rootFolder + "/" + folder;
                if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(rootFolder, folder);
                string path = dir + "/" + name + ".mat";

                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool created = false;
                if (mat == null)
                {
                    Material template = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/VillageStyle/VS_Template_" + kind + ".mat");
                    if (template != null) mat = new Material(template);
                    else
                    {
                        Shader shader = Shader.Find("CastleOfDice/Village Triplanar") ?? Shader.Find("Universal Render Pipeline/Lit");
                        mat = new Material(shader);
                    }
                    created = true;
                }
                mat.name = name;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (glow >= 0f && mat.HasProperty("_Glow")) mat.SetFloat("_Glow", glow);
                if (created) AssetDatabase.CreateAsset(mat, path);
                else EditorUtility.SetDirty(mat);
                return mat;
            }

            /// <summary>A primitive without its collider.</summary>
            public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat, int layer)
            {
                GameObject go = GameObject.CreatePrimitive(type);
                go.name = name;
                Collider col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                go.layer = layer;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                go.transform.localRotation = localRot;
                go.transform.localScale = scale;
                Renderer r = go.GetComponent<Renderer>();
                if (r != null && mat != null) r.sharedMaterial = mat;
                return go;
            }

            /// <summary>A prefab instance under <paramref name="parent"/> at its origin, or null when the prefab is missing.</summary>
            public static GameObject Prefab(string path, Transform parent)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogWarning("[UniqueQuestsWiring] Missing prefab " + path);
                    return null;
                }
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                return go;
            }

            /// <summary>A quest reward chest like ClassQuestBuilder.Chest: chest + closed lid, reward, ClassQuestReward.</summary>
            public static ChestRewardInteraction Chest(Transform parent, string name, Vector3 pos, Quaternion rot, CharacterClassType cls, int gold)
            {
                GameObject chest = new GameObject(name);
                chest.transform.SetParent(parent, false);
                chest.transform.position = pos;
                chest.transform.rotation = rot;
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefabPath);
                Transform lid = null;
                if (prefab != null)
                {
                    GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, chest.transform);
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;

                    // Closed lid on top (both prefabs were saved from one scene, so their offset is the closed pose)
                    GameObject lidPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestLidPrefabPath);
                    if (lidPrefab != null)
                    {
                        GameObject lidObj = (GameObject)PrefabUtility.InstantiatePrefab(lidPrefab, chest.transform);
                        lidObj.name = "Chest_Lid";
                        lidObj.transform.localPosition = prefab.transform.InverseTransformPoint(lidPrefab.transform.position);
                        lidObj.transform.localRotation = Quaternion.Inverse(prefab.transform.rotation) * lidPrefab.transform.rotation;
                        lidObj.transform.localScale = Vector3.one;
                        lid = lidObj.transform;
                    }
                }
                ChestRewardInteraction reward = chest.AddComponent<ChestRewardInteraction>();
                reward.GoldReward = gold;
                reward.InteractionRadius = 2.2f;
                if (lid != null)
                {
                    SerializedObject so = new SerializedObject(reward);
                    so.FindProperty("chestLid").objectReferenceValue = lid;
                    so.FindProperty("openLidRotation").vector3Value = new Vector3(70f, 0f, 0f);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                chest.AddComponent<ClassQuestReward>().QuestClass = cls;
                return reward;
            }
        }
    }
}
