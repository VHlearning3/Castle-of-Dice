using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// One-off setup of Ironridge Mine (map expansion, Vili 2026-12-03): the mountain yard beyond Elderwood where
    /// Grisa's quest "The Collapsed Shaft" lives. Batch only, not in any menu:
    /// <c>-executeMethod CastleOfTheD20.Editor.IronridgeMineSetup.BatchSetup</c> (add <c>-forceMineRebuild</c> to
    /// rebuild an existing scene) and <c>...IronridgeMineSetup.BatchShots</c>.
    /// <list type="bullet">
    /// <item>Imports the Blender props (BlenderSources/MapExpansion/IronridgeMine_build.py →
    /// Assets/Models/MapExpansion/IronridgeMine) onto CastleOfDice/Village Triplanar materials.</item>
    /// <item>Generates the terrain (a flat-shaded height field: the yard, cliffs on three sides, the drop to the
    /// forest in the south, the path down and the tunnel notch) and the tunnel's rock roof as mesh assets.</item>
    /// <item>Creates <c>Zone_14_IronridgeMine</c> from the Great Hall's framework (camera, managers, hero): the
    /// collapsed shaft with <c>Station_Barbarian</c> (anchors as in UNIQUE_QUESTS_DESIGN.md, wired by
    /// <see cref="UniqueQuestsWiring"/>), the boarded west drift, rails and ore carts, the closed lift, the
    /// abandoned camp, the door down to Elderwood and its arrival point.</item>
    /// </list>
    /// </summary>
    public static class IronridgeMineSetup
    {
        public const string ScenePath = "Assets/Scenes/Zone_14_IronridgeMine.unity";
        public const string ModelFolder = "Assets/Models/MapExpansion/IronridgeMine";
        public const string MaterialFolder = "Assets/Materials/MapExpansion/IronridgeMine";
        public const string FrameworkScenePath = "Assets/Scenes/Zone_5_CastleHall.unity";
        public const string ForceFlag = "-forceMineRebuild";
        public const string ShotFolder = @"D:\Unity\_shots\2026-12-03_map-expansion\IronridgeMine";
        private const string DetailDir = "Assets/Materials/VillageStyle/Textures/VS_Detail_";
        private const string ShaderName = "CastleOfDice/Village Triplanar";

        private static readonly string[] FrameworkRoots = { "Main Camera", "EventSystem", "Managers", "PlayerHero" };

        public const string DoorName = "Door_Mine_To_Elderwood";
        public const string SpawnName = "Spawn_Mine_From_Elderwood";
        public const string ElderwoodSpawnName = "Spawn_Elderwood_From_Mine";
        public const string StationName = "Station_Barbarian";
        public const string TerrainRoot = "Mine_Terrain";
        public const string PropsRoot = "Mine_Props";
        public const string LightsRoot = "Mine_Lights";
        public const string BordersRoot = "Mine_Borders";
        public const string RoofName = "Tunnel_Roof";

        // The path down to Elderwood leaves the yard's south rim here
        public const float PathX = -7f;
        public static readonly Vector3 ArrivalPoint = new Vector3(PathX, 0.1f, -13.5f);
        public const float ArrivalYaw = 15f;
        public const float DoorZ = -20f;
        /// <summary>The station's origin (its local frame is the world's: the mine mouth at z = +10 faces south).</summary>
        public static readonly Vector3 StationPosition = Vector3.zero;
        public static readonly Vector3 ChestSpotLocal = new Vector3(0f, 0f, 15.7f);
        public static readonly Vector3 LiftPosition = new Vector3(12.5f, 0f, 1.5f);
        public static readonly Vector3 WestDriftPosition = new Vector3(-17.5f, 0f, 1f);
        public static readonly Vector3 CampCentre = new Vector3(10f, 0f, -9f);

        private static readonly Color FogColor = new Color(0.66f, 0.74f, 0.82f);
        private static System.Random rng;

        private static bool HasArg(string flag) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), flag) >= 0;

        public static void BatchSetup()
        {
            bool ok = true;
            try { SetupAll(HasArg(ForceFlag)); }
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

        /// <summary>Setup, then shots, in one Unity run.</summary>
        public static void BatchSetupAndShots()
        {
            bool ok = true;
            try { SetupAll(HasArg(ForceFlag)); CaptureShots(ShotFolder); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void SetupAll(bool force)
        {
            AssetDatabase.Refresh();
            EnsureFolder(ModelFolder);
            EnsureFolder(MaterialFolder);
            SetupMaterials();
            ImportModels();
            if (force || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) BuildScene();
            else Debug.Log("[IronridgeMineSetup] The mine scene exists; left as it is (use " + ForceFlag + " to rebuild).");
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[IronridgeMineSetup] Done.");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        #region Materials and models

        private static Dictionary<string, Material> mats;

        private static Material M(string name) => mats[name];

        private static void SetupMaterials()
        {
            mats = new Dictionary<string, Material>();
            void Add(string n, string detail, Color c, float tile, float contrast = 1f, float smooth = 0.06f, float glow = 0f, bool grain = false)
                => mats[n] = Mat(n, detail, c, tile, contrast, smooth, glow, grain);

            // Terrain
            Add("IR_Cliff", "Plaster", new Color(0.36f, 0.37f, 0.41f), 2.4f, 1.0f);
            Add("IR_Gravel", "Ground", new Color(0.50f, 0.48f, 0.45f), 2.2f, 1.15f);
            Add("IR_Dirt", "Ground", new Color(0.50f, 0.40f, 0.29f), 2.2f, 1.1f);
            Add("IR_TunnelFloor", "Ground", new Color(0.33f, 0.28f, 0.23f), 1.6f, 1.3f);
            Add("IR_Snow", "Plaster", new Color(0.80f, 0.85f, 0.92f), 3f, 0.5f);
            Add("IR_Moss", "Ground", new Color(0.27f, 0.35f, 0.23f), 2.6f, 1.1f);
            Add("IR_Boulder", "Plaster", new Color(0.50f, 0.47f, 0.43f), 1.4f, 1.4f);
            // Blender props (names as in IronridgeMine_build.py)
            Add("IR_Timber", "Wood", new Color(0.50f, 0.35f, 0.21f), 0.7f, 1f, 0.06f, 0f, true);
            Add("IR_TimberDark", "Wood", new Color(0.32f, 0.23f, 0.15f), 0.7f, 1f, 0.06f, 0f, true);
            Add("IR_Plank", "Wood", new Color(0.60f, 0.45f, 0.28f), 0.6f, 1f, 0.06f, 0f, true);
            Add("IR_PlankGrey", "Wood", new Color(0.50f, 0.46f, 0.40f), 0.6f, 1.1f, 0.06f, 0f, true);
            Add("IR_Iron", "Iron", new Color(0.23f, 0.23f, 0.26f), 0.4f, 1f, 0.35f);
            Add("IR_Rust", "Iron", new Color(0.48f, 0.27f, 0.16f), 0.4f, 1.2f, 0.15f);
            Add("IR_Rock", "Plaster", new Color(0.38f, 0.39f, 0.42f), 1.6f, 1.0f);
            Add("IR_Ore", "Plaster", new Color(0.62f, 0.36f, 0.21f), 0.8f, 1.3f, 0.2f);
            Add("IR_Canvas", "Plaster", new Color(0.74f, 0.67f, 0.52f), 0.9f, 0.8f);
            Add("IR_CanvasDark", "Plaster", new Color(0.54f, 0.47f, 0.36f), 0.9f, 0.8f);
            Add("IR_Rope", "Wood", new Color(0.62f, 0.52f, 0.33f), 0.3f, 1.2f, 0.05f, 0f, true);
            Add("IR_LampGlow", "Plaster", new Color(1f, 0.74f, 0.38f), 1f, 0.5f, 0.1f, 2.4f);
            Add("IR_Void", "Plaster", new Color(0.03f, 0.03f, 0.035f), 1f, 0.3f);
            Add("IR_Ash", "Ground", new Color(0.55f, 0.54f, 0.52f), 0.8f, 1f);
            Add("IR_Charcoal", "Wood", new Color(0.11f, 0.10f, 0.10f), 0.5f, 1.2f);
            Add("IR_Blanket", "Plaster", new Color(0.52f, 0.20f, 0.16f), 0.5f, 0.8f);
        }

        private static Material Mat(string name, string detail, Color c, float tile, float contrast, float smooth, float glow, bool grain)
        {
            string path = MaterialFolder + "/" + name + ".mat";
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
            mat.SetFloat("_RandomOffset", 1f);
            mat.SetColor("_TopColor", Color.white);
            mat.SetFloat("_GradientFromUV", 0f);
            mat.SetVector("_ScrollSpeed", Vector4.zero);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ImportModels()
        {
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
                importer.isReadable = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (var pair in mats)
                {
                    if (pair.Value != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
                }
                importer.SaveAndReimport();
            }
        }

        private static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + name + ".fbx");

        #endregion

        #region Height field

        private const int X0 = -36, X1 = 36, Z0 = -44, Z1 = 36;

        private static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// <summary>Foot of the north cliff (straight behind the station, wavy further out).</summary>
        public static float NorthLine(float x)
        {
            float ax = Mathf.Abs(x);
            return 9.5f + 1.3f * Mathf.Sin((ax - 6.5f) * 0.45f) * Mathf.Clamp01((ax - 6.5f) / 2f);
        }

        public static float WestLine(float z) => -19f + 1.2f * Mathf.Sin(z * 0.3f + 1f);
        public static float EastLine(float z) => 19f + 1.2f * Mathf.Sin(z * 0.27f + 2.5f);
        public static float SouthLine(float x) => -16f + Mathf.Sin(x * 0.25f);

        private static float Cliff(float d, float top, float rise, float slope)
        {
            if (d <= 0f) return 0f;
            return top * Smooth(0f, rise, d) + Mathf.Max(0f, d - rise) * slope;
        }

        /// <summary>Height of the cliffs and ridges above the yard's level (0 inside the yard).</summary>
        public static float Hill(float x, float z)
        {
            float n = Cliff(z - NorthLine(x), 8f, 1.2f, 0.85f);
            float w = Cliff(WestLine(z) - x, 6.5f, 1.4f, 0.6f);
            float e = Cliff(x - EastLine(z), 6.5f, 1.4f, 0.6f);
            float h = Mathf.Max(n, Mathf.Max(w, e));
            if (h <= 0.01f) return 0f;
            float rough = (Mathf.PerlinNoise(x * 0.13f + 31.7f, z * 0.13f + 12.3f) - 0.5f) * 2f;
            h += rough * Mathf.Min(h * 0.3f, 2.2f);
            // Rock ledges: part of the height runs in steps
            const float step = 2.4f;
            float t = h / step;
            float f = Mathf.Floor(t);
            float fr = Smooth(0.25f, 0.75f, t - f);
            return Mathf.Lerp(h, (f + fr) * step, 0.55f);
        }

        /// <summary>The south side: a rock lip along the rim, then the mountainside falling away to the forest.</summary>
        public static float South(float x, float z)
        {
            float ds = SouthLine(x) - z;
            if (ds <= 0f) return 0f;
            if (ds < 2f) return 2f * Smooth(0f, 1.5f, ds);
            float rough = (Mathf.PerlinNoise(x * 0.11f + 5.1f, z * 0.11f + 77.7f) - 0.5f) * 2f;
            return 2f - (ds - 2f) * 1.15f + rough * Mathf.Min((ds - 2f) * 0.3f, 2.5f);
        }

        /// <summary>Height of the path down to Elderwood at <paramref name="z"/>.</summary>
        public static float PathHeight(float z) => z >= -15.5f ? 0f : -0.42f * (-15.5f - z);

        /// <summary>Ground height. <paramref name="notch"/> false gives the mountain as if no tunnel was cut.</summary>
        public static float Height(float x, float z, bool notch = true)
        {
            float h = South(x, z) + Hill(x, z);
            float pd = Mathf.Abs(x - PathX);
            if (z < -14f && pd < 3.8f)
            {
                float carved = Mathf.Lerp(PathHeight(z), h, Smooth(2.2f, 3.8f, pd));
                h = Mathf.Lerp(h, carved, Smooth(-14f, -15f, z));
            }
            float ax = Mathf.Abs(x);
            if (notch && z > 8.5f && ax < 4f)
            {
                float nf = (1f - Smooth(3f, 4f, ax)) * (1f - Smooth(17f, 18f, z));
                h = Mathf.Lerp(h, 0f, nf);
            }
            return h;
        }

        private static float Hash(int i, int j, int k)
        {
            unchecked
            {
                uint n = (uint)(i * 374761393 + j * 668265263 + k * 1274126177);
                n = (n ^ (n >> 13)) * 1274126177u;
                n ^= n >> 16;
                return (n & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Grid vertex (i, j): rock faces get their corners nudged sideways so the facets look hewn, not woven.</summary>
        private static Vector3 GridVertex(int i, int j, bool notch = true)
        {
            float x = i, z = j;
            bool nearTunnel = Mathf.Abs(x) < 5.5f && z > 7.5f && z < 19.5f;
            bool nearPath = Mathf.Abs(x - PathX) < 5f && z < -13f;
            bool rock = Hill(x, z) > 2.5f || SouthLine(x) - z > 3f;
            bool edge = i == X0 || i == X1 || j == Z0 || j == Z1;
            if (rock && !nearTunnel && !nearPath && !edge)
            {
                x += (Hash(i, j, 1) - 0.5f) * 0.6f;
                z += (Hash(i, j, 2) - 0.5f) * 0.6f;
            }
            return new Vector3(x, Height(x, z, notch), z);
        }

        private enum Ground { Cliff, Gravel, Dirt, Snow, Moss, TunnelFloor }

        private static readonly Vector2[] TrodPath =
        {
            new Vector2(PathX, -30f), new Vector2(PathX, -13f), new Vector2(-3.5f, -7f), new Vector2(0f, -1f), new Vector2(0f, 6.5f)
        };

        private static float DistanceToPath(float x, float z)
        {
            float best = float.MaxValue;
            Vector2 p = new Vector2(x, z);
            for (int i = 0; i < TrodPath.Length - 1; i++)
            {
                Vector2 a = TrodPath[i], b = TrodPath[i + 1];
                float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + (b - a) * t));
            }
            return best;
        }

        private static Ground Classify(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            Vector3 m = (a + b + c) / 3f;
            float ds = SouthLine(m.x) - m.z;
            bool onPath = Mathf.Abs(m.x - PathX) < 2.6f && m.z < -14f;
            if (Mathf.Abs(m.x) < 3.2f && m.z > 9.6f && m.y < 0.4f) return Ground.TunnelFloor;
            if (n.y > 0.8f)
            {
                if (m.y > 15f) return Ground.Snow;
                bool yard = Hill(m.x, m.z) < 0.3f && ds < 0.3f;
                if (yard || onPath)
                {
                    float wobble = (Mathf.PerlinNoise(m.x * 0.4f + 9f, m.z * 0.4f + 3f) - 0.5f) * 1.2f;
                    bool trodden = DistanceToPath(m.x, m.z) < 1.5f + wobble
                        || Vector2.Distance(new Vector2(m.x, m.z), new Vector2(CampCentre.x, CampCentre.z)) < 3.2f + wobble;
                    return trodden ? Ground.Dirt : Ground.Gravel;
                }
                if (ds > 2.5f) return Ground.Moss;
                return Ground.Cliff;
            }
            if (n.y > 0.5f && ds > 2.5f && Hill(m.x, m.z) < 1.5f && !onPath) return Ground.Moss;
            if (n.y > 0.62f && m.y > 18f) return Ground.Snow;
            return Ground.Cliff;
        }

        private static Mesh SaveMesh(string name, List<Vector3> verts, List<int>[] subs)
        {
            string path = ModelFolder + "/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = mesh == null;
            if (fresh) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void AddTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            int n = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            tris.Add(n); tris.Add(n + 1); tris.Add(n + 2);
        }

        private static Mesh BuildTerrainMesh()
        {
            var verts = new List<Vector3>();
            var subs = new List<int>[6];
            for (int s = 0; s < subs.Length; s++) subs[s] = new List<int>();
            for (int j = Z0; j < Z1; j++)
            {
                for (int i = X0; i < X1; i++)
                {
                    Vector3 p00 = GridVertex(i, j), p10 = GridVertex(i + 1, j), p01 = GridVertex(i, j + 1), p11 = GridVertex(i + 1, j + 1);
                    if (((i + j) & 1) == 0)
                    {
                        AddTri(verts, subs[(int)Classify(p00, p01, p11)], p00, p01, p11);
                        AddTri(verts, subs[(int)Classify(p00, p11, p10)], p00, p11, p10);
                    }
                    else
                    {
                        AddTri(verts, subs[(int)Classify(p00, p01, p10)], p00, p01, p10);
                        AddTri(verts, subs[(int)Classify(p10, p01, p11)], p10, p01, p11);
                    }
                }
            }
            return SaveMesh("IronridgeTerrain", verts, subs);
        }

        private const float RoofUnderside = 4.15f, RoofMinTop = 4.4f;

        /// <summary>The rock over the tunnel: the mountain's own surface above, flat below (the camera cuts it away).</summary>
        private static Mesh BuildRoofMesh()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 Top(int i, int j)
            {
                Vector3 p = GridVertex(i, j, false);
                p.y = Mathf.Max(p.y, RoofMinTop);
                return p;
            }
            Vector3 Under(int i, int j) => new Vector3(i, RoofUnderside, j);
            for (int j = 10; j < 18; j++)
            {
                for (int i = -4; i < 4; i++)
                {
                    Vector3 p00 = Top(i, j), p10 = Top(i + 1, j), p01 = Top(i, j + 1), p11 = Top(i + 1, j + 1);
                    if (((i + j) & 1) == 0) { AddTri(verts, tris, p00, p01, p11); AddTri(verts, tris, p00, p11, p10); }
                    else { AddTri(verts, tris, p00, p01, p10); AddTri(verts, tris, p10, p01, p11); }
                    Vector3 u00 = Under(i, j), u10 = Under(i + 1, j), u01 = Under(i, j + 1), u11 = Under(i + 1, j + 1);
                    AddTri(verts, tris, u00, u11, u01);
                    AddTri(verts, tris, u00, u10, u11);
                    if (j == 10)
                    {
                        AddTri(verts, tris, u00, p00, p10);
                        AddTri(verts, tris, u00, p10, u10);
                    }
                }
            }
            return SaveMesh("IronridgeTunnelRoof", verts, new[] { tris });
        }

        #endregion

        #region Scene

        private static Scene OpenFrameworkScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                AssetDatabase.CopyAsset(FrameworkScenePath, ScenePath);
                AssetDatabase.Refresh();
            }
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(FrameworkRoots, root.name) < 0) Object.DestroyImmediate(root);
            }
            return scene;
        }

        private static void BuildScene()
        {
            rng = new System.Random(20261203);
            Scene scene = OpenFrameworkScene();
            Transform terrain = Root(scene, TerrainRoot);
            Transform props = Root(scene, PropsRoot);
            Transform lights = Root(scene, LightsRoot);
            Transform borders = Root(scene, BordersRoot);

            BuildTerrain(scene, terrain);
            Physics.SyncTransforms();
            BuildLighting(scene, lights);
            BuildShaftDressing(props);
            BuildWestDrift(props);
            BuildRails(props);
            BuildLift(props);
            BuildCamp(props);
            BuildYardClutter(props);
            BuildRocksAndTrees(props);
            BuildBorders(borders);
            BuildDoorAndSpawn(scene, props, lights);
            BuildStation(scene);

            Lightmapping.lightingDataAsset = null;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[IronridgeMineSetup] Built " + ScenePath);
        }

        private static Transform Root(Scene scene, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void BuildTerrain(Scene scene, Transform root)
        {
            Mesh mesh = BuildTerrainMesh();
            var go = new GameObject("Terrain");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                M("IR_Cliff"), M("IR_Gravel"), M("IR_Dirt"), M("IR_Snow"), M("IR_Moss"), M("IR_TunnelFloor")
            };
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            Mesh roofMesh = BuildRoofMesh();
            var roof = new GameObject(RoofName);
            roof.transform.SetParent(root, false);
            roof.AddComponent<MeshFilter>().sharedMesh = roofMesh;
            roof.AddComponent<MeshRenderer>().sharedMaterial = M("IR_Cliff");
            roof.AddComponent<MeshCollider>().sharedMesh = roofMesh;

            // The forest far below, past the end of the mesh (no collider)
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Outer_Ground";
            Object.DestroyImmediate(plane.GetComponent<Collider>());
            plane.transform.SetParent(root, false);
            plane.transform.position = new Vector3(0f, -32f, -150f);
            plane.transform.localScale = new Vector3(60f, 1f, 30f);
            plane.GetComponent<Renderer>().sharedMaterial = M("IR_Moss");
            plane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            plane.layer = 2;

            var floor = new GameObject("Safety_Floor");
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0f, -34f, -4f);
            floor.AddComponent<BoxCollider>().size = new Vector3(110f, 1f, 110f);
        }

        private static void BuildLighting(Scene scene, Transform lights)
        {
            var go = new GameObject("Sun");
            go.transform.SetParent(lights, false);
            go.transform.rotation = Quaternion.Euler(47f, 28f, 0f);
            Light sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.90f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;

            RenderSettings.sun = sun;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.65f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.46f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.22f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 220f;

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name != "Main Camera") continue;
                Camera cam = r.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = FogColor;
                    cam.farClipPlane = Mathf.Max(cam.farClipPlane, 400f);
                }
                r.transform.position = ArrivalPoint + new Vector3(0f, 14f, -14f);
                r.transform.LookAt(ArrivalPoint + Vector3.up);
            }

            // Warm lamps against the cool daylight: the portal's lanterns and one deep in the shaft
            Point(lights, "Portal_Lamp_L", new Vector3(-2.5f, 2.6f, 8.2f), new Color(1f, 0.70f, 0.40f), 8f, 1.6f, true);
            Point(lights, "Portal_Lamp_R", new Vector3(2.5f, 2.6f, 8.2f), new Color(1f, 0.70f, 0.40f), 8f, 1.6f, true);
            Point(lights, "Shaft_Lamp", new Vector3(0f, 2.9f, 13.6f), new Color(1f, 0.66f, 0.36f), 9f, 2.2f, true);
        }

        private static Light Point(Transform parent, string name, Vector3 pos, Color color, float range, float intensity, bool flicker)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            if (flicker) go.AddComponent<LightFlicker>().Amount = 0.08f;
            return l;
        }

        #endregion

        #region Placing helpers

        private enum Col { None, Box, Decor }

        /// <summary>Set while placing things that stand at the cliff's foot: they sit at this height, not up on the rock face.</summary>
        private static float groundOverride = float.NaN;

        private static Vector3 OnGround(float x, float z, float lift = 0f)
            => new Vector3(x, (float.IsNaN(groundOverride) ? Height(x, z) : groundOverride) + lift, z);

        /// <summary>One of the mine's own Blender props, standing on the ground at (x, z). Their fronts face +Z at yaw 0.</summary>
        private static GameObject Prop(string model, Transform parent, float x, float z, float yaw, Col col = Col.Box, float scale = 1f, float lift = 0f, float shrink = 0.9f)
        {
            GameObject source = Model(model);
            if (source == null)
            {
                Debug.LogWarning("[IronridgeMineSetup] Missing model " + model);
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.name = model;
            go.transform.SetParent(parent, false);
            go.transform.position = OnGround(x, z, lift);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (col == Col.Box) AddBoundsBox(go, shrink);
            else if (col == Col.Decor) SetLayer(go, 2);
            return go;
        }

        private static string PF(string n) => "Assets/PREFABS/" + n + ".prefab";

        /// <summary>A LowPolyVillageAll prefab on the ground at (x, z); its own (unreadable) colliders are replaced by a box.</summary>
        private static GameObject Pack(string name, Transform parent, float x, float z, float yaw, float scale = 1f, Col col = Col.Box, Material mat = null, float lift = 0f, float shrink = 0.8f)
        {
            GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(PF(name));
            if (pf == null)
            {
                Debug.LogWarning("[IronridgeMineSetup] Missing prefab " + name);
                return null;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.position = OnGround(x, z, lift * scale);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * pf.transform.localRotation;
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
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                if (child != null && child != go.transform && child.name.StartsWith("UCX_")) child.gameObject.SetActive(false);
            }
            if (col == Col.Box) AddBoundsBox(go, shrink);
            else if (col == Col.Decor) SetLayer(go, 2);
            return go;
        }

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        private static void AddBoundsBox(GameObject go, float shrink)
        {
            Transform t = go.transform;
            bool has = false;
            Bounds local = new Bounds();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(false))
            {
                Bounds b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 p = t.InverseTransformPoint(corner);
                    if (!has) { local = new Bounds(p, Vector3.zero); has = true; }
                    else local.Encapsulate(p);
                }
            }
            if (!has) return;
            var box = go.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = new Vector3(local.size.x * shrink, local.size.y, local.size.z * shrink);
        }

        private static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>An invisible solid box.</summary>
        private static GameObject Blocker(Transform parent, string name, Vector3 localPos, Vector3 size, int layer = 0)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private static float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        #endregion

        #region The yard

        /// <summary>Inside the collapsed shaft: support sets, the fall of rock that ends it, broken timbers.</summary>
        private static void BuildShaftDressing(Transform props)
        {
            Transform g = Group("Collapsed_Shaft", props);
            Prop("Mine_Timber_Set", g, 0f, 12.4f, 180f, Col.None);
            Prop("Mine_Timber_Set", g, 0f, 14.9f, 176f, Col.None);
            // The fall that closed the shaft for good, just past the chest
            Pack("Rock_4", g, 0.3f, 17.3f, 40f, 0.55f, Col.Box, M("IR_Rock"));
            Pack("Rock_1", g, -1.8f, 16.9f, 200f, 0.5f, Col.Box, M("IR_Rock"));
            Pack("Rock_3", g, 1.9f, 17.0f, 120f, 0.32f, Col.Box, M("IR_Rock"));
            Cube("Broken_Beam_A", g, new Vector3(-0.9f, 1.3f, 16.3f), new Vector3(0.36f, 0.36f, 3.6f), M("IR_TimberDark"), false, new Vector3(-38f, 25f, 12f));
            Cube("Broken_Beam_B", g, new Vector3(1.2f, 0.9f, 16.2f), new Vector3(0.32f, 0.32f, 2.8f), M("IR_Timber"), false, new Vector3(-24f, -40f, -8f));
            Cube("Broken_Plank", g, new Vector3(0.2f, 0.12f, 15.9f), new Vector3(0.3f, 0.06f, 2.2f), M("IR_PlankGrey"), false, new Vector3(0f, 70f, 4f));
            Pack("Barrel", g, -2.1f, 13.6f, 20f, 0.75f, Col.Box);
            Pack("Box_2", g, 2.1f, 11.6f, 12f, 0.6f, Col.Box, null, 0.14f);
            Prop("Pickaxe", g, 1.7f, 14.0f, 50f, Col.Decor);
        }

        /// <summary>The older west drift: a second timbered mouth in the west cliff, boarded shut.</summary>
        private static void BuildWestDrift(Transform props)
        {
            Transform g = Group("West_Drift", props);
            Vector3 p = WestDriftPosition;
            GameObject portal = Prop("Mine_Portal_Old", g, p.x, p.z, 90f, Col.None);
            Prop("Mine_Boards", g, p.x + 0.75f, p.z, 90f, Col.None);
            if (portal != null)
            {
                Cube("Drift_Dark", portal.transform, new Vector3(0f, 1.9f, -0.1f), new Vector3(5f, 3.8f, 0.1f), M("IR_Void"), false);
                Blocker(portal.transform, "Drift_Solid", new Vector3(0f, 2.2f, -0.1f), new Vector3(6.4f, 4.4f, 2.2f));
            }
            Pack("Rock_3", g, p.x - 0.6f, p.z + 4.6f, 30f, 0.5f, Col.Box, M("IR_Rock"));
            Pack("Rock_4", g, p.x - 0.4f, p.z - 4.4f, 250f, 0.55f, Col.Box, M("IR_Rock"));
            Pack("Barrel", g, p.x + 1.4f, p.z - 3.3f, 0f, 0.8f, Col.Box);
            Pack("Barrel", g, p.x + 2.3f, p.z - 3.9f, 55f, 0.8f, Col.Box);
            Pack("Box_3", g, p.x + 1.5f, p.z + 3.6f, 15f, 0.75f, Col.Box);
        }

        private static void BuildRails(Transform props)
        {
            Transform g = Group("Rails", props);
            // Main line out of the collapsed shaft (the boulders lie on it), ending at a buffer in the yard
            for (float z = 13f; z >= -3f; z -= 4f) Prop("Rail_Straight", g, 0f, z, 0f, Col.Decor);
            Prop("Rail_Buffer", g, 0f, -6f, 0f, Col.Decor);
            Blocker(g, "Buffer_Solid", new Vector3(0f, 0.6f, -6.8f), new Vector3(2.2f, 1.2f, 0.5f));
            Prop("Ore_Cart", g, 0f, -2.6f, 4f, Col.Box, 1f, 0f, 0.95f);
            // Branch from the west drift, with a loaded cart left where it stopped
            for (float x = -15f; x <= -7f; x += 4f) Prop("Rail_Straight", g, x, WestDriftPosition.z, 90f, Col.Decor);
            Prop("Rail_Buffer", g, -4f, WestDriftPosition.z, 270f, Col.Decor);
            Blocker(g, "Buffer_Solid_W", new Vector3(-3.2f, 0.6f, WestDriftPosition.z), new Vector3(0.5f, 1.2f, 2.2f));
            Prop("Ore_Cart", g, -11.6f, WestDriftPosition.z, 91f, Col.Box, 1f, 0f, 0.95f);
            Prop("Ore_Heap", g, -6.2f, -2.2f, 30f, Col.Box, 1f, 0f, 0.7f);
            Prop("Ore_Heap", g, -8.8f, -2.6f, 200f, Col.Box, 0.7f, 0f, 0.7f);
            // The pack's little trolley, tipped off the rails long ago
            GameObject trolley = Pack("Trolley", g, -9.2f, 4.2f, 18f, 1f, Col.Box, null, 0.35f);
            if (trolley != null) trolley.transform.rotation = Quaternion.Euler(0f, 18f, 24f) * trolley.transform.rotation;
            Pack("Trolley_wheel", g, -7.6f, 4.9f, 70f, 1f, Col.Decor, null, 0.05f);
        }

        /// <summary>The lift: closed for now (an Act 2 hook), scenery only.</summary>
        private static void BuildLift(Transform props)
        {
            Transform g = Group("Lift", props);
            Vector3 p = LiftPosition;
            GameObject frame = Prop("Lift_Headframe", g, p.x, p.z, 180f, Col.None);
            if (frame != null)
            {
                // Solid: the fenced shaft, the two back stays and the winch (model space: front -Z, winch at +Z after the turn)
                Blocker(g, "Lift_Shaft_Solid", p + new Vector3(0f, 1.5f, 0f), new Vector3(4.6f, 3f, 4.6f));
                Blocker(g, "Lift_Winch_Solid", p + new Vector3(0f, 0.9f, 6.2f), new Vector3(3.4f, 1.8f, 2f));
                Blocker(g, "Lift_Stay_Solid", p + new Vector3(0f, 0.9f, 4.4f), new Vector3(4.2f, 1.8f, 1.2f));
            }
            Pack("Barrel", g, p.x - 3.2f, p.z + 5.6f, 0f, 0.8f, Col.Box);
            Pack("Box_1", g, p.x + 3.1f, p.z - 0.4f, 25f, 0.7f, Col.Box, null, 0.14f);
            Pack("Rock_4", g, p.x + 4.4f, p.z + 5.5f, 80f, 0.45f, Col.Box, M("IR_Rock"));
        }

        private static float YawToward(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

        private static void BuildCamp(Transform props)
        {
            Transform g = Group("Miners_Camp", props);
            Vector3 c = CampCentre;
            Prop("Fire_Pit", g, c.x, c.z, 20f, Col.Box, 1f, 0f, 0.8f);
            Vector3 tentA = new Vector3(c.x + 4.8f, 0f, c.z + 2.6f);
            Prop("Miners_Tent", g, tentA.x, tentA.z, YawToward(tentA, c), Col.Box, 1f, 0f, 0.85f);
            Vector3 tentB = new Vector3(c.x + 4.6f, 0f, c.z - 3.4f);
            Prop("Miners_Tent_Fallen", g, tentB.x, tentB.z, YawToward(tentB, c) + 12f, Col.Box, 1f, 0f, 0.8f);
            Prop("Lean_To", g, c.x - 2.4f, c.z - 4.4f, 8f, Col.Box, 1f, 0f, 0.9f);
            Prop("Tool_Rack", g, c.x - 4.6f, c.z + 1.2f, 100f, Col.Box);
            Prop("Pickaxe", g, c.x - 1.9f, c.z + 2.3f, 140f, Col.Decor);
            // Seats round the cold fire, stores under and beside the lean-to
            Pack("Log", g, c.x - 0.3f, c.z + 2.4f, 95f, 0.9f, Col.Box);
            Pack("Log_1", g, c.x - 2.3f, c.z - 0.3f, 10f, 0.9f, Col.Box);
            Pack("Stump", g, c.x + 1.9f, c.z - 1.6f, 0f, 0.8f, Col.Box);
            Pack("Barrel", g, c.x + 0.4f, c.z - 4.6f, 30f, 0.8f, Col.Box);
            Pack("Box_1", g, c.x + 1.5f, c.z - 4.9f, -12f, 0.7f, Col.Box, null, 0.14f);
            Pack("Village/Village_Sack", g, c.x + 0.9f, c.z - 3.7f, 40f, 1f, Col.Decor);
            Pack("Village/Village_Woodpile", g, c.x - 5.6f, c.z - 3.6f, 80f, 0.9f, Col.Box);
            Pack("Village/Village_Axe", g, c.x + 2.2f, c.z - 1.2f, 30f, 1f, Col.Decor);
        }

        private static void BuildYardClutter(Transform props)
        {
            Transform g = Group("Yard", props);
            // Pit props and stores by the west wall
            Pack("Log_2", g, -14.5f, 7.2f, 5f, 1f, Col.Box);
            Pack("Log_3", g, -14.2f, 8.3f, 12f, 1f, Col.Box);
            Pack("Log_2", g, -14.4f, 7.7f, 8f, 1f, Col.Decor, null, 0.55f);
            Pack("Village/Village_Cart", g, -13.5f, -8f, 120f, 1f, Col.Box);
            Pack("Village/Village_Woodpile", g, -16f, -11.5f, 20f, 0.9f, Col.Box);
            Pack("Box_2", g, -11.4f, -9.6f, 40f, 0.7f, Col.Box, null, 0.14f);
            Pack("Barrel", g, -15.5f, -4.8f, 0f, 0.8f, Col.Box);
            // Either side of the collapsed shaft (clear of where the boulders roll)
            Pack("Box_1", g, -7.6f, 8.4f, 30f, 0.7f, Col.Box, null, 0.14f);
            Pack("Barrel", g, -8.8f, 8.1f, 10f, 0.8f, Col.Box);
            Pack("Box_2", g, 7.8f, 8.3f, -20f, 0.7f, Col.Box, null, 0.14f);
            Prop("Tool_Rack", g, 8.2f, 6.0f, 250f, Col.Box);
            Prop("Pickaxe", g, 3.6f, 2.6f, 310f, Col.Decor);
            // A little green in the stone
            (float x, float z)[] tufts =
            {
                (-15.5f, 5f), (-12f, -13f), (15.8f, -3f), (5f, -13.6f), (-3f, -14f), (15.5f, 6.8f), (-10.5f, 8.2f), (9.5f, 8.4f), (-16f, -8f), (3f, -9f)
            };
            for (int i = 0; i < tufts.Length; i++)
            {
                Pack("Grass_" + (1 + i % 3), g, tufts[i].x, tufts[i].z, rng.Next(360), 0.8f, Col.Decor);
            }
            Pack("Bush_2_snowy", g, -16f, 8.2f, 30f, 0.8f, Col.Decor);
            Pack("Bush_2_snowy", g, 16.6f, -12.6f, 120f, 0.75f, Col.Decor);
            Pack("Bush_2", g, 16f, 7.9f, 200f, 0.7f, Col.Decor);
        }

        private static void BuildRocksAndTrees(Transform props)
        {
            Transform rocks = Group("Rocks", props);
            Material rock = M("IR_Rock");
            string[] kinds = { "Rock_1", "Rock_2", "Rock_3", "Rock_4" };
            // Scree at the foot of the three cliffs (standing on the yard's level, half in the rock face)
            groundOverride = -0.15f;
            for (float x = -17f; x <= 17f; x += Rand(3.2f, 4.6f))
            {
                if (Mathf.Abs(x) < 8f) continue;
                Pack(kinds[rng.Next(4)], rocks, x, NorthLine(x) + 0.3f, rng.Next(360), Rand(0.28f, 0.5f), Col.Box, rock);
            }
            for (float z = -13f; z <= 8f; z += Rand(3.4f, 5f))
            {
                if (Mathf.Abs(z - WestDriftPosition.z) > 5.5f)
                    Pack(kinds[rng.Next(4)], rocks, WestLine(z) - 0.3f, z, rng.Next(360), Rand(0.28f, 0.5f), Col.Box, rock);
                Pack(kinds[rng.Next(4)], rocks, EastLine(z + 1.5f) + 0.3f, z + 1.5f, rng.Next(360), Rand(0.28f, 0.5f), Col.Box, rock);
            }
            groundOverride = float.NaN;
            // The south rim: a broken wall of rocks along the drop, open only at the path
            for (float x = -19f; x <= 19f; x += Rand(2.6f, 3.6f))
            {
                if (Mathf.Abs(x - PathX) < 4.2f) continue;
                Pack(kinds[rng.Next(4)], rocks, x, SouthLine(x) - 1.3f, rng.Next(360), Rand(0.3f, 0.48f), Col.Box, rock);
            }
            // Small loose stones in the yard
            (float x, float z)[] loose = { (-4.5f, -10f), (4.6f, -3.6f), (-12.5f, 4.6f), (14.5f, -4.5f), (6.5f, 3.2f), (-2.6f, -4.4f), (16.2f, 3.4f) };
            foreach (var l in loose) Pack(kinds[rng.Next(4)], rocks, l.x, l.z, rng.Next(360), Rand(0.08f, 0.14f), Col.Decor, rock);
            // Rocks on the mountainside
            for (int i = 0; i < 26; i++)
            {
                float x = Rand(X0 + 3, X1 - 3), z = Rand(Z0 + 4, Z1 - 3);
                bool inYard = Hill(x, z) < 3f && SouthLine(x) - z < 4f;
                if (inYard || (Mathf.Abs(x) < 6f && z > 8f && z < 20f) || Mathf.Abs(x - PathX) < 4.5f && z < -13f) continue;
                Pack(kinds[rng.Next(4)], rocks, x, z, rng.Next(360), Rand(0.35f, 0.8f), Col.Decor, rock, -0.3f);
            }

            Transform trees = Group("Trees", props);
            string[] pines = { "Pine_tree", "Pine_tree_2", "Pine_tree_2_1" };
            // The forest climbing the slope below the yard
            for (int i = 0; i < 70; i++)
            {
                float x = Rand(X0 + 1, X1 - 1), z = Rand(Z0 + 1, -19f);
                if (SouthLine(x) - z < 4f || Mathf.Abs(x - PathX) < 4.2f || Hill(x, z) > 3f) continue;
                Pack(pines[rng.Next(3)], trees, x, z, rng.Next(360), Rand(0.95f, 1.5f), Col.Decor, null, -0.25f);
            }
            // A few wind-bent pines on the ridges and by the camp
            (float x, float z, float s)[] placed =
            {
                (-24f, -6f, 0.85f), (-26f, 6f, 0.8f), (24.5f, -9f, 0.9f), (26f, 4f, 0.8f), (-23.5f, -15f, 0.95f), (23.5f, -17f, 0.95f),
                (17.3f, -14.2f, 0.9f), (-17.6f, -14.4f, 0.95f)
            };
            foreach (var t in placed) Pack(pines[rng.Next(3)], trees, t.x, t.z, rng.Next(360), t.s, Col.Decor, null, -0.2f);
            Blocker(trees, "Pine_Solid_A", OnGround(17.3f, -14.2f, 1.5f), new Vector3(0.9f, 3f, 0.9f));
            Blocker(trees, "Pine_Solid_B", OnGround(-17.6f, -14.4f, 1.5f), new Vector3(0.9f, 3f, 0.9f));
        }

        /// <summary>Invisible walls on Ignore Raycast (clicks and the NavMesh pass them by; the terrain already ends the NavMesh).</summary>
        private static void BuildBorders(Transform borders)
        {
            const float h = 14f, y = 1f;
            float gapL = PathX - 2.9f, gapR = PathX + 2.9f;
            Blocker(borders, "Border_South_W", new Vector3((-23f + gapL) / 2f, y, -18.2f), new Vector3(gapL + 23f, h, 1f), 2);
            Blocker(borders, "Border_South_E", new Vector3((gapR + 23f) / 2f, y, -18.2f), new Vector3(23f - gapR, h, 1f), 2);
            Blocker(borders, "Border_Path_W", new Vector3(gapL - 0.5f, y, -21f), new Vector3(1f, h, 6.6f), 2);
            Blocker(borders, "Border_Path_E", new Vector3(gapR + 0.5f, y, -21f), new Vector3(1f, h, 6.6f), 2);
            Blocker(borders, "Border_Path_End", new Vector3(PathX, y, -24.3f), new Vector3(7.8f, h, 1f), 2);
            Blocker(borders, "Border_West", new Vector3(-23f, y, 0f), new Vector3(1f, h, 46f), 2);
            Blocker(borders, "Border_East", new Vector3(23f, y, 0f), new Vector3(1f, h, 46f), 2);
            Blocker(borders, "Border_North", new Vector3(0f, y, 20.5f), new Vector3(47f, h, 1f), 2);
        }

        private static void BuildDoorAndSpawn(Scene scene, Transform props, Transform lights)
        {
            // The trail gate at the head of the path
            Transform g = Group("Trail_To_Elderwood", props);
            const float gateZ = -17.2f;
            GameObject gate = Prop("Trail_Gate", g, PathX, gateZ, 0f, Col.None, 1f, -0.25f);
            if (gate != null)
            {
                Blocker(gate.transform, "Post_L", new Vector3(-2.4f, 1.7f, 0f), new Vector3(0.6f, 3.4f, 0.6f));
                Blocker(gate.transform, "Post_R", new Vector3(2.4f, 1.7f, 0f), new Vector3(0.6f, 3.4f, 0.6f));
            }
            Point(lights, "Trail_Lamp", new Vector3(PathX - 2.3f, PathHeight(gateZ) + 2.2f, gateZ + 0.9f), new Color(1f, 0.70f, 0.40f), 7f, 1.4f, true);

            var spawn = new GameObject(SpawnName);
            SceneManager.MoveGameObjectToScene(spawn, scene);
            spawn.transform.SetPositionAndRotation(ArrivalPoint, Quaternion.Euler(0f, ArrivalYaw, 0f));

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "PlayerHero") r.transform.SetPositionAndRotation(ArrivalPoint, Quaternion.Euler(0f, ArrivalYaw, 0f));
            }

            // Walking down the path past the gate leaves for Elderwood
            var door = new GameObject(DoorName);
            SceneManager.MoveGameObjectToScene(door, scene);
            door.transform.position = new Vector3(PathX, PathHeight(DoorZ) + 1.5f, DoorZ);
            var box = door.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(5.6f, 3.4f, 1.6f);
            var teleporter = door.AddComponent<DoorTeleporter>();
            teleporter.InitializeSceneTeleporter(MapExpansionZones.ElderwoodScene, ElderwoodSpawnName, "Elderwood",
                "Take the path down to Elderwood", 4.5f, true);
        }

        #endregion

        #region The barbarian's station

        /// <summary>
        /// Station_Barbarian with the anchors of the test scene contract (Mine, Boulder_1..3, ChestSpot,
        /// Spawn_UQ_Barbarian) set into the real mine: the Blender portal is the mine mouth, the tunnel behind it
        /// holds the chest. <see cref="UniqueQuestsWiring"/> then adds the quest exactly as in the test scene.
        /// </summary>
        private static void BuildStation(Scene scene)
        {
            var holder = new GameObject("Station_Holder");
            SceneManager.MoveGameObjectToScene(holder, scene);
            var stationGo = new GameObject(StationName);
            Transform st = stationGo.transform;
            st.SetParent(holder.transform, false);
            st.position = StationPosition;

            Anchor(st, "Spawn_UQ_Barbarian", new Vector3(0f, 0.1f, -9.6f));
            Anchor(st, "ChestSpot", ChestSpotLocal);

            // The mine mouth: the timber portal against the cliff, rock shoulders either side
            Transform mine = Anchor(st, "Mine", new Vector3(0f, 0f, 10f));
            GameObject portal = Prop("Mine_Portal", mine, 0f, 9.85f, 180f, Col.None);
            if (portal != null) portal.name = "Mine_Portal";
            for (int s = -1; s <= 1; s += 2)
            {
                groundOverride = -0.1f;
                GameObject shoulder = Pack("Rock_3", mine, s * 4.5f, 10.1f, 60f * s, 0.8f, Col.None, M("IR_Rock"));
                groundOverride = float.NaN;
                if (shoulder != null) shoulder.name = s < 0 ? "Shoulder_Rock_L" : "Shoulder_Rock_R";
                Blocker(mine, s < 0 ? "Shoulder_L" : "Shoulder_R", new Vector3(s * 4.65f, 1.5f, -0.15f), new Vector3(3.7f, 3f, 3.3f));
                Blocker(mine, s < 0 ? "Portal_Post_L" : "Portal_Post_R", new Vector3(s * 2.62f, 1.9f, -0.1f), new Vector3(0.72f, 3.8f, 1.6f));
            }

            // Three boulders sealing it (Boulder_3 behind the two), as in the contract
            Vector3[] boulders = { new Vector3(-1.6f, 0f, 7f), new Vector3(1.6f, 0f, 7f), new Vector3(0f, 0f, 8.2f) };
            string[] kinds = { "Rock_3", "Rock_3", "Rock_1" };
            float[] scales = { 0.55f, 0.52f, 0.85f };
            for (int i = 0; i < 3; i++)
            {
                Transform b = Anchor(st, "Boulder_" + (i + 1), boulders[i]);
                Pack(kinds[i], b, boulders[i].x, boulders[i].z, 40f + i * 70f, scales[i], Col.None, M("IR_Boulder"));
                AddBoundsBox(b.gameObject, 0.9f);
            }
            // Rubble the fall threw out with them
            Transform rubble = Anchor(st, "Rubble", Vector3.zero);
            (float x, float z, float s)[] bits = { (-3.4f, 6.1f, 0.1f), (3.5f, 6.4f, 0.09f), (-0.4f, 5.4f, 0.07f), (2.2f, 5.2f, 0.06f), (-2.4f, 8.6f, 0.12f), (2.5f, 8.7f, 0.11f) };
            foreach (var bit in bits) Pack("Rock_" + (1 + rng.Next(4)), rubble, bit.x, bit.z, rng.Next(360), bit.s, Col.Decor, M("IR_Boulder"));

            Physics.SyncTransforms();
            UniqueQuestsWiring.All(holder.transform);

            st.SetParent(null, true);
            Object.DestroyImmediate(holder);
            if (st.Find("Barbarian_Quest") == null) throw new System.Exception("The barbarian's wiring did not attach (Barbarian_Quest missing).");
        }

        private static Transform Anchor(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        #endregion

        #region Review shots and checks

        public static void CaptureShots(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Orbit(folder, "01_overview_top", new Vector3(0f, 0f, -3f), 88f, 0f, 62f, 50f);
            Orbit(folder, "02_overview_south", new Vector3(0f, 2f, -1f), 38f, 0f, 50f, 50f);
            Orbit(folder, "03_overview_east", new Vector3(0f, 2f, -2f), 35f, -90f, 50f, 50f);
            Orbit(folder, "04_overview_north", new Vector3(0f, 0f, -6f), 42f, 180f, 52f, 50f);
            Orbit(folder, "05_arrival_game_camera", ArrivalPoint + Vector3.up, 45f, 0f, 20f, 50f);
            From(folder, "06_arrival_hero_view", ArrivalPoint + new Vector3(0f, 2.3f, -1.5f), new Vector3(0f, 2.5f, 8f), 60f);
            From(folder, "07_door_from_yard", new Vector3(PathX + 3f, 3f, -10.5f), new Vector3(PathX, 0.5f, -19f), 55f);
            From(folder, "08_door_from_path", new Vector3(PathX, PathHeight(-23f) + 2.2f, -23f), new Vector3(PathX, 2f, -14f), 60f);
            Orbit(folder, "09_shaft_game_camera", new Vector3(0f, 1.5f, 6.5f), 42f, 0f, 19f, 50f);
            From(folder, "10_shaft_hero_view", new Vector3(-2.6f, 2.2f, 0.5f), new Vector3(0f, 2.2f, 9f), 60f);
            From(folder, "11_shaft_close", new Vector3(3.6f, 2.6f, 3.4f), new Vector3(0f, 2f, 9f), 55f);
            From(folder, "12_west_drift", new Vector3(-7.5f, 2.6f, -3.5f), new Vector3(-16f, 1.8f, 1f), 55f);
            From(folder, "13_ore_cart", new Vector3(-8.6f, 2f, -2.4f), new Vector3(-11.6f, 0.9f, 1f), 50f);
            From(folder, "14_lift", new Vector3(4.5f, 3.2f, -5.5f), LiftPosition + new Vector3(0f, 4f, 2f), 60f);
            From(folder, "15_lift_winch", new Vector3(18f, 2.6f, 4f), LiftPosition + new Vector3(0f, 2f, 4f), 60f);
            From(folder, "16_camp", new Vector3(3.5f, 3.6f, -4f), CampCentre + new Vector3(1f, 0.8f, -1f), 58f);
            Orbit(folder, "17_camp_game_camera", CampCentre + Vector3.up, 45f, 30f, 19f, 50f);
            From(folder, "18_valley_view", new Vector3(3f, 7f, 6f), new Vector3(PathX, -4f, -30f), 60f);
            From(folder, "19_yard_from_camp", new Vector3(15f, 3f, -12f), new Vector3(-2f, 2f, 6f), 60f);

            // Inside the shaft, with the rock roof lifted off as the game camera does
            GameObject roof = GameObject.Find(RoofName);
            if (roof != null) roof.SetActive(false);
            Orbit(folder, "20_shaft_inside_cutaway", new Vector3(0f, 1f, 13.5f), 48f, 0f, 15f, 50f);
            Orbit(folder, "21_shaft_inside_close", new Vector3(0f, 1f, 14.5f), 35f, 0f, 9f, 55f);
            From(folder, "22_shaft_chest", new Vector3(0.6f, 2.4f, 10.6f), new Vector3(0f, 0.6f, 15.6f), 60f);
            if (roof != null) roof.SetActive(true);

            CheckWalking();
            Debug.Log("[IronridgeMineSetup] Shots written to " + folder);
        }

        private static void Orbit(string folder, string name, Vector3 look, float pitch, float yaw, float distance, float fov)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Render(folder, name, look - rot * Vector3.forward * distance, rot, fov);
        }

        private static void From(string folder, string name, Vector3 pos, Vector3 lookAt, float fov)
        {
            Render(folder, name, pos, Quaternion.LookRotation(lookAt - pos, Vector3.up), fov);
        }

        private static void Render(string folder, string name, Vector3 pos, Quaternion rot, float fov)
        {
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 500f;
            cam.nearClipPlane = 0.2f;
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(pos, rot);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }

        /// <summary>
        /// Builds the NavMesh the way RuntimeNavMesh does and logs whether the party can walk where it should: to the
        /// boulders, the camp, the lift, the door; not to the chest until the shaft's blocker is off.
        /// </summary>
        public static void CheckWalking()
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            Bounds bounds = new Bounds(new Vector3(0f, 0f, -2f), new Vector3(120f, 60f, 120f));
            int mask = ~((1 << 2) | (1 << 8) | (1 << 9));
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.45f;
            settings.agentHeight = 1.9f;
            settings.agentClimb = 0.35f;
            settings.agentSlope = 45f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.2f;
            settings.overrideTileSize = true;
            settings.tileSize = 128;

            BoulderShaft shaft = Object.FindFirstObjectByType<BoulderShaft>();
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1 && shaft != null)
                {
                    foreach (Collider c in shaft.Blockers) if (c != null) c.enabled = false;
                    Physics.SyncTransforms();
                }
                sources.Clear();
                NavMeshBuilder.CollectSources(bounds, mask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
                sources.RemoveAll(s => s.component is Collider col && col.isTrigger);
                int unreadable = 0;
                foreach (NavMeshBuildSource s in sources)
                {
                    if (s.shape == NavMeshBuildSourceShape.Mesh && s.sourceObject is Mesh m && !m.isReadable) unreadable++;
                }
                NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                NavMeshDataInstance instance = NavMesh.AddNavMeshData(data);
                string tag = pass == 0 ? "shaft blocked" : "shaft open";
                Debug.Log($"[IronridgeMineSetup] NavMesh ({tag}): {sources.Count} sources, {unreadable} unreadable meshes.");
                LogPath(tag, "boulders", ArrivalPoint, new Vector3(0f, 0f, 5f));
                LogPath(tag, "station spawn", ArrivalPoint, new Vector3(0f, 0f, -9.6f));
                LogPath(tag, "camp", ArrivalPoint, CampCentre + new Vector3(-1.6f, 0f, 1.2f));
                LogPath(tag, "lift front", ArrivalPoint, LiftPosition + new Vector3(0f, 0f, -3.6f));
                LogPath(tag, "west drift", ArrivalPoint, WestDriftPosition + new Vector3(3.5f, 0f, -1.8f));
                LogPath(tag, "door", ArrivalPoint, new Vector3(PathX, PathHeight(DoorZ), DoorZ));
                LogPath(tag, "chest", ArrivalPoint, StationPosition + ChestSpotLocal + new Vector3(0f, 0f, -1.4f));
                LogPath(tag, "over the south rim", ArrivalPoint, new Vector3(6f, Height(6f, -24f), -24f));
                instance.Remove();
            }
            if (shaft != null)
            {
                foreach (Collider c in shaft.Blockers) if (c != null) c.enabled = true;
            }
        }

        private static void LogPath(string tag, string what, Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            bool a = NavMesh.SamplePosition(from, out NavMeshHit fromHit, 2.5f, NavMesh.AllAreas);
            bool b = NavMesh.SamplePosition(to, out NavMeshHit toHit, 1.5f, NavMesh.AllAreas);
            string result = "no NavMesh at an end (" + a + "/" + b + ")";
            if (a && b)
            {
                NavMesh.CalculatePath(fromHit.position, toHit.position, NavMesh.AllAreas, path);
                result = path.status.ToString();
            }
            Debug.Log($"[IronridgeMineSetup] walk ({tag}) to {what}: {result}");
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
