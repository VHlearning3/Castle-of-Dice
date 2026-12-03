using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// One-off setup of Elderwood (map expansion v2, Vili 2026-12-03). Batch only, not in any menu:
    /// <c>-executeMethod CastleOfTheD20.Editor.ElderwoodSetup.BatchSetup</c> (shots: <c>BatchShots</c>).
    /// <list type="bullet">
    /// <item>Imports the Blender props (BlenderSources/MapExpansion/Elderwood_build.py → Assets/Models/MapExpansion/Elderwood)
    /// onto CastleOfDice/Village Triplanar materials (Assets/Materials/MapExpansion/Elderwood).</item>
    /// <item>Builds <c>Zone_13_Elderwood</c> from the Whispering Woods' framework (camera, managers, hero): a moonlit old
    /// forest, 60 x 56 m. South half: the ranger's trail (Station_Ranger) to the ancient oak. North half: the glade of
    /// the singing stones and the elven vault (Station_Bard). Doors south to the Whispering Woods and north-east up a
    /// rocky path to Ironridge Mine. It refuses to touch an existing scene without <c>-forceElderwoodRebuild</c>.</item>
    /// <item>Adds two roots to the Whispering Woods and nothing else: <c>Elderwood_Entrance</c> (a living gateway east of
    /// the Courtyard gate) and <c>Marsh_Gate</c> (the Blackfen Marsh gate that VargraveRuntime used to make at runtime).
    /// <c>-skipForest</c> leaves the Whispering Woods alone.</item>
    /// </list>
    /// </summary>
    public static class ElderwoodSetup
    {
        public const string ScenePath = "Assets/Scenes/" + MapExpansionZones.ElderwoodScene + ".unity";
        public const string ForestScenePath = "Assets/Scenes/Zone_2_ForestPath.unity";
        public const string ForestSceneName = "Zone_2_ForestPath";
        public const string ModelFolder = "Assets/Models/MapExpansion/Elderwood";
        public const string MaterialFolder = "Assets/Materials/MapExpansion/Elderwood";
        public const string ShotFolder = @"D:\Unity\_shots\2026-12-03_map-expansion\Elderwood";
        public const string ForceFlag = "-forceElderwoodRebuild";
        private const string DetailDir = "Assets/Materials/VillageStyle/Textures/VS_Detail_";
        private const string ShaderName = "CastleOfDice/Village Triplanar";

        private static readonly string[] FrameworkRoots = { "Main Camera", "EventSystem", "Managers", "PlayerHero", "Directional Light" };

        // ---- names (doors and arrival points)
        public const string DoorToForest = "Door_Elderwood_To_Forest";
        public const string DoorToMine = "Door_Elderwood_To_Mine";
        public const string SpawnFromForest = "Spawn_Elderwood_From_Forest";
        public const string SpawnFromMine = "Spawn_Elderwood_From_Mine";
        public const string MineSpawn = "Spawn_Mine_From_Elderwood";
        public const string ForestEntranceRoot = "Elderwood_Entrance";
        public const string ForestDoor = "Door_Forest_To_Elderwood";
        public const string ForestSpawn = "Spawn_Forest_From_Elderwood";
        public const string MarshGateRoot = "Marsh_Gate";

        // ---- layout (world, x east, z north; the walked area is x -30..35, z -28..28)
        public static readonly Vector3 SouthGate = new Vector3(10f, 0f, -27f);
        public static readonly Vector3 SouthArrival = new Vector3(10f, 0.5f, -22f);
        public static readonly Vector3 RangerStation = new Vector3(-9f, 0f, -12f);
        public const float RangerYaw = -90f;               // the trail runs west, into the deep wood
        public static readonly Vector3 BardStation = new Vector3(-2f, 0f, 10f);
        public const float BardYaw = 0f;
        public const float OakScale = 1.35f;
        public static readonly Vector3 GladeCentre = new Vector3(-2f, 0f, 12f);
        public static readonly Vector3 RampFoot = new Vector3(16f, 0f, 13f);
        public static readonly Vector3 RampHead = new Vector3(27f, 3.2f, 20f);
        public static readonly Vector3 ForestEntrance = new Vector3(21f, 0f, 47f);
        public static readonly Vector3 ForestArrival = new Vector3(21f, 0.5f, 42f);
        public static readonly Vector3 MarshGatePos = new Vector3(-38.6f, 0f, -40f);

        private static System.Random rng;
        private static Dictionary<string, Material> mats;

        private static bool HasArg(string flag) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), flag) >= 0;

        public static void BatchSetup()
        {
            bool ok = true;
            try { SetupAll(HasArg(ForceFlag), !HasArg("-skipForest")); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BatchShots()
        {
            bool ok = true;
            try { CaptureShots(ShotFolder); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BatchSetupAndShots()
        {
            bool ok = true;
            try { SetupAll(HasArg(ForceFlag), !HasArg("-skipForest")); CaptureShots(ShotFolder); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void SetupAll(bool force, bool forest)
        {
            ImportModels();
            if (force || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) BuildScene();
            else Debug.Log("[ElderwoodSetup] The Elderwood scene exists; left as it is (use " + ForceFlag + " to rebuild).");
            if (forest) AddForestEntrances();
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[ElderwoodSetup] Done.");
        }

        #region Materials and models

        private static Material Mat(string name, string detail, Color c, float tile, float contrast = 1f, float smooth = 0.06f, float glow = 0f, bool grain = false)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials/MapExpansion")) AssetDatabase.CreateFolder("Assets/Materials", "MapExpansion");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials/MapExpansion", "Elderwood");
            string path = MaterialFolder + "/M_EW_" + name + ".mat";
            Shader shader = Shader.Find(ShaderName);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DetailDir + detail + ".png"));
            mat.SetColor("_BaseColor", c);
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetFloat("_Glow", glow);
            mat.SetFloat("_TileSize", tile);
            mat.SetFloat("_GrainFollowsLength", grain ? 1f : 0f);
            mat.SetFloat("_Contrast", glow > 0f ? 0.6f : contrast);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_RandomOffset", 0f);
            mat.SetColor("_TopColor", Color.white);
            mat.SetFloat("_GradientFromUV", 0f);
            if (detail == "Crystal")
            {
                mat.SetFloat("_Shine", 1f);
                mat.SetColor("_RimColor", (c * 0.5f + Color.white * 0.25f) * 0.6f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Dictionary<string, Material> Materials()
        {
            if (mats != null) return mats;
            var d = new Dictionary<string, Material>();
            void Add(string n, string detail, Color c, float tile, float contrast = 1f, float smooth = 0.06f, float glow = 0f, bool grain = false)
                => d[n] = Mat(n, detail, c, tile, contrast, smooth, glow, grain);

            // model materials (names = Blender material names without the EW_ prefix)
            Add("Bark", "Wood", new Color(0.62f, 0.38f, 0.22f), 1.4f, 1.3f, 0.04f);
            Add("BarkDark", "Wood", new Color(0.46f, 0.29f, 0.18f), 1.4f, 1.3f, 0.04f);
            Add("Leaf", "Plaster", new Color(0.34f, 0.50f, 0.13f), 1.5f, 1.4f);
            Add("LeafDark", "Plaster", new Color(0.24f, 0.39f, 0.11f), 1.5f, 1.4f);
            Add("LeafLight", "Plaster", new Color(0.44f, 0.60f, 0.17f), 1.5f, 1.4f);
            Add("Moss", "Ground", new Color(0.30f, 0.50f, 0.22f), 1.2f);
            Add("Hollow", "Plaster", new Color(0.05f, 0.04f, 0.04f), 1f, 0.5f);
            Add("Fungus", "Plaster", new Color(0.80f, 0.70f, 0.52f), 0.5f);
            Add("GlowCap", "Plaster", new Color(0.35f, 0.95f, 0.85f), 0.5f, 0.6f, 0.1f, 2.2f);
            Add("Stem", "Plaster", new Color(0.80f, 0.88f, 0.82f), 0.5f, 0.6f, 0.1f, 0.35f);
            Add("ElfStone", "Plaster", new Color(0.80f, 0.85f, 0.92f), 1.6f, 0.9f);
            Add("ElfStoneDark", "Plaster", new Color(0.56f, 0.63f, 0.74f), 1.6f, 0.9f);
            Add("Rune", "Plaster", new Color(0.50f, 0.80f, 1f), 0.5f, 0.6f, 0.1f, 2.4f);
            Add("CrystalWhite", "Crystal", new Color(0.86f, 0.95f, 1f), 0.35f, 1f, 0.5f, 1.5f);
            Add("Crystal", "Crystal", new Color(0.80f, 0.86f, 1f), 0.35f, 1f, 0.5f, 0.5f);
            Add("Menhir", "Ground", new Color(0.60f, 0.64f, 0.74f), 2f, 1.1f);
            Add("Rock", "Ground", new Color(0.50f, 0.51f, 0.57f), 2.4f, 1.1f);
            Add("RockDark", "Ground", new Color(0.37f, 0.38f, 0.45f), 2.4f, 1.1f);
            Add("Vine", "Ground", new Color(0.24f, 0.42f, 0.18f), 1f);
            Add("Hill", "Ground", new Color(0.13f, 0.28f, 0.21f), 3f);
            Add("Snow", "Plaster", new Color(0.85f, 0.90f, 0.98f), 3f, 0.6f, 0.1f, 0.15f);
            Add("Rope", "Wood", new Color(0.62f, 0.50f, 0.32f), 0.4f);
            Add("Wood", "Wood", new Color(0.42f, 0.30f, 0.19f), 0.6f, 1f, 0.06f, 0f, true);
            Add("Lantern", "Plaster", new Color(0.60f, 0.90f, 1f), 0.5f, 0.6f, 0.1f, 3f);
            // grounds and dressing
            Add("ForestFloor", "Ground", new Color(0.17f, 0.27f, 0.20f), 3f);
            Add("GladeGrass", "Ground", new Color(0.20f, 0.38f, 0.34f), 2.5f);
            Add("MossPatch", "Ground", new Color(0.25f, 0.42f, 0.22f), 1.5f);
            Add("LeafLitter", "Ground", new Color(0.24f, 0.22f, 0.17f), 1.8f);
            Add("Path", "Ground", new Color(0.40f, 0.36f, 0.32f), 2.5f);
            Add("PathPale", "Floor", new Color(0.52f, 0.56f, 0.62f), 2.4f);
            Add("FarGround", "Ground", new Color(0.09f, 0.15f, 0.13f), 4f);
            Add("Firefly", "Plaster", new Color(0.80f, 0.95f, 0.35f), 1f, 0.5f, 0.1f, 1.6f);
            Add("LanternWarm", "Plaster", new Color(1f, 0.70f, 0.32f), 0.5f, 0.6f, 0.1f, 1.8f);
            // daylight versions for the gateway that stands in the Whispering Woods
            Add("Bark_Day", "Wood", new Color(0.56f, 0.34f, 0.20f), 1.4f, 1.3f, 0.04f);
            Add("BarkDark_Day", "Wood", new Color(0.46f, 0.28f, 0.17f), 1.4f, 1.3f, 0.04f);
            Add("Leaf_Day", "Plaster", new Color(0.34f, 0.55f, 0.15f), 1.5f, 1.4f);
            Add("LeafDark_Day", "Plaster", new Color(0.24f, 0.44f, 0.12f), 1.5f, 1.4f);
            Add("Moss_Day", "Ground", new Color(0.42f, 0.58f, 0.20f), 1.2f);
            Add("Vine_Day", "Ground", new Color(0.26f, 0.48f, 0.16f), 1f);
            // the marsh gate: the same Village Style templates VargraveRuntime used
            d["MarshGate_Wood"] = FromTemplate("MarshGate_Wood", "Wood", new Color(0.36f, 0.25f, 0.17f));
            d["MarshGate_Moss"] = FromTemplate("MarshGate_Moss", "Plaster", new Color(0.24f, 0.33f, 0.14f));
            mats = d;
            return d;
        }

        private static Material FromTemplate(string name, string kind, Color color)
        {
            string path = MaterialFolder + "/M_EW_" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Material template = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/VillageStyle/VS_Template_" + kind + ".mat");
                m = template != null ? new Material(template) : new Material(Shader.Find(ShaderName));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material M(string name) => Materials()[name];

        private static void ImportModels()
        {
            mats = null;
            Dictionary<string, Material> all = Materials();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ModelFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.addCollider = false;
                importer.isReadable = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (var pair in all)
                {
                    if (pair.Value != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "EW_" + pair.Key), pair.Value);
                }
                importer.SaveAndReimport();
            }
        }

        #endregion

        #region Small builders

        private static Transform Root(Scene scene, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        private static Transform Group(string name, Transform parent, Vector3 lp = default, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 lp, Vector3 size, Material mat, bool collider, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A flat disc (no collider) whose top sits at <paramref name="topY"/>.</summary>
        private static GameObject Disc(string name, Transform parent, Vector3 centre, float radius, float topY, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(centre.x, topY - 0.01f, centre.z);
            go.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.layer = 2;
            return go;
        }

        /// <summary>A strip of path between two points (parent space), no collider.</summary>
        private static GameObject Strip(string name, Transform parent, Vector3 a, Vector3 b, float width, float topY, Material mat)
        {
            Vector3 d = b - a;
            d.y = 0f;
            float len = d.magnitude;
            Vector3 mid = (a + b) * 0.5f;
            GameObject go = Cube(name, parent, new Vector3(mid.x, topY - 0.05f, mid.z), new Vector3(width, 0.1f, len + width * 0.6f), mat, false,
                Quaternion.LookRotation(d.normalized, Vector3.up));
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            go.layer = 2;
            return go;
        }

        private static GameObject Blocker(Transform parent, string name, Vector3 lp, Vector3 size, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private enum Col { Keep, None, Decor }

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>A LowPolyVillageAll prefab (Assets/PREFABS/&lt;name&gt;.prefab) at a parent-space point.</summary>
        private static GameObject P(string prefab, Transform parent, Vector3 lp, float yaw = 0f, float scale = 1f, Col col = Col.Keep, Material mat = null)
        {
            GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/" + prefab + ".prefab");
            if (pf == null)
            {
                Debug.LogWarning("[ElderwoodSetup] Missing prefab " + prefab);
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * pf.transform.localRotation;
            go.transform.localScale = pf.transform.localScale * scale;
            if (mat != null)
            {
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                    r.sharedMaterials = arr;
                }
            }
            if (col != Col.Keep)
            {
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                if (col == Col.Decor) SetLayer(go, 2);
            }
            return go;
        }

        /// <summary>One of this area's Blender models at a parent-space point.</summary>
        private static GameObject Model(string name, Transform parent, Vector3 lp, float yaw = 0f, float scale = 1f)
        {
            GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + name + ".fbx");
            if (pf == null)
            {
                Debug.LogWarning("[ElderwoodSetup] Missing model " + name);
                var missing = new GameObject(name + "_Missing");
                missing.transform.SetParent(parent, false);
                return missing;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.name = name;
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * pf.transform.localRotation;
            go.transform.localScale = pf.transform.localScale * scale;
            return go;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>A box collider round the model's own mesh, narrowed by <paramref name="shrink"/>.</summary>
        private static void MeshBox(GameObject go, float shrink = 0.8f)
        {
            MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            Bounds b = mf.sharedMesh.bounds;
            var box = mf.gameObject.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size * shrink;
        }

        /// <summary>
        /// A click-through box over a model's crown (from <paramref name="fromY"/> above its foot): the camera hides the
        /// model when the crown stands between it and the hero, and clicks still reach the ground under it.
        /// </summary>
        private static void CanopyCover(GameObject model, float fromY)
        {
            Bounds b = WorldBounds(model);
            float bottom = model.transform.position.y + fromY;
            var cover = new GameObject("Canopy_Cover");
            cover.transform.SetParent(model.transform, false);
            cover.transform.position = new Vector3(b.center.x, (bottom + b.max.y) * 0.5f, b.center.z);
            cover.transform.rotation = Quaternion.identity;
            Vector3 ls = cover.transform.lossyScale;
            cover.AddComponent<BoxCollider>().size = new Vector3(b.size.x * 0.85f / ls.x, (b.max.y - bottom) / ls.y, b.size.z * 0.85f / ls.z);
            cover.AddComponent<ClickThrough>();
        }

        private static Light PointL(Transform parent, string name, Vector3 lp, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private static float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        #endregion

        #region Clearings (where trees and undergrowth may not stand)

        private struct Lane { public Vector2 a, b; public float bare, trees; }

        private static readonly List<Lane> lanes = new List<Lane>();

        private static void AddLane(Vector3 a, Vector3 b, float bare, float trees)
        {
            lanes.Add(new Lane { a = new Vector2(a.x, a.z), b = new Vector2(b.x, b.z), bare = bare, trees = trees });
        }

        private static void AddSpot(Vector3 c, float bare, float trees) => AddLane(c, c, bare, trees);

        private static float SegDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return (p - (a + ab * t)).magnitude;
        }

        private static bool Free(Vector2 p, bool tree, float extra = 0f)
        {
            for (int i = 0; i < lanes.Count; i++)
            {
                float d = SegDistance(p, lanes[i].a, lanes[i].b);
                if (d < (tree ? lanes[i].trees : lanes[i].bare) + extra) return false;
            }
            return true;
        }

        #endregion

        #region The Elderwood scene

        private static void BuildScene()
        {
            rng = new System.Random(1313);
            lanes.Clear();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.CopyAsset(ForestScenePath, ScenePath);
            AssetDatabase.Refresh();
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(FrameworkRoots, root.name) < 0) Object.DestroyImmediate(root);
            }
            Lightmapping.lightingDataAsset = null;

            Transform ground = Root(scene, "Elderwood_Ground");
            Transform paths = Root(scene, "Elderwood_Paths");
            Transform doors = Root(scene, "Elderwood_Doors");
            Transform forest = Root(scene, "Elderwood_Forest");
            Transform dressing = Root(scene, "Elderwood_Dressing");
            Transform border = Root(scene, "Elderwood_Border");
            Transform lights = Root(scene, "Elderwood_Lights");

            BuildGround(scene, ground);
            BuildPaths(paths);
            Transform ranger = BuildRangerStation(scene);
            Transform bard = BuildBardStation(scene);
            BuildMinePath(doors);
            BuildSouthGate(doors);
            BuildSpawns(scene);
            BuildForest(forest, border);
            BuildDressing(dressing);
            BuildLights(scene, lights);

            // Quest mechanics: the stations' anchors are in place, the wiring adds the rest (prints, snares, cache, song)
            Physics.SyncTransforms();
            Transform temp = Root(scene, "UQ_Wiring_Temp");
            ranger.SetParent(temp, true);
            bard.SetParent(temp, true);
            UniqueQuestsWiring.All(temp);
            ranger.SetParent(null, true);
            bard.SetParent(null, true);
            Object.DestroyImmediate(temp.gameObject);
            DressRangerAfterWiring(ranger);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[ElderwoodSetup] Built " + ScenePath);
        }

        private static void BuildGround(Scene scene, Transform ground)
        {
            // Visual floor in tiles (so each tile keeps its own nearby point lights), one collider under all of it
            const float tile = 16f;
            for (int ix = -3; ix <= 3; ix++)
            {
                for (int iz = -3; iz <= 3; iz++)
                {
                    GameObject t = Cube("Floor_" + (ix + 3) + "_" + (iz + 3), ground, new Vector3(ix * tile, -0.25f, iz * tile), new Vector3(tile, 0.5f, tile), M("ForestFloor"), false);
                    t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            var solid = new GameObject("Ground_Collider");
            solid.transform.SetParent(ground, false);
            solid.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            solid.AddComponent<BoxCollider>().size = new Vector3(112f, 1f, 112f);
            GameObject far = Cube("Far_Ground", ground, new Vector3(0f, -0.45f, 0f), new Vector3(420f, 0.5f, 420f), M("FarGround"), false);
            far.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // The moonlit glade's turf
            Disc("Glade_Turf", ground, GladeCentre, 11.5f, 0.012f, M("GladeGrass"));

            var floor = new GameObject("Safety_Floor");
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0f, -6f, 0f);
            floor.AddComponent<BoxCollider>().size = new Vector3(200f, 1f, 200f);

            // Invisible walls at the edge of the walked area
            Transform walls = Group("World_Bounds", ground);
            Blocker(walls, "Bound_West", new Vector3(-31f, 4f, 0f), new Vector3(2f, 8f, 64f));
            Blocker(walls, "Bound_East", new Vector3(36f, 4f, 0f), new Vector3(2f, 8f, 64f));
            Blocker(walls, "Bound_South", new Vector3(2f, 4f, -29.5f), new Vector3(70f, 8f, 2f));
            Blocker(walls, "Bound_North", new Vector3(2f, 4f, 29.5f), new Vector3(70f, 8f, 2f));
        }

        // Main path: gate, first fork (the ranger's trail west), second fork (the mine path east), the glade
        private static readonly Vector3[] MainPath =
        {
            new Vector3(10f, 0f, -27.5f), new Vector3(10f, 0f, -20f), new Vector3(8.5f, 0f, -12f), new Vector3(6f, 0f, -5f),
            new Vector3(1.5f, 0f, -1f), new Vector3(-2f, 0f, 1.5f), new Vector3(-2f, 0f, 6.2f),
        };

        private static readonly Vector3[] MinePath = { new Vector3(6f, 0f, -5f), new Vector3(10.5f, 0f, 3f), new Vector3(14.5f, 0f, 9.5f), new Vector3(16f, 0f, 13f) };

        private static void BuildPaths(Transform paths)
        {
            Material dirt = M("Path");
            for (int i = 0; i + 1 < MainPath.Length; i++)
            {
                Strip("Main_" + i, paths, MainPath[i], MainPath[i + 1], 3.2f, 0.020f + i * 0.0015f, dirt);
                AddLane(MainPath[i], MainPath[i + 1], 1.9f, 4.4f);
            }
            for (int i = 0; i + 1 < MinePath.Length; i++)
            {
                Strip("ToMine_" + i, paths, MinePath[i], MinePath[i + 1], 2.8f, 0.031f + i * 0.0015f, dirt);
                AddLane(MinePath[i], MinePath[i + 1], 1.8f, 4.2f);
            }
            // the spur to the ranger's trail head
            Vector3 a = new Vector3(8.5f, 0f, -12f), b = new Vector3(2.6f, 0f, -12f);
            Strip("ToTrail", paths, a, b, 2.8f, 0.018f, dirt);
            AddLane(a, b, 1.8f, 4.2f);
        }

        private static Transform Anchor(Transform parent, string name, Vector3 lp, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        // ---------------------------------------------------------------- Ranger: The White Hart's Trail
        private static Transform BuildRangerStation(Scene scene)
        {
            Transform st = Root(scene, UniqueQuestsWiring.StationName(CharacterClassType.Ranger));
            st.SetPositionAndRotation(RangerStation, Quaternion.Euler(0f, RangerYaw, 0f));
            Anchor(st, "Spawn_UQ_Ranger", new Vector3(0f, 0.1f, -9.6f));
            Anchor(st, "ChestSpot", new Vector3(0f, 0f, 8f));

            // The trail (kept under the hoofprints' height: they sit 1.2 cm over the ground)
            Transform trail = Group("Trail", st);
            Material dirt = M("Path");
            Strip("Trail_Main", trail, new Vector3(0f, 0f, -10.6f), new Vector3(0f, 0f, 7.6f), 3.4f, 0.008f, dirt);
            AddLane(st.TransformPoint(new Vector3(0f, 0f, -11.4f)), st.TransformPoint(new Vector3(0f, 0f, 8.5f)), 2.0f, 4.0f);
            float[] forkZ = { -6f, -1f, 4f };
            for (int f = 0; f < 3; f++)
            {
                float z = forkZ[f];
                Transform fork = Anchor(st, "Fork_" + (f + 1), new Vector3(0f, 0f, z));
                P("Rock_1", fork, new Vector3(-2.2f, 0f, -0.7f), 25f * f, 0.22f, Col.Decor, M("Rock"));
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 end = new Vector3(s * 4f, 0f, z + 2.5f);
                    Transform endT = Anchor(st, "Fork_" + (f + 1) + (s < 0 ? "_L" : "_R"), end);
                    Strip("Branch_" + (f + 1) + (s < 0 ? "_L" : "_R"), trail, new Vector3(s * 0.6f, 0f, z + 0.3f), new Vector3(s * 4.3f, 0f, z + 2.7f), 1.6f, 0.009f + f * 0.0005f, dirt);
                    AddLane(fork.position, st.TransformPoint(new Vector3(s * 5f, 0f, z + 3.1f)), 1.3f, 3.0f);
                    // each branch runs out at a fallen, mossy log
                    float yaw = Mathf.Atan2(s * 4f, 2.5f) * Mathf.Rad2Deg;
                    P("Log", endT, new Vector3(s * 1.5f, 0f, 1.0f), yaw + 90f, f == 1 ? 1.25f : 1.1f, Col.Keep);
                }
            }

            // The cache tree: the ancient elder oak, its rope bough reaching back over the chest spot
            Transform cache = Anchor(st, "CacheTree", new Vector3(0f, 0f, 9f));
            Anchor(cache, "Rope_Branch", new Vector3(0f, 8.2f, -1f));
            Model("Elder_Oak", cache, new Vector3(0f, 0f, 4.5f), 0f, OakScale);
            var trunkGo = new GameObject("Trunk_Collider");
            trunkGo.transform.SetParent(cache, false);
            trunkGo.transform.localPosition = new Vector3(0f, 0f, 4.5f);
            var capsule = trunkGo.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 4.5f, 0f);
            capsule.radius = 2.5f;
            capsule.height = 9f;
            GameObject canopy = Model("Elder_Oak_Canopy", cache, new Vector3(0f, 0f, 4.5f), 0f, OakScale);
            CanopyCover(canopy, 10.5f);
            AddSpot(cache.TransformPoint(new Vector3(0f, 0f, 4.5f)), 6f, 11.5f);
            AddSpot(st.TransformPoint(new Vector3(0f, 0f, 8f)), 2.6f, 5f);
            PointL(cache, "Oak_Moonshaft", new Vector3(0f, 5.5f, -3f), new Color(0.62f, 0.76f, 1f), 2.6f, 18f);
            PointL(st, "Trail_Glow_1", new Vector3(0f, 4f, -6f), new Color(0.5f, 0.66f, 1f), 1.1f, 11f);
            PointL(st, "Trail_Glow_2", new Vector3(0f, 4f, 1.5f), new Color(0.5f, 0.66f, 1f), 1.1f, 11f);
            return st;
        }

        /// <summary>Ferns and bushes between the branches (the "tree walls"), added once the forks are wired.</summary>
        private static void DressRangerAfterWiring(Transform st)
        {
            Transform walls = Group("Tree_Walls", st);
            foreach (float z in new[] { -8.2f, -3.4f, 1.6f, 6.4f })
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    P(z > 6f ? "Fern" : "Bush_1", walls, new Vector3(s * 3.3f, 0f, z), rng.Next(360), 0.8f, Col.Decor);
                    P("Bush_2", walls, new Vector3(s * 5.6f, 0f, z - 0.3f), rng.Next(360), 1.1f, Col.Decor);
                    P("Fern", walls, new Vector3(s * 7.4f, 0f, z + 0.2f), rng.Next(360), 0.85f, Col.Decor);
                }
            }
            (Vector3 at, float yaw, float scale)[] caps =
            {
                (new Vector3(-2.4f, 0f, -9.4f), 40f, 1.1f), (new Vector3(2.3f, 0f, -3.6f), 160f, 0.9f), (new Vector3(-2.2f, 0f, 2.4f), 250f, 1.0f),
                (new Vector3(3.2f, 0f, 9.4f), 10f, 1.2f), (new Vector3(-3.6f, 0f, 10.4f), 100f, 1.0f),
            };
            foreach (var c in caps) SetLayer(Model("Glow_Mushrooms", walls, c.at, c.yaw, c.scale), 2);
        }

        // ---------------------------------------------------------------- Bard: The Song of the Singing Stones
        private static readonly float[] StoneAngles = { 252f, 324f, 36f, 108f, 180f };

        private static Transform BuildBardStation(Scene scene)
        {
            Transform st = Root(scene, UniqueQuestsWiring.StationName(CharacterClassType.Bard));
            st.SetPositionAndRotation(BardStation, Quaternion.Euler(0f, BardYaw, 0f));
            Anchor(st, "Spawn_UQ_Bard", new Vector3(0f, 0.1f, -9.6f));
            Anchor(st, "ChestSpot", new Vector3(0f, 0f, 12.1f));
            Vector3 ring = new Vector3(0f, 0f, 2f);

            // The echo stone on its dais; a pale ring path links the five singing stones
            Disc("Ring_Path", st, ring, 6.3f, 0.024f, M("PathPale"));
            Disc("Ring_Grass", st, ring, 4.3f, 0.03f, M("GladeGrass"));
            Model("Echo_Dais", st, ring + Vector3.up * 0.02f);
            Transform echo = Anchor(st, "EchoStone", ring);
            Model("Echo_Stone", echo, new Vector3(0f, 0.24f, 0f));
            PointL(st, "Echo_Glow", ring + new Vector3(0f, 3.6f, -0.8f), new Color(0.75f, 0.9f, 1f), 1.7f, 7f);

            Transform menhirs = Group("Standing_Stones", st);
            string[] kinds = { "Singing_Stone_A", "Singing_Stone_B", "Singing_Stone_C", "Singing_Stone_B", "Singing_Stone_A" };
            // tops of the menhirs in Blender (x, y, z), from the build script's report
            Vector3[] tops = { new Vector3(0.15f, -0.1f, 3.3f), new Vector3(-0.2f, 0.05f, 2.9f), new Vector3(0.05f, 0.18f, 3.6f), new Vector3(-0.2f, 0.05f, 2.9f), new Vector3(0.15f, -0.1f, 3.3f) };
            for (int i = 0; i < 5; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, StoneAngles[i], 0f);
                Vector3 at = ring + turn * new Vector3(0f, 0f, 5f);
                GameObject menhir = Model(kinds[i], menhirs, at, StoneAngles[i]);   // its rune face (-Z) looks at the echo stone
                menhir.name = "Menhir_" + (i + 1);
                Blocker(menhirs, "Menhir_Collider_" + (i + 1), at + Vector3.up * 1.6f, new Vector3(1.4f, 3.2f, 1.4f), turn);

                Transform stone = Anchor(st, "Stone_" + (i + 1), at, StoneAngles[i] + 180f);
                Vector3 top = tops[i];
                Vector3 crown = st.TransformPoint(at + turn * new Vector3(-top.x, top.z, -top.y));
                GameObject crystal = Model(i % 2 == 0 ? "Singing_Crystal_A" : "Singing_Crystal_B", stone, Vector3.zero, 40f * i);
                crystal.transform.position = crown;
                Light l = PointL(stone, "Stone_Glow", Vector3.zero, SingingStones.NoteColors[i], 1.2f, 5f);
                l.transform.position = crown + Vector3.up * 0.4f;
            }

            // The elven vault: the arch, its sealed door, and a horseshoe of mossy rock open to the sky
            Transform vault = Anchor(st, "VaultArch", new Vector3(0f, 0f, 10f));
            Model("Elven_Arch", vault, Vector3.zero);
            Model("Elven_Vault_Mound", vault, Vector3.zero);
            Transform door = Anchor(vault, "VaultDoor", new Vector3(0f, 0f, 0.55f));
            Model("Elven_Vault_Door", door, Vector3.zero);
            var doorBox = door.gameObject.AddComponent<BoxCollider>();
            doorBox.center = new Vector3(0f, 2.5f, 0f);
            doorBox.size = new Vector3(4.2f, 5f, 0.5f);
            Blocker(vault, "Arch_Leg_L", new Vector3(-2.3f, 2.5f, 0f), new Vector3(1.0f, 5f, 1.3f));
            Blocker(vault, "Arch_Leg_R", new Vector3(2.3f, 2.5f, 0f), new Vector3(1.0f, 5f, 1.3f));
            Blocker(vault, "Mound_L", new Vector3(-4.4f, 2.5f, 1.6f), new Vector3(3.4f, 5f, 5.2f));
            Blocker(vault, "Mound_R", new Vector3(4.4f, 2.5f, 1.6f), new Vector3(3.4f, 5f, 5.2f));
            Blocker(vault, "Mound_Back", new Vector3(0f, 2.5f, 5.4f), new Vector3(12f, 5f, 3.6f));
            PointL(vault, "Vault_Glow", new Vector3(0f, 3.6f, -2f), new Color(0.55f, 0.75f, 1f), 2f, 9f);
            PointL(vault, "Niche_Glow", new Vector3(0f, 2.2f, 2f), new Color(0.7f, 0.85f, 1f), 1.2f, 5f);

            AddSpot(st.TransformPoint(ring), 6.6f, 12.2f);
            AddSpot(st.TransformPoint(new Vector3(0f, 0f, 13.5f)), 7.6f, 9.5f);
            AddLane(st.TransformPoint(new Vector3(0f, 0f, 6f)), st.TransformPoint(new Vector3(0f, 0f, 10f)), 3.2f, 8f);
            // flagged approach from the ring to the arch
            Strip("Vault_Walk", st, new Vector3(0f, 0f, 8.2f), new Vector3(0f, 0f, 9.6f), 3.2f, 0.026f, M("PathPale"));
            return st;
        }

        // ---------------------------------------------------------------- doors and arrival points
        private static void BuildSouthGate(Transform doors)
        {
            // The group faces out of the zone (south); the trigger and the teleporter sit on the group itself
            var gate = new GameObject(DoorToForest);
            gate.transform.SetParent(doors, false);
            gate.transform.SetPositionAndRotation(SouthGate, Quaternion.Euler(0f, 180f, 0f));
            CanopyCover(Model("Root_Gate", gate.transform, Vector3.zero), 7.2f);
            Blocker(gate.transform, "Trunk_L", new Vector3(-3.4f, 2.5f, 0f), new Vector3(2.2f, 5f, 2f));
            Blocker(gate.transform, "Trunk_R", new Vector3(3.4f, 2.5f, 0f), new Vector3(2.2f, 5f, 2f));
            Blocker(gate.transform, "Side_L", new Vector3(-9f, 2.5f, 0.5f), new Vector3(9f, 5f, 1f));
            Blocker(gate.transform, "Side_R", new Vector3(9f, 2.5f, 0.5f), new Vector3(9f, 5f, 1f));
            Anchor(gate.transform, ZoneExitSign.SignAnchorName, new Vector3(0f, 6.9f, -0.9f));
            var box = gate.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.5f, 0.3f);
            box.size = new Vector3(4.6f, 3f, 1.6f);
            var door = gate.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(ForestSceneName, ForestSpawn, "Forest", "Return to the Whispering Woods", 4.5f, true);
            PointL(gate.transform, "Lantern_Light", new Vector3(-0.25f, 5.2f, 0f), new Color(0.6f, 0.88f, 1f), 2f, 9f);
            AddSpot(SouthGate, 2.6f, 5.5f);
        }

        private static void BuildMinePath(Transform doors)
        {
            // A rocky ramp climbing north-east toward the mountains
            Vector3 d3 = RampHead - RampFoot;
            Vector3 flat = new Vector3(d3.x, 0f, d3.z).normalized;
            Quaternion slope = Quaternion.LookRotation(d3.normalized, Vector3.up);
            Quaternion yaw = Quaternion.LookRotation(flat, Vector3.up);
            Vector3 up = slope * Vector3.up;
            float len = d3.magnitude;
            Transform ramp = Group("Mine_Path", doors);
            Cube("Ramp", ramp, (RampFoot + RampHead) * 0.5f - up * 3f - d3.normalized * 0.2f, new Vector3(5.4f, 6f, len + 1.2f), M("Rock"), true, slope);
            GameObject top = Cube("Ramp_Dirt", ramp, (RampFoot + RampHead) * 0.5f + up * 0.015f, new Vector3(3f, 0.03f, len + 0.6f), M("Path"), false, slope);
            top.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Vector3 landing = RampHead + flat * 3.4f;
            Cube("Landing", ramp, new Vector3(landing.x, RampHead.y - 3f, landing.z), new Vector3(7.5f, 6f, 7.2f), M("Rock"), true, yaw);
            GameObject landDirt = Cube("Landing_Dirt", ramp, new Vector3(landing.x, RampHead.y + 0.012f, landing.z), new Vector3(3.2f, 0.03f, 7f), M("Path"), false, yaw);
            landDirt.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Vector3 side = yaw * Vector3.right;
            // rails of invisible stone so nobody steps off the side
            for (int s = -1; s <= 1; s += 2)
            {
                Blocker(ramp, "Rail_" + (s < 0 ? "L" : "R"), (RampFoot + RampHead) * 0.5f + flat * 3.5f + side * (s * 2.9f) + Vector3.up * 2f, new Vector3(0.8f, 8f, len + 8f), yaw);
            }
            Blocker(ramp, "Rail_End", RampHead + flat * 7.6f + Vector3.up * 2.5f, new Vector3(8f, 6f, 1f), yaw);

            // Rock walls along both sides, stepping up with the path
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    float t = (i + 0.35f) / 3.4f;
                    Vector3 at = Vector3.Lerp(RampFoot, RampHead + flat * 5f, t) + side * (s * (5.6f + Rand(-0.3f, 0.6f)));
                    at.y = Mathf.Max(0f, Mathf.Lerp(-1.2f, RampHead.y - 1.2f, t));
                    GameObject cliff = Model("Cliff_Rock", ramp, at, yaw.eulerAngles.y + (s < 0 ? -90f : 90f) + Rand(-12f, 12f), Rand(0.8f, 1.05f));
                    cliff.name = "Cliff_" + (s < 0 ? "L" : "R") + i;
                }
                Model("Mossy_Rocks_A", ramp, RampFoot + side * (s * 3.6f) - flat * 1.2f, rng.Next(360), 0.9f);
            }
            // The head of the path: a timbered notch in the rock, the way on to Ironridge
            var gate = new GameObject(DoorToMine);
            gate.transform.SetParent(doors, false);
            gate.transform.SetPositionAndRotation(RampHead + flat * 5.6f, yaw);
            Material wood = M("Wood");
            Cube("Post_L", gate.transform, new Vector3(-2.3f, 2.2f, 0f), new Vector3(0.45f, 4.4f, 0.45f), wood, true);
            Cube("Post_R", gate.transform, new Vector3(2.3f, 2.2f, 0f), new Vector3(0.45f, 4.4f, 0.45f), wood, true);
            Cube("Lintel", gate.transform, new Vector3(0f, 4.55f, 0f), new Vector3(5.5f, 0.45f, 0.55f), wood, false);
            Cube("Brace_L", gate.transform, new Vector3(-1.7f, 3.8f, 0f), new Vector3(0.25f, 1.7f, 0.3f), wood, false, Quaternion.Euler(0f, 0f, -45f));
            Cube("Brace_R", gate.transform, new Vector3(1.7f, 3.8f, 0f), new Vector3(0.25f, 1.7f, 0.3f), wood, false, Quaternion.Euler(0f, 0f, 45f));
            Cube("Lantern", gate.transform, new Vector3(1.2f, 3.9f, -0.1f), new Vector3(0.3f, 0.42f, 0.3f), M("LanternWarm"), false);
            GameObject back = Model("Cliff_Rock", gate.transform, new Vector3(0f, -0.5f, 5.6f), 180f, 1.25f);
            back.name = "Cliff_Back";
            P("Rock_2", gate.transform, new Vector3(-5.2f, -0.6f, 1.2f), 40f, 0.9f, Col.None, M("Rock"));
            P("Rock_2", gate.transform, new Vector3(5.4f, -0.6f, 1.4f), 200f, 0.95f, Col.None, M("RockDark"));
            Cube("Notch_Dark", gate.transform, new Vector3(0f, 2.2f, 2.4f), new Vector3(4.4f, 4.4f, 0.2f), M("Hollow"), false);
            Anchor(gate.transform, ZoneExitSign.SignAnchorName, new Vector3(0f, 5.5f, -0.5f));
            var box = gate.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.5f, 0.2f);
            box.size = new Vector3(4.2f, 3f, 1.6f);
            var door = gate.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(MapExpansionZones.MineScene, MineSpawn, "IronridgeMine", "Climb to Ironridge Mine", 4.5f, true);
            PointL(gate.transform, "Lantern_Light", new Vector3(1.2f, 3.6f, -0.8f), new Color(1f, 0.74f, 0.42f), 2f, 10f);

            AddLane(RampFoot - flat * 1f, RampHead + flat * 10f, 4.2f, 9.5f);
            // distant crags over the trees
            Transform peaks = Group("Mountains", doors);
            Model("Mountain_Peak", peaks, new Vector3(62f, -1f, 44f), 20f, 1.7f);
            Model("Mountain_Peak", peaks, new Vector3(34f, -1f, 74f), 140f, 1.5f);
            Model("Mountain_Peak", peaks, new Vector3(84f, -1f, 14f), 250f, 1.3f);
        }

        private static void BuildSpawns(Scene scene)
        {
            var south = new GameObject(SpawnFromForest);
            SceneManager.MoveGameObjectToScene(south, scene);
            south.transform.SetPositionAndRotation(SouthArrival, Quaternion.identity);
            south.layer = 2;
            south.AddComponent<StartSpawnPoint>();
            var sc = south.AddComponent<BoxCollider>();
            sc.isTrigger = true;
            sc.size = new Vector3(2f, 2f, 2f);

            Vector3 flat = new Vector3(RampHead.x - RampFoot.x, 0f, RampHead.z - RampFoot.z).normalized;
            var mine = new GameObject(SpawnFromMine);
            SceneManager.MoveGameObjectToScene(mine, scene);
            mine.transform.SetPositionAndRotation(RampHead + flat * 1.2f + Vector3.up * 0.5f, Quaternion.LookRotation(-flat, Vector3.up));

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "PlayerHero") r.transform.SetPositionAndRotation(SouthArrival, Quaternion.identity);
                if (r.name == "Main Camera") r.transform.position = SouthArrival + new Vector3(0f, 12f, -12f);
            }
            AddSpot(SouthArrival, 2.5f, 4.5f);
        }

        // ---------------------------------------------------------------- trees, hills, undergrowth
        private static readonly string[] OldTrees = { "Tree_1", "Tree_4", "Tree_2_1", "Tree_2", "Pine_tree", "Tree_1", "Tree_4", "Pine_tree_2" };

        private static void BuildForest(Transform forest, Transform border)
        {
            var placed = new List<Vector2>();
            int inside = 0, outside = 0;
            Transform inner = Group("Old_Trees", forest);
            Transform outer = Group("Edge_Trees", border);
            for (int attempt = 0; attempt < 5200; attempt++)
            {
                var p = new Vector2(Rand(-50f, 54f), Rand(-48f, 48f));
                bool walked = p.x > -31f && p.x < 35f && p.y > -29.5f && p.y < 29.5f;
                // the far north-east is bare mountain side
                if (p.x > 30f && p.y > 6f) continue;
                if (!Free(p, true)) continue;
                bool glade = (p - new Vector2(GladeCentre.x, GladeCentre.z)).magnitude < 16f;
                float gap = walked ? (glade ? 5.6f : 4.7f) : 4.0f;
                bool clash = false;
                for (int i = 0; i < placed.Count && !clash; i++) clash = (placed[i] - p).sqrMagnitude < gap * gap;
                if (clash) continue;
                placed.Add(p);
                string kind = OldTrees[rng.Next(OldTrees.Length)];
                float scale = kind.StartsWith("Pine") ? Rand(1.0f, 1.35f) : Rand(1.15f, 1.6f);
                if (!walked) scale *= 1.15f;
                P(kind, walked ? inner : outer, new Vector3(p.x, Rand(-0.25f, -0.05f), p.y), rng.Next(360), scale, walked ? Col.Keep : Col.None);
                if (walked) inside++; else outside++;
            }
            Debug.Log($"[ElderwoodSetup] Trees: {inside} in the walked wood, {outside} at the edge.");

            // Hills behind the edge trees
            Transform hills = Group("Hills", border);
            float[,] spots =
            {
                { -52f, -22f, 80f, 1.7f }, { -54f, 10f, 95f, 1.8f }, { -46f, 40f, 130f, 1.6f }, { -16f, 50f, 175f, 1.7f }, { 12f, 52f, 185f, 1.5f },
                { 56f, -6f, 95f, 1.6f }, { 54f, -34f, 60f, 1.7f }, { 22f, -52f, 5f, 1.8f }, { -18f, -52f, -8f, 1.7f }, { -48f, -46f, 40f, 1.5f },
            };
            for (int i = 0; i < spots.GetLength(0); i++)
            {
                GameObject hill = Model("Hill_Mound", hills, new Vector3(spots[i, 0], -0.5f, spots[i, 1]), spots[i, 2], spots[i, 3]);
                hill.name = "Hill_" + i;
            }
        }

        private static void BuildDressing(Transform dressing)
        {
            // Fallen giants and boulders
            Transform big = Group("Logs_And_Rocks", dressing);
            (string model, Vector3 at, float yaw, float scale)[] set =
            {
                ("Hollow_Log", new Vector3(15.5f, 0f, -16.5f), 25f, 1f), ("Hollow_Log", new Vector3(-4f, 0f, -4.5f), 100f, 0.9f), ("Hollow_Log", new Vector3(20f, 0f, 2f), 150f, 0.95f),
                ("Mossy_Rocks_A", new Vector3(4.5f, 0f, -18f), 0f, 1f), ("Mossy_Rocks_B", new Vector3(13.5f, 0f, -7f), 80f, 1.2f), ("Mossy_Rocks_A", new Vector3(-26f, 0f, -2f), 200f, 1.2f),
                ("Mossy_Rocks_B", new Vector3(1f, 0f, -8.5f), 30f, 1f), ("Mossy_Rocks_A", new Vector3(12f, 0f, 16f), 120f, 1.1f), ("Mossy_Rocks_B", new Vector3(-13.5f, 0f, 6f), 310f, 1.3f),
                ("Mossy_Rocks_B", new Vector3(8.5f, 0f, 22f), 60f, 1.4f), ("Mossy_Rocks_A", new Vector3(-14f, 0f, 21f), 260f, 1.2f), ("Mossy_Rocks_B", new Vector3(24f, 0f, -22f), 10f, 1.3f),
            };
            foreach (var s in set)
            {
                GameObject go = Model(s.model, big, s.at, s.yaw, s.scale);
                MeshBox(go, 0.7f);
                AddSpot(s.at, 2.4f, 3.4f);
            }

            // Glowing mushrooms mark the ways through the dark wood
            Transform glow = Group("Glow_Mushrooms", dressing);
            Vector3[] caps =
            {
                new Vector3(12.2f, 0f, -24f), new Vector3(7.6f, 0f, -17.5f), new Vector3(11.2f, 0f, -11f), new Vector3(4.2f, 0f, -14.2f), new Vector3(8.6f, 0f, -4f),
                new Vector3(3.6f, 0f, -4.8f), new Vector3(-4.4f, 0f, 0.6f), new Vector3(12.6f, 0f, 2.2f), new Vector3(12.4f, 0f, 10.2f), new Vector3(18.6f, 0f, 11.2f),
            };
            for (int i = 0; i < caps.Length; i++)
            {
                GameObject m = Model("Glow_Mushrooms", glow, caps[i], rng.Next(360), Rand(0.9f, 1.4f));
                SetLayer(m, 2);
                if (i % 2 == 0) PointL(m.transform, "Glow", new Vector3(0f, 0.9f, 0f), new Color(0.35f, 0.95f, 0.85f), 1.3f, 5.5f);
                AddSpot(caps[i], 0.9f, 0f);
            }

            // Moss and leaf litter on the forest floor
            Transform floor = Group("Floor_Patches", dressing);
            for (int i = 0; i < 70; i++)
            {
                var p = new Vector2(Rand(-30f, 33f), Rand(-28f, 28f));
                if ((p - new Vector2(GladeCentre.x, GladeCentre.z)).magnitude < 12.5f) continue;
                bool moss = i % 3 != 0;
                Disc(moss ? "Moss" : "Litter", floor, new Vector3(p.x, 0f, p.y), Rand(1.4f, 3.4f), 0.004f + (i % 5) * 0.0008f, M(moss ? "MossPatch" : "LeafLitter"));
            }

            // Undergrowth: ferns and bushes in the wood, flowers and crystals round the glade
            Transform under = Group("Undergrowth", dressing);
            string[] wood = { "Fern", "Fern", "Bush_1", "Bush_2", "Plant", "Grass_2", "Grass_3", "Mushroom_1", "Mushroom_2", "Mushroom_3", "Mushroom_4", "Stump" };
            for (int i = 0; i < 520; i++)
            {
                var p = new Vector2(Rand(-31f, 34f), Rand(-29f, 29f));
                if (!Free(p, false, 0.2f)) continue;
                if (p.x > 22f && p.y > 8f) continue;
                string kind = wood[rng.Next(wood.Length)];
                if (kind == "Stump" && rng.Next(3) != 0) kind = "Fern";
                P(kind, under, new Vector3(p.x, 0f, p.y), rng.Next(360), Rand(0.7f, 1.2f), Col.Decor);
            }
            Transform glade = Group("Glade_Flowers", dressing);
            string[] soft = { "Flowers_1", "Flowers_2", "Grass_2", "Flower", "Grass_1" };
            for (int i = 0; i < 46; i++)
            {
                float a = Rand(0f, 360f), r = Rand(6.9f, 11f);
                Vector3 at = GladeCentre + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, r);
                if (at.z > 17.5f && Mathf.Abs(at.x - GladeCentre.x) < 7.5f) continue;
                if (at.z < 2.5f && Mathf.Abs(at.x - GladeCentre.x) < 2.2f) continue;
                P(soft[i % soft.Length], glade, at, rng.Next(360), Rand(0.8f, 1.1f), Col.Decor);
            }
            (Vector3 at, int kind, float scale)[] crystals =
            {
                (new Vector3(-10.5f, 0f, 20.2f), 2, 0.8f), (new Vector3(6.8f, 0f, 20.4f), 4, 0.7f), (new Vector3(-11.8f, 0f, 10f), 1, 0.5f),
                (new Vector3(8.4f, 0f, 14.5f), 5, 0.55f), (new Vector3(-9f, 0f, 3.5f), 3, 0.45f), (new Vector3(5.2f, 0f, 3.2f), 2, 0.4f),
            };
            foreach (var c in crystals)
            {
                P("Crystal_" + c.kind, glade, c.at, rng.Next(360), c.scale, Col.Decor, M("CrystalWhite"));
            }
        }

        private static void BuildLights(Scene scene, Transform lights)
        {
            Color fog = new Color(0.055f, 0.085f, 0.16f);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "Directional Light")
                {
                    r.name = "Moonlight";
                    r.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
                    Light moon = r.GetComponent<Light>();
                    moon.color = new Color(0.62f, 0.74f, 1f);
                    moon.intensity = 0.95f;
                    moon.shadows = LightShadows.Soft;
                    moon.shadowStrength = 0.55f;
                    RenderSettings.sun = moon;
                }
                if (r.name == "Main Camera")
                {
                    Camera cam = r.GetComponent<Camera>();
                    if (cam != null)
                    {
                        cam.clearFlags = CameraClearFlags.SolidColor;
                        cam.backgroundColor = fog;
                    }
                }
            }
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.25f, 0.33f, 0.55f);
            RenderSettings.ambientEquatorColor = new Color(0.17f, 0.23f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.09f, 0.12f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 105f;

            // Moonlight pooling in the glade
            PointL(lights, "Glade_Moon_W", GladeCentre + new Vector3(-6f, 9f, -2f), new Color(0.55f, 0.66f, 1f), 1.6f, 22f);
            PointL(lights, "Glade_Moon_E", GladeCentre + new Vector3(6f, 9f, 3f), new Color(0.55f, 0.66f, 1f), 1.6f, 22f);

            Fireflies(lights, "Fireflies_Glade", GladeCentre + new Vector3(0f, 1.7f, 0f), new Vector3(22f, 2.6f, 20f), 60, 8f);
            Fireflies(lights, "Fireflies_Wood", new Vector3(2f, 1.6f, -13f), new Vector3(46f, 2.4f, 24f), 45, 5f);
        }

        private static void Fireflies(Transform parent, string name, Vector3 at, Vector3 box, int max, float rate)
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.075f);
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.4f;
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Mesh;
            rend.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            rend.sharedMaterial = M("Firefly");
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        #endregion

        #region Whispering Woods: the Elderwood gateway and the saved marsh gate

        private static void AddForestEntrances()
        {
            Scene scene = EditorSceneManager.OpenScene(ForestScenePath, OpenSceneMode.Single);
            Material pathMat = null;
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == ForestEntranceRoot || r.name == MarshGateRoot) Object.DestroyImmediate(r);
            }
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name != "Zone_Dressing") continue;
                Transform p = r.transform.Find("Paths");
                Renderer pr = p != null ? p.GetComponentInChildren<Renderer>() : null;
                if (pr != null) pathMat = pr.sharedMaterial;
            }
            if (pathMat == null) pathMat = M("Path");

            // ---- Elderwood_Entrance: a living gateway in front of the north tree line, east of the Courtyard gate
            Transform root = Root(scene, ForestEntranceRoot);
            root.position = ForestEntrance;
            var gate = new GameObject(ForestDoor);
            gate.transform.SetParent(root, false);   // faces north, out of the woods
            GameObject model = Model("Root_Gate", gate.transform, Vector3.zero);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null) continue;
                    string key = arr[i].name.Replace("M_EW_", string.Empty) + "_Day";
                    if (Materials().TryGetValue(key, out Material day)) arr[i] = day;
                }
                r.sharedMaterials = arr;
            }
            CanopyCover(model, 7.2f);
            Blocker(gate.transform, "Trunk_L", new Vector3(-3.4f, 2.5f, 0f), new Vector3(2.2f, 5f, 2f));
            Blocker(gate.transform, "Trunk_R", new Vector3(3.4f, 2.5f, 0f), new Vector3(2.2f, 5f, 2f));
            Anchor(gate.transform, ZoneExitSign.SignAnchorName, new Vector3(0f, 6.9f, -0.9f));
            var box = gate.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.5f, 0.3f);
            box.size = new Vector3(4.6f, 3f, 1.6f);
            var door = gate.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(MapExpansionZones.ElderwoodScene, SpawnFromForest, "Elderwood", "Enter " + MapExpansionZones.ElderwoodName, 4.5f, true);
            PointL(gate.transform, "Lantern_Light", new Vector3(-0.25f, 5.2f, -0.2f), new Color(0.6f, 0.88f, 1f), 2.2f, 9f);

            // a side path from the Courtyard road
            Transform spur = Group("Path_Spur", root);
            Vector3[] pts = { new Vector3(4.5f, 0f, 43.5f), new Vector3(11f, 0f, 43f), new Vector3(17f, 0f, 43.6f), new Vector3(21f, 0f, 46.6f) };
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                Strip("Spur_" + i, spur, pts[i] - ForestEntrance, pts[i + 1] - ForestEntrance, 2.8f, 0.035f + i * 0.002f, pathMat);
            }
            var spawn = new GameObject(ForestSpawn);
            spawn.transform.SetParent(root, false);
            spawn.transform.SetPositionAndRotation(ForestArrival, Quaternion.Euler(0f, 180f, 0f));

            // ---- Marsh_Gate: what VargraveRuntime.BuildMarshGate made at runtime, now saved in the scene
            Transform marsh = Root(scene, MarshGateRoot);
            var group = new GameObject(VargraveRuntime.MarshGateName);
            group.transform.SetParent(marsh, false);
            group.transform.SetPositionAndRotation(MarshGatePos, Quaternion.LookRotation(Vector3.left, Vector3.up));
            Material wood = M("MarshGate_Wood"), moss = M("MarshGate_Moss");
            Cube("Post_L", group.transform, new Vector3(-1.9f, 2.2f, 0f), new Vector3(0.45f, 4.4f, 0.45f), wood, true);
            Cube("Post_R", group.transform, new Vector3(1.9f, 2.2f, 0f), new Vector3(0.45f, 4.4f, 0.45f), wood, true);
            Cube("Lintel", group.transform, new Vector3(0f, 4.5f, 0f), new Vector3(4.6f, 0.4f, 0.55f), wood, true);
            Cube("Moss_L", group.transform, new Vector3(-0.8f, 4.25f, 0.05f), new Vector3(1.4f, 0.5f, 0.12f), moss, true);
            Cube("Moss_R", group.transform, new Vector3(1.3f, 4.2f, -0.05f), new Vector3(0.9f, 0.6f, 0.12f), moss, true);
            Anchor(group.transform, ZoneExitSign.SignAnchorName, new Vector3(0f, 5.2f, -0.3f));
            var trigger = new GameObject(VargraveRuntime.MarshGateName + "_Trigger");
            trigger.layer = 2;
            trigger.transform.SetParent(group.transform, false);
            trigger.transform.localPosition = new Vector3(0f, 2f, -0.4f);
            var tbox = trigger.AddComponent<BoxCollider>();
            tbox.isTrigger = true;
            tbox.size = new Vector3(3.6f, 4f, 2.4f);
            var marshDoor = trigger.AddComponent<DoorTeleporter>();
            marshDoor.InitializeSceneTeleporter(VargraveZones.SwampScene, VargraveZones.SpawnMarshFromForest, "Swamp", "Enter " + VargraveZones.SwampName, 4.5f, true);
            var marshSpawn = new GameObject(VargraveZones.SpawnForestFromMarsh);
            marshSpawn.transform.SetParent(marsh, false);
            marshSpawn.transform.SetPositionAndRotation(MarshGatePos + Vector3.right * 4.5f + Vector3.up * 0.5f, Quaternion.LookRotation(Vector3.right, Vector3.up));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ElderwoodSetup] Whispering Woods: Elderwood_Entrance at " + ForestEntrance + ", Marsh_Gate at " + MarshGatePos);
        }

        #endregion

        #region Review shots

        public static void CaptureShots(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) ps.Simulate(8f, true, true);
            Vector3 oak = RangerStation + Quaternion.Euler(0f, RangerYaw, 0f) * new Vector3(0f, 0f, 13.5f);
            Vector3 flat = new Vector3(RampHead.x - RampFoot.x, 0f, RampHead.z - RampFoot.z).normalized;
            float rampYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;

            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            Ortho(folder, "00_top_all", new Vector3(2f, 0f, 0f), 36f);
            Ortho(folder, "01_top_wide", new Vector3(2f, 0f, 0f), 62f);
            RenderSettings.fog = fog;

            Shot(folder, "02_overview_from_south", new Vector3(2f, 0f, -2f), 42f, 0f, 62f, 50f);
            Shot(folder, "03_south_gate_arrival", SouthArrival + new Vector3(0f, 1.2f, 4f), 14f, 0f, 9f, 60f);
            Shot(folder, "04_south_gate_door", SouthGate + new Vector3(0f, 3f, 0f), 12f, 180f, 13f, 55f);
            Shot(folder, "05_main_path_game_cam", new Vector3(9f, 1f, -14f), 48f, 0f, 19f, 50f);
            Shot(folder, "06_trail_head", RangerStation + new Vector3(9f, 1.5f, 0f), 22f, -90f, 11f, 60f);
            Shot(folder, "07_trail_forks_game_cam", RangerStation + new Vector3(1f, 1f, 0f), 50f, -90f, 20f, 50f);
            Shot(folder, "08_trail_hero_view", RangerStation + new Vector3(-2f, 1.6f, 0f), 8f, -90f, 7f, 62f);
            Shot(folder, "09_elder_oak", oak + new Vector3(4f, 6.5f, 0f), -12f, -90f, 12f, 62f);
            Shot(folder, "10_elder_oak_cache", oak + new Vector3(5f, 3.5f, 0f), 4f, -90f, 8.5f, 62f);
            Shot(folder, "11_elder_oak_high", oak + new Vector3(0f, 8f, 0f), 34f, -65f, 34f, 55f);
            Shot(folder, "12_glade_from_south", GladeCentre + new Vector3(0f, 2.5f, 3f), 6f, 0f, 13.5f, 62f);
            Shot(folder, "13_glade_game_cam", GladeCentre, 48f, 0f, 22f, 50f);
            Shot(folder, "14_singing_stones", GladeCentre + new Vector3(0f, 2f, 0f), 10f, 35f, 11f, 60f);
            Shot(folder, "15_echo_stone", GladeCentre + new Vector3(0f, 1.7f, 0f), 12f, 0f, 5.5f, 55f);
            Shot(folder, "16_elven_vault", BardStation + new Vector3(0f, 3f, 10f), 9f, 0f, 11f, 55f);
            Shot(folder, "17_elven_vault_side", BardStation + new Vector3(0f, 2.5f, 10f), 24f, 38f, 15f, 55f);
            Shot(folder, "18_mine_path_foot", RampFoot + new Vector3(0f, 2.5f, 0f) + flat * 4f, 8f, rampYaw, 13f, 60f);
            Shot(folder, "19_mine_door", RampHead + flat * 4.5f + Vector3.up * 2.4f, 10f, rampYaw, 9f, 60f);
            Shot(folder, "20_mine_arrival_view", RampHead + Vector3.up * 2f - flat * 3f, 14f, rampYaw + 180f, 10f, 60f);
            Shot(folder, "21_mine_path_game_cam", (RampFoot + RampHead) * 0.5f, 46f, rampYaw - 30f, 24f, 50f);
            Shot(folder, "22_forest_floor_close", new Vector3(13f, 0.6f, -14f), 18f, 60f, 8f, 55f);
            Shot(folder, "23_edge_west", new Vector3(-22f, 2f, 8f), 12f, -90f, 16f, 60f);

            EditorSceneManager.OpenScene(ForestScenePath, OpenSceneMode.Single);
            fog = RenderSettings.fog;
            RenderSettings.fog = false;
            Ortho(folder, "30_forest_entrance_top", ForestEntrance + new Vector3(-6f, 0f, -3f), 16f);
            Ortho(folder, "31_forest_marsh_gate_top", MarshGatePos + new Vector3(6f, 0f, 0f), 12f);
            RenderSettings.fog = fog;
            Shot(folder, "32_forest_entrance", ForestEntrance + new Vector3(0f, 3f, 0f), 12f, 0f, 15f, 55f);
            Shot(folder, "33_forest_entrance_from_road", new Vector3(12f, 2f, 45f), 14f, 70f, 16f, 55f);
            Shot(folder, "34_forest_entrance_game_cam", ForestArrival, 48f, 0f, 20f, 50f);
            Shot(folder, "35_forest_marsh_gate", MarshGatePos + new Vector3(0f, 2.2f, 0f), 12f, -90f, 11f, 55f);
            Debug.Log("[ElderwoodSetup] Shots written to " + folder);
        }

        private static void Shot(string folder, string name, Vector3 look, float pitch, float yaw, float distance, float fov)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 500f;
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(look - rot * Vector3.forward * distance, rot);
            Render(cam, folder, name, 1600, 900);
            Object.DestroyImmediate(go);
        }

        private static void Ortho(string folder, string name, Vector3 centre, float halfSize)
        {
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            cam.orthographicSize = halfSize;
            cam.aspect = 1f;
            cam.farClipPlane = 400f;
            go.transform.SetPositionAndRotation(centre + Vector3.up * 80f, Quaternion.Euler(90f, 0f, 0f));
            Render(cam, folder, name, 1600, 1600);
            Object.DestroyImmediate(go);
        }

        private static void Render(Camera cam, string folder, string name, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        #endregion

        private static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == ScenePath)) return;
            list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
