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
    /// One-off setup of Smugglers' Grotto (map expansion v2, 2026-12-03), the sea cave on Blackfen Marsh's south shore
    /// that holds the Pirate's quest "Powderbeard's Buried Hoard". Batch only, not in the CastleOfDice menu:
    /// <c>-executeMethod CastleOfTheD20.Editor.SmugglersGrottoSetup.BatchSetup</c> (and <c>BatchShots</c>).
    /// <list type="bullet">
    /// <item>Imports the Blender props (BlenderSources/MapExpansion/SmugglersGrotto_build.py) onto
    /// CastleOfDice/Village Triplanar materials.</item>
    /// <item>Builds <c>Zone_16_SmugglersGrotto</c> from the Great Hall's framework (camera, managers, hero): a beach and a
    /// lagoon as a height field, rock walls, the gun bluff, jetty, shack, wreck, the doors and <c>Station_Pirate</c>
    /// (anchors of UNIQUE_QUESTS_DESIGN.md at cave scale, wired by <see cref="UniqueQuestsWiring"/>). An existing scene
    /// is left alone unless <c>-forceGrottoRebuild</c> is given.</item>
    /// <item>Adds one root to Blackfen Marsh (<c>Grotto_Entrance</c>: cliff, cave mouth, door, arrival) and one to
    /// Vargrave Manor (<c>Grotto_Boat_Landing</c>: the moored rowboat door and its arrival). Nothing else is touched
    /// (<c>-skipMarsh</c> / <c>-skipManor</c> leave those scenes alone).</item>
    /// </list>
    /// </summary>
    public static class SmugglersGrottoSetup
    {
        public const string ScenePath = "Assets/Scenes/Zone_16_SmugglersGrotto.unity";
        public const string MarshScenePath = "Assets/Scenes/Zone_8_BlackfenMarsh.unity";
        public const string ManorScenePath = "Assets/Scenes/Zone_9_VargraveManor.unity";
        public const string FrameworkScenePath = "Assets/Scenes/Zone_5_CastleHall.unity";
        public const string ModelFolder = "Assets/Models/MapExpansion/SmugglersGrotto";
        public const string GeneratedFolder = ModelFolder + "/Generated";
        public const string MaterialFolder = "Assets/Materials/MapExpansion/SmugglersGrotto";
        public const string ShotFolder = @"D:\Unity\_shots\2026-12-03_map-expansion\SmugglersGrotto";
        public const string ForceFlag = "-forceGrottoRebuild";
        private const string DetailDir = "Assets/Materials/VillageStyle/Textures/VS_Detail_";
        private const string ShaderName = "CastleOfDice/Village Triplanar";
        private static readonly string[] FrameworkRoots = { "Main Camera", "EventSystem", "Managers", "PlayerHero" };

        // Names
        public const string StationName = "Station_Pirate";
        public const string DoorToMarsh = "Door_Grotto_To_Marsh";
        public const string SpawnFromMarsh = "Spawn_Grotto_From_Marsh";
        public const string DoorBoatToManor = "Door_Grotto_Boat_To_Manor";
        public const string SpawnFromBoat = "Spawn_Grotto_From_Boat";
        public const string MarshRoot = "Grotto_Entrance";
        public const string MarshDoor = "Door_Marsh_To_Grotto";
        public const string MarshSpawn = "Spawn_Marsh_From_Grotto";
        public const string ManorRoot = "Grotto_Boat_Landing";
        public const string ManorDoor = "Door_Manor_Boat_To_Grotto";
        public const string ManorSpawn = "Spawn_Manor_From_Grotto";
        public const string BoatFlag = "Vargrave_MetCasimir";
        public const string BoatLockedMessage = "The smugglers' boat is tied fast. Maybe later.";

        // Layout (metres; +Z north, the cave opens to the lake in the south)
        public const float WaterY = -0.25f;
        public static readonly Vector3 ExitMouth = new Vector3(-14f, 0f, 21.5f);       // the way up to the marsh, north wall
        public static readonly Vector3 ArrivalPoint = new Vector3(-14f, 0.4f, 15.8f);
        public const float ArrivalYaw = 180f;
        public static readonly Vector2 CannonXZ = new Vector2(-19f, -6.5f);            // on the bluff
        public const float BluffTop = 3f;
        public static readonly Vector3 SeaWallPosition = new Vector3(13.2f, 0f, 12f);  // closes the inner cave
        public static readonly Vector2 ChestXZ = new Vector2(19f, 14.2f);
        public static readonly Vector2 ChartXZ = new Vector2(-9.5f, 12.5f);
        public const float TargetYawOnSlider = 25f, PostYawOnSlider = 15f, RockYawOnSlider = 50f;
        public const float PostDistance = 15f, RockDistance = 17f, WreckDistance = 31f;
        public static readonly Vector3 JettyRoot = new Vector3(-11.5f, 0f, -17f);      // runs 12 m east from here
        public static readonly Vector3 BoatPosition = new Vector3(-2.2f, WaterY + 0.03f, -19.15f);
        public static readonly Vector3 BoatArrival = new Vector3(-2.6f, 0.55f, -17f);
        public static readonly Vector2 ShackXZ = new Vector2(-19.6f, -18.6f);

        // Marsh and manor ends
        public static readonly Vector2 MarshMouthXZ = new Vector2(-18f, -34f);
        public static readonly Vector2 MarshArrivalXZ = new Vector2(-17.4f, -28.6f);
        public static readonly Vector3 ManorBoatPosition = new Vector3(14.9f, -0.24f, -31f);
        public static readonly Vector3 ManorArrival = new Vector3(17.4f, 0.54f, -30.4f);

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
            try { CaptureShots(); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Setup, then shots, in one Unity run.</summary>
        public static void BatchSetupAndShots()
        {
            bool ok = true;
            try { SetupAll(HasArg(ForceFlag)); CaptureShots(); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void SetupAll(bool force)
        {
            AssetDatabase.Refresh();
            EnsureFolder(ModelFolder);
            EnsureFolder(GeneratedFolder);
            EnsureFolder(MaterialFolder);
            SetupMaterials();
            ImportModels();
            if (force || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) BuildScene();
            else Debug.Log("[SmugglersGrottoSetup] The grotto scene exists; left as it is (use " + ForceFlag + " to rebuild).");
            if (!HasArg("-skipMarsh")) AddMarshEntrance();
            if (!HasArg("-skipManor")) AddManorLanding();
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[SmugglersGrottoSetup] Done.");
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
            Add("SG_Sand", "Ground", new Color(0.63f, 0.56f, 0.41f), 2.4f, 0.9f);
            Add("SG_SandWet", "Ground", new Color(0.40f, 0.38f, 0.31f), 2.4f, 0.9f, 0.3f);
            Add("SG_GroundDark", "Plaster", new Color(0.15f, 0.16f, 0.19f), 3f, 1.1f);
            Add("SG_Water", "Water", new Color(0.14f, 0.42f, 0.5f), 3.2f, 1f, 0.6f, 0.25f);
            // Blender props (names as in SmugglersGrotto_build.py)
            Add("SG_Rock", "Plaster", new Color(0.37f, 0.38f, 0.42f), 2.6f, 1.35f);
            Add("SG_RockDark", "Plaster", new Color(0.25f, 0.26f, 0.31f), 2.6f, 1.35f);
            Add("SG_RockWet", "Plaster", new Color(0.20f, 0.28f, 0.28f), 2f, 1.2f, 0.3f);
            Add("SG_Stone", "Brick", new Color(0.52f, 0.50f, 0.46f), 1.2f, 1.1f);
            Add("SG_StoneMoss", "Ground", new Color(0.33f, 0.42f, 0.29f), 1.2f, 1.1f);
            Add("SG_Wood", "Wood", new Color(0.53f, 0.38f, 0.23f), 0.7f, 1f, 0.06f, 0f, true);
            Add("SG_WoodDark", "Wood", new Color(0.31f, 0.22f, 0.15f), 0.7f, 1f, 0.06f, 0f, true);
            Add("SG_WoodGrey", "Wood", new Color(0.48f, 0.45f, 0.40f), 0.7f, 1.1f, 0.06f, 0f, true);
            Add("SG_HullWet", "Wood", new Color(0.17f, 0.26f, 0.21f), 0.7f, 1.1f, 0.25f, 0f, true);
            Add("SG_Iron", "Iron", new Color(0.20f, 0.20f, 0.23f), 0.4f, 1f, 0.35f);
            Add("SG_Rust", "Iron", new Color(0.45f, 0.25f, 0.15f), 0.4f, 1.2f, 0.15f);
            Add("SG_Rope", "Wood", new Color(0.62f, 0.52f, 0.33f), 0.3f, 1.2f, 0.05f, 0f, true);
            Add("SG_Sail", "Plaster", new Color(0.70f, 0.66f, 0.54f), 0.9f, 0.8f);
            Add("SG_ClothRed", "Plaster", new Color(0.62f, 0.13f, 0.11f), 0.5f, 0.8f);
            Add("SG_Net", "Wood", new Color(0.42f, 0.37f, 0.27f), 0.3f, 1.2f, 0.05f, 0f, true);
            Add("SG_Float", "Plaster", new Color(0.80f, 0.42f, 0.16f), 0.4f, 0.8f);
            Add("SG_LampGlow", "Plaster", new Color(1f, 0.74f, 0.38f), 1f, 0.5f, 0.1f, 2.4f);
            Add("SG_Void", "Plaster", new Color(0.02f, 0.02f, 0.025f), 1f, 0.3f);
            Add("SG_Parchment", "Plaster", new Color(0.80f, 0.72f, 0.52f), 0.6f, 0.7f);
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
            mat.SetFloat("_Contrast", glow > 1f ? 0.6f : contrast);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_RandomOffset", name == "SG_Water" ? 0f : 1f);
            mat.SetColor("_TopColor", Color.white);
            mat.SetFloat("_GradientFromUV", 0f);
            mat.SetVector("_ScrollSpeed", name == "SG_Water" ? new Vector4(0.12f, 0.05f, 0f, 0f) : Vector4.zero);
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

        // The lagoon's shore, from the cave mouth's west head round the north beach to the east wall; the water lies
        // on its right-hand side. The polygon is closed far out in the lake.
        private static readonly Vector2[] Shore =
        {
            new Vector2(-8f, -60f), new Vector2(-8.5f, -23f), new Vector2(-9f, -14f), new Vector2(-11f, -5f), new Vector2(-9.5f, 4f),
            new Vector2(-3f, 8f), new Vector2(6f, 8.5f), new Vector2(14f, 7f), new Vector2(20f, 1.5f), new Vector2(60f, -2f),
        };
        private static readonly Vector2[] ShoreClose = { new Vector2(60f, -60f) };

        private const float BluffX1 = -16.5f, BluffZ0 = -13f, BluffZ1 = -1f, RampX1 = -19.8f, RampLength = 9f;
        private const int GX0 = -44, GX1 = 44, GZ0 = -44, GZ1 = 40;

        private static float Smooth01(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        /// <summary>Distance to the shoreline: positive on land, negative in the water.</summary>
        public static float ShoreDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 0; i < Shore.Length - 1; i++)
            {
                Vector2 a = Shore[i], b = Shore[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
            }
            // inside the closed polygon = water
            bool inside = false;
            int n = Shore.Length + ShoreClose.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = i < Shore.Length ? Shore[i] : ShoreClose[i - Shore.Length];
                Vector2 b = j < Shore.Length ? Shore[j] : ShoreClose[j - Shore.Length];
                if ((a.y > z) != (b.y > z) && x < (b.x - a.x) * (z - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside ? -best : best;
        }

        /// <summary>Height of the gun bluff and its ramp above the beach (0 elsewhere).</summary>
        public static float Bluff(float x, float z)
        {
            const float e = 0.9f;
            float platform = BluffTop * Smooth01((BluffX1 - x) / e) * Smooth01((z - BluffZ0) / e) * Smooth01((BluffZ1 + e - z) / e);
            float ramp = 0f;
            if (z > BluffZ1 - 0.5f) ramp = BluffTop * Mathf.Clamp01(1f - (z - BluffZ1) / RampLength) * Smooth01((RampX1 - x) / e);
            return Mathf.Max(platform, ramp);
        }

        /// <summary>Ground height of the grotto.</summary>
        public static float Height(float x, float z)
        {
            float d = ShoreDistance(x, z);
            float h;
            if (d >= 0f)
            {
                float rough = (Mathf.PerlinNoise(x * 0.21f + 17.3f, z * 0.21f + 4.1f) - 0.5f) * 0.14f;
                h = WaterY + 0.33f * Smooth01(d / 3.5f) + rough * Smooth01(d / 3f);
            }
            else h = WaterY - Mathf.Min(1.5f, -d * 0.55f);
            // Bluff() is 0 away from the bluff; only let it raise the ground where it actually stands, or the seabed would be
            // clamped to y 0 above the lagoon's surface (WaterY) and the water would vanish under it
            float bluff = Bluff(x, z);
            return bluff > 0.001f ? Mathf.Max(h, bluff) : h;
        }

        private static Vector3 OnGround(float x, float z, float lift = 0f) => new Vector3(x, Height(x, z) + lift, z);

        private static void BuildGround(Transform terrain)
        {
            int nx = GX1 - GX0, nz = GZ1 - GZ0;
            var verts = new List<Vector3>();
            var tris = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() }; // sand, wet, rock, outside
            var colVerts = new Vector3[(nx + 1) * (nz + 1)];
            var colTris = new List<int>();
            for (int iz = 0; iz <= nz; iz++)
                for (int ix = 0; ix <= nx; ix++)
                    colVerts[iz * (nx + 1) + ix] = new Vector3(GX0 + ix, Height(GX0 + ix, GZ0 + iz), GZ0 + iz);

            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = iz * (nx + 1) + ix, b = a + 1, c = a + nx + 1, d = c + 1;
                    Vector3 v00 = colVerts[a], v10 = colVerts[b], v01 = colVerts[c], v11 = colVerts[d];
                    float cx = GX0 + ix + 0.5f, cz = GZ0 + iz + 0.5f;
                    float sd = ShoreDistance(cx, cz);
                    float top = Mathf.Max(Mathf.Max(v00.y, v10.y), Mathf.Max(v01.y, v11.y));
                    int sub;
                    if (Bluff(cx, cz) > 0.25f) sub = 2;
                    else if (sd < 1.3f) sub = 1;
                    else if (cx < -25.5f || cx > 25.5f || cz > 21.5f || cz < -24.5f) sub = 3;
                    else sub = 0;
                    int v = verts.Count;
                    verts.Add(v00); verts.Add(v01); verts.Add(v10);
                    verts.Add(v10); verts.Add(v01); verts.Add(v11);
                    for (int k = 0; k < 6; k++) tris[sub].Add(v + k);
                    if (top > WaterY - 0.35f)
                    {
                        colTris.Add(a); colTris.Add(c); colTris.Add(b);
                        colTris.Add(b); colTris.Add(c); colTris.Add(d);
                    }
                }
            }

            var mesh = new Mesh { name = "SG_Ground", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.subMeshCount = 4;
            for (int s = 0; s < 4; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Mesh visual = SaveMesh(mesh, "SG_Ground");

            var col = new Mesh { name = "SG_Ground_Collider", indexFormat = IndexFormat.UInt32 };
            col.vertices = colVerts;
            col.triangles = colTris.ToArray();
            col.RecalculateNormals();
            col.RecalculateBounds();
            Mesh collider = SaveMesh(col, "SG_Ground_Collider");

            var go = new GameObject("Grotto_Ground");
            go.transform.SetParent(terrain, false);
            go.AddComponent<MeshFilter>().sharedMesh = visual;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { M("SG_Sand"), M("SG_SandWet"), M("SG_Rock"), M("SG_GroundDark") };
            // The collider sits on a sibling without a renderer, so the camera never tries to cut the floor away
            var cgo = new GameObject("Grotto_Ground_Collider");
            cgo.transform.SetParent(terrain, false);
            cgo.AddComponent<MeshCollider>().sharedMesh = collider;

            GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            water.name = "Lagoon_Water";
            water.layer = 2;
            Object.DestroyImmediate(water.GetComponent<Collider>());
            water.transform.SetParent(terrain, false);
            water.transform.localPosition = new Vector3(0f, WaterY - 0.05f, -52f);
            water.transform.localScale = new Vector3(GX1 - GX0, 0.1f, 184f);
            var wr = water.GetComponent<Renderer>();
            wr.sharedMaterial = M("SG_Water");
            wr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = GeneratedFolder + "/" + name + ".asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = name;
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        #endregion

        #region Placement helpers

        private static Transform Root(Scene scene, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return go.transform;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>One of the grotto's Blender props (front = +Z at yaw 0), at a world position.</summary>
        private static GameObject Prop(string model, Transform parent, Vector3 pos, float yaw, float scale = 1f)
            => Prop(model, parent, pos, yaw, Vector3.one * scale);

        private static GameObject Prop(string model, Transform parent, Vector3 pos, float yaw, Vector3 scale)
        {
            GameObject source = Model(model);
            if (source == null)
            {
                Debug.LogError("[SmugglersGrottoSetup] Missing model " + model);
                var missing = new GameObject(model + "_MISSING");
                missing.transform.SetParent(parent, true);
                return missing;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.name = model;
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = scale;
            return go;
        }

        /// <summary>A box collider on the object itself (so the camera can cut the thing away), in its local frame.</summary>
        private static BoxCollider LocalBox(GameObject go, Vector3 center, Vector3 size)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        /// <summary>A box collider round the renderers, shrunk a little.</summary>
        private static void BoundsBox(GameObject go, float shrink = 0.85f)
        {
            Quaternion keep = go.transform.rotation;
            go.transform.rotation = Quaternion.identity;
            Bounds b = WorldBounds(go);
            Vector3 s = go.transform.lossyScale;
            var box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(b.center);
            box.size = new Vector3(b.size.x * shrink / s.x, b.size.y / s.y, b.size.z * shrink / s.z);
            go.transform.rotation = keep;
        }

        private static readonly Dictionary<string, string> PackMaterials = new Dictionary<string, string>
        {
            { "Barrel", "M_Barrel" }, { "Boxes", "M_BoxeS" }, { "Rocks_1_2", "M_Rocks_1_2" }, { "Rocks_3_4", "M_Rocks_3_4" },
            { "Plant", "M_Plant" }, { "Lampposts", "M_LampPost" },
        };

        /// <summary>A LowPolyVillageAll model with its pack material, standing on <paramref name="at"/>.</summary>
        private static GameObject Pack(string model, Transform parent, Vector3 at, float yaw, float scale, bool collider = true, Material mat = null, float tiltX = 0f)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LowPolyVillageAll/Models/" + model + ".FBX");
            if (src == null) { Debug.LogWarning("[SmugglersGrottoSetup] missing pack model " + model); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            go.name = model;
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(tiltX, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            foreach (Transform c in go.GetComponentsInChildren<Transform>(true))
            {
                if (c != go.transform && c.name.StartsWith("UCX_")) c.gameObject.SetActive(false);
            }
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (mat != null) { arr[i] = mat; continue; }
                    if (arr[i] == null) continue;
                    if (PackMaterials.TryGetValue(arr[i].name, out string own))
                    {
                        Material pm = AssetDatabase.LoadAssetAtPath<Material>("Assets/LowPolyVillageAll/Omat Materials/" + own + ".mat");
                        if (pm != null) arr[i] = pm;
                    }
                }
                r.sharedMaterials = arr;
            }
            Bounds b = WorldBounds(go);
            go.transform.position += Vector3.up * (at.y - b.min.y);
            if (collider) BoundsBox(go);
            else SetLayer(go, 2);
            return go;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 worldPos, Vector3 size, Material mat, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(euler));
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>An invisible wall on layer 2 (no clicks, not in the NavMesh) that the hero still bumps into.</summary>
        private static GameObject Blocker(string name, Transform parent, Vector3 center, Vector3 size, float yaw = 0f)
        {
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// <summary>Solid (in the NavMesh) collider without a renderer.</summary>
        private static GameObject Solid(string name, Transform parent, Vector3 center, Vector3 size, float yaw = 0f)
        {
            GameObject go = Blocker(name, parent, center, size, yaw);
            go.layer = 0;
            return go;
        }

        private static Light Point(Transform parent, string name, Vector3 pos, Color color, float range, float intensity, bool flicker)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            if (flicker) go.AddComponent<LightFlicker>().Amount = 0.1f;
            return l;
        }

        private static readonly Color Lamp = new Color(1f, 0.70f, 0.38f);

        /// <summary>A small hanging lantern (box of glow with iron caps) and its light.</summary>
        private static void Lantern(Transform parent, Transform lights, string name, Vector3 at, float range = 8f, float intensity = 2f)
        {
            Transform g = Group(name, parent);
            Cube("Glass", g, at, new Vector3(0.24f, 0.32f, 0.24f), M("SG_LampGlow"));
            Cube("Cap", g, at + Vector3.up * 0.19f, new Vector3(0.32f, 0.06f, 0.32f), M("SG_Iron"));
            Cube("Base", g, at - Vector3.up * 0.19f, new Vector3(0.3f, 0.06f, 0.3f), M("SG_Iron"));
            SetLayer(g.gameObject, 2);
            Point(lights, name + "_Light", at + Vector3.up * 0.1f, Lamp, range, intensity, true);
        }

        /// <summary>A walk-in door to another zone: trigger box on layer 2, the sign anchor above it. Forward = into the rock.</summary>
        private static DoorTeleporter WalkDoor(Transform parent, string name, Vector3 center, float yaw, Vector3 size, string scene, string spawn, string zone, string prompt, Vector3 signLocal)
        {
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var door = go.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(scene, spawn, zone, prompt, 4.5f, true);
            var anchor = new GameObject(ZoneExitSign.SignAnchorName) { layer = 2 };
            anchor.transform.SetParent(go.transform, false);
            anchor.transform.localPosition = signLocal;
            return door;
        }

        /// <summary>The rowboat as a door: click it from the planks. Locked until <see cref="BoatFlag"/>.</summary>
        private static DoorTeleporter BoatDoor(Transform parent, string name, Vector3 pos, float yaw, string scene, string spawn, string zone, string prompt)
        {
            var go = new GameObject(name) { layer = 8 };
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            GameObject boat = Prop("SG_Rowboat", go.transform, pos, yaw);
            boat.name = "Rowboat";
            LocalBox(go, new Vector3(0f, 0.35f, 0f), new Vector3(1.9f, 1.3f, 4.9f));
            var door = go.AddComponent<DoorTeleporter>();
            door.InitializeSceneTeleporter(scene, spawn, zone, prompt, 3.2f, false);
            var so = new SerializedObject(door);
            so.FindProperty("requiredStoryFlag").stringValue = BoatFlag;
            so.FindProperty("lockedMessage").stringValue = BoatLockedMessage;
            so.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }

        private static GameObject Spawn(Transform parent, string name, Vector3 pos, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return go;
        }

        #endregion

        #region The grotto scene

        private static void BuildScene()
        {
            rng = new System.Random(1203);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                AssetDatabase.CopyAsset(FrameworkScenePath, ScenePath);
                AssetDatabase.Refresh();
            }
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(FrameworkRoots, r.name) < 0) Object.DestroyImmediate(r);
            }

            Transform terrain = Root(scene, "Grotto_Terrain");
            Transform walls = Root(scene, "Grotto_Walls");
            Transform props = Root(scene, "Grotto_Props");
            Transform lights = Root(scene, "Grotto_Lights");
            Transform borders = Root(scene, "Grotto_Borders");
            Transform doors = Root(scene, "Grotto_Doors");

            BuildGround(terrain);
            BuildWalls(walls);
            BuildBorders(scene, borders);
            BuildProps(props, lights);
            BuildDoors(scene, doors, lights);
            PowderbeardCannon cannon = BuildStation(scene, lights);
            BuildLights(scene, lights);

            Lightmapping.lightingDataAsset = null;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[SmugglersGrottoSetup] Built " + ScenePath);
            VerifyWalks(cannon);
        }

        private static void Wall(Transform parent, float x, float z, float yaw, int variant, float sx = 1f, float sy = 1f, float sz = 1f)
        {
            string[] names = { "SG_Wall_A", "SG_Wall_B", "SG_Wall_C" };
            float y = Mathf.Min(Height(x, z), 0f);
            GameObject go = Prop(names[variant % 3], parent, new Vector3(x, y, z), yaw, new Vector3(sx, sy, sz));
            LocalBox(go, new Vector3(0f, 6f, -0.3f), new Vector3(9.8f, 15f, 4.2f));
        }

        private static void BuildWalls(Transform walls)
        {
            // North wall (faces south); the way out to the marsh takes x -24..-4
            int v = 0;
            foreach (float x in new[] { 0.5f, 8.5f, 16.5f, 24.5f }) Wall(walls, x, 23.4f, 180f, v++, 1f, 1f + 0.08f * (v % 3));
            // West wall (faces east)
            foreach (float z in new[] { 17f, 9f, 1f, -7f, -15f, -23f }) Wall(walls, -28f, z, 90f, v++, 1f, 1f + 0.07f * (v % 3));
            // South-west wall behind the shack (faces north) and the west head of the cave mouth
            foreach (float x in new[] { -22.5f, -14.5f }) Wall(walls, x, -26.2f, 0f, v++);
            Wall(walls, -9.5f, -27.5f, 55f, v++, 0.8f, 0.85f, 0.9f);
            // East wall (faces west), standing in the lagoon, and the east head
            foreach (float z in new[] { 19f, 11f, 3f, -5f, -13f, -21f }) Wall(walls, 27.4f, z, 270f, v++, 1f, 1f + 0.07f * (v % 3));
            Wall(walls, 25.5f, -28.5f, 300f, v++, 0.8f, 0.8f, 0.9f);

            // The rock between the inner cave and the lagoon, and the jamb north of the sea wall
            GameObject divider = Prop("SG_Wall_C", walls, new Vector3(19.3f, -0.4f, 6.3f), 0f, new Vector3(1.05f, 0.62f, 0.55f));
            divider.name = "Inner_Cave_Rock";
            LocalBox(divider, new Vector3(0f, 6f, 0.2f), new Vector3(10.4f, 15f, 5.2f));
            GameObject jamb = Prop("SG_Wall_B", walls, new Vector3(14.6f, 0f, 17.9f), 270f, new Vector3(0.62f, 0.8f, 0.7f));
            jamb.name = "Inner_Cave_Jamb";
            LocalBox(jamb, new Vector3(0f, 6f, -0.3f), new Vector3(10.4f, 15f, 4.6f));

            // The way out: the same cave mouth the marsh shows, set into the north wall
            GameObject mouth = Prop("SG_Cliff_Mouth", walls, new Vector3(ExitMouth.x, Height(ExitMouth.x, ExitMouth.z) + 0.02f, ExitMouth.z), 180f, new Vector3(1f, 1.25f, 1f));
            mouth.name = "Marsh_Tunnel_Mouth";
            MouthColliders(mouth);

            // Sea stacks outside the mouth
            Prop("SG_Islet", walls, new Vector3(4f, WaterY, -33f), 40f, 1.5f).name = "Sea_Stack";
            Prop("SG_Islet", walls, new Vector3(17f, WaterY, -37f), 200f, 1.1f).name = "Sea_Stack";
            Prop("SG_Stalagmite_B", walls, new Vector3(5f, WaterY + 1.2f, -32f), 0f, 1.8f).name = "Sea_Stack_Spire";
        }

        /// <summary>Rock either side of a cave mouth and a stop at its back; the opening itself stays walkable.</summary>
        private static void MouthColliders(GameObject mouth)
        {
            LocalBox(mouth, new Vector3(-7.2f, 4f, -2.6f), new Vector3(8.4f, 9f, 8f));
            LocalBox(mouth, new Vector3(7.2f, 4f, -2.6f), new Vector3(8.4f, 9f, 8f));
            LocalBox(mouth, new Vector3(0f, 3f, -3.4f), new Vector3(6.4f, 6f, 1f));
        }

        private static void BuildBorders(Scene scene, Transform borders)
        {
            var floor = new GameObject("Safety_Floor");
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0f, -3.2f, 0f);
            floor.AddComponent<BoxCollider>().size = new Vector3(240f, 1f, 240f);

            // Invisible ring just inside the rock, so nothing slips between two wall chunks
            Blocker("Border_West", borders, new Vector3(-26f, 3f, -1.5f), new Vector3(0.6f, 10f, 50f));
            Blocker("Border_North_W", borders, new Vector3(-21.6f, 3f, 21.6f), new Vector3(9.2f, 10f, 0.6f));
            Blocker("Border_North_E", borders, new Vector3(7.5f, 3f, 21.6f), new Vector3(37f, 10f, 0.6f));
            Blocker("Border_East", borders, new Vector3(25.6f, 3f, -1.5f), new Vector3(0.6f, 10f, 50f));
            Blocker("Border_South_W", borders, new Vector3(-17f, 3f, -24.2f), new Vector3(18.5f, 10f, 0.6f));
            Blocker("Border_Mouth", borders, new Vector3(8.5f, 3f, -25f), new Vector3(34f, 10f, 0.6f));
            Blocker("Border_Tunnel_Back", borders, new Vector3(ExitMouth.x, 3f, ExitMouth.z + 4.2f), new Vector3(8f, 10f, 0.6f));

            // The shoreline: the hero keeps dry feet (the jetty is the one way out over the water)
            Transform shore = Group("Shore_Blockers", borders);
            for (int i = 1; i < Shore.Length - 1; i++)
            {
                Vector2 a = Shore[i], b = Shore[i + 1];
                float len = (b - a).magnitude;
                int n = Mathf.CeilToInt(len / 1.2f);
                Vector2 dir = (b - a) / len;
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                for (int k = 0; k < n; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (k + 0.5f) / n);
                    if (p.x > 25f) continue;
                    if (p.x > JettyRoot.x - 1f && p.x < JettyRoot.x + 13f && Mathf.Abs(p.y - JettyRoot.z) < 1.45f) continue; // the jetty passes here
                    Blocker("Shore", shore, new Vector3(p.x, 1.2f, p.y), new Vector3(0.5f, 4f, len / n + 0.3f), yaw);
                }
            }
        }

        private static void BuildProps(Transform props, Transform lights)
        {
            // The jetty, running east from the west beach; blockers stand in for rails along the part over the water
            Transform jg = Group("Smugglers_Jetty", props);
            GameObject jetty = Prop("SG_Jetty", jg, new Vector3(JettyRoot.x, 0f, JettyRoot.z), 90f);
            if (WorldBounds(jetty).center.x < JettyRoot.x)
            {
                Debug.LogWarning("[SmugglersGrottoSetup] jetty model runs backwards; turned.");
                jetty.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
            }
            Solid("Jetty_Deck_Collider", jg, new Vector3(JettyRoot.x + 6f, 0.125f, JettyRoot.z), new Vector3(12f, 0.25f, 2.5f));
            Blocker("Jetty_Edge_N", jg, new Vector3(JettyRoot.x + 7.4f, 1.4f, JettyRoot.z + 1.45f), new Vector3(9.8f, 3.4f, 0.3f));
            Blocker("Jetty_Edge_S", jg, new Vector3(JettyRoot.x + 7.4f, 1.4f, JettyRoot.z - 1.45f), new Vector3(9.8f, 3.4f, 0.3f));
            Blocker("Jetty_Edge_Head", jg, new Vector3(JettyRoot.x + 12.2f, 1.4f, JettyRoot.z), new Vector3(0.3f, 3.4f, 3.2f));
            Pack("Barrel", jg, new Vector3(JettyRoot.x + 4.2f, 0.25f, JettyRoot.z + 0.75f), 20f, 0.5f);
            Pack("Box_1", jg, new Vector3(JettyRoot.x + 9.6f, 0.25f, JettyRoot.z + 0.7f), 12f, 0.45f);
            Lantern(jg, lights, "Jetty_Lantern", new Vector3(JettyRoot.x + 11.4f, 1.75f, JettyRoot.z + 1.36f), 9f, 2.2f);
            Cube("Jetty_Lantern_Post", jg, new Vector3(JettyRoot.x + 11.4f, 1.0f, JettyRoot.z + 1.36f), new Vector3(0.1f, 1.3f, 0.1f), M("SG_WoodDark")).layer = 2;

            // The shack in the south-west corner, door to the east, and the smugglers' yard around it
            Transform sg = Group("Smugglers_Shack", props);
            GameObject shack = Prop("SG_Shack", sg, OnGround(ShackXZ.x, ShackXZ.y), 90f);
            LocalBox(shack, new Vector3(0f, 2f, 0f), new Vector3(4.8f, 4f, 3.8f));
            Point(lights, "Shack_Lamp", OnGround(ShackXZ.x + 2.6f, ShackXZ.y + 2.3f, 3f), Lamp, 9f, 2.2f, true);
            GameObject rack = Prop("SG_Net_Rack", sg, OnGround(-13.6f, -21.4f), 15f);
            LocalBox(rack, new Vector3(0f, 1.1f, 0f), new Vector3(3.6f, 2.2f, 1f));
            (float x, float z, float s, float yaw)[] barrels =
            {
                (-16.2f, -14.9f, 0.62f, 0f), (-17.3f, -14.6f, 0.62f, 40f), (-16.7f, -15.9f, 0.55f, 80f), (-15.4f, -21.6f, 0.6f, 10f),
                (-22.8f, -15.2f, 0.62f, 0f), (-12.3f, -14.2f, 0.55f, 30f),
            };
            foreach (var b in barrels) Pack("Barrel", sg, OnGround(b.x, b.z), b.yaw, b.s);
            Pack("Barrel", sg, OnGround(-14.8f, -13.4f, 0.3f), 65f, 0.55f, true, null, 90f);   // one on its side
            Pack("Box_2", sg, OnGround(-21.6f, -14.4f), 12f, 0.6f);
            Pack("Box_1", sg, OnGround(-20.4f, -14.9f), -20f, 0.55f);
            Pack("Box_1", sg, OnGround(-12.6f, -19.6f), 50f, 0.5f);

            // Stalagmites and loose rock at the walls' feet
            (float x, float z, string m, float s, float yaw)[] spikes =
            {
                (-23.5f, 13.5f, "SG_Stalagmite_B", 1.1f, 0f), (-5.5f, 18.5f, "SG_Stalagmite_A", 1.2f, 70f), (3.5f, 18.8f, "SG_Stalagmite_B", 0.9f, 140f),
                (9.8f, 18.6f, "SG_Stalagmite_A", 1f, 200f), (-23.8f, -20.8f, "SG_Stalagmite_A", 0.9f, 30f), (-15.6f, 9.8f, "SG_Stalagmite_A", 0.8f, 260f),
                (22.6f, 17.8f, "SG_Stalagmite_A", 0.9f, 10f), (-1.5f, 11.5f, "SG_Stalagmite_A", 0.7f, 300f),
            };
            Transform rocks = Group("Cave_Rocks", props);
            foreach (var sp in spikes)
            {
                GameObject st = Prop(sp.m, rocks, OnGround(sp.x, sp.z), sp.yaw, sp.s);
                LocalBox(st, new Vector3(0f, 1f, 0f), new Vector3(1.3f, 2f, 1.3f));
            }
            // Rock along the bluff's faces so the shelf reads as stone, not as a step in the sand
            for (float z = BluffZ0 + 0.6f; z < BluffZ1; z += 2.3f)
                Pack("Rock_1", rocks, new Vector3(BluffX1 + 0.5f, -0.3f, z + (float)rng.NextDouble()), rng.Next(360), 0.55f + (float)rng.NextDouble() * 0.25f, false, M("SG_Rock"));
            for (float x = -24f; x < BluffX1; x += 2.4f)
                Pack("Rock_1", rocks, new Vector3(x + (float)rng.NextDouble(), -0.3f, BluffZ0 - 0.5f), rng.Next(360), 0.55f + (float)rng.NextDouble() * 0.25f, false, M("SG_Rock"));
            for (float z = BluffZ1 + 1f; z < BluffZ1 + RampLength - 1.5f; z += 2.2f)
                Pack("Rock_1", rocks, new Vector3(RampX1 + 0.6f, -0.2f, z), rng.Next(360), 0.4f + (float)rng.NextDouble() * 0.2f, false, M("SG_Rock"));
            Pack("Rock_4", rocks, new Vector3(-18.2f, -0.3f, 0.6f), 40f, 0.5f, false, M("SG_RockDark"));
            (float x, float z, string m, float s)[] loose =
            {
                (-6f, 10.5f, "Rock_1", 0.3f), (2f, 10f, "Rock_2", 0.22f), (9.5f, 9.6f, "Rock_1", 0.35f), (-12.5f, 0.5f, "Rock_1", 0.3f),
                (-12f, -9f, "Rock_2", 0.2f), (-10.6f, -21.5f, "Rock_1", 0.4f), (-23f, 18f, "Rock_3", 0.3f), (11f, 17.5f, "Rock_3", 0.25f),
            };
            foreach (var l in loose) Pack(l.m, rocks, OnGround(l.x, l.z, -0.15f), rng.Next(360), l.s, false, M("SG_RockWet"));

            // What the bluff's gun crew left: shot, a powder keg, a lantern post
            Transform crew = Group("Gun_Crew_Gear", props);
            Vector3 gun = OnGround(CannonXZ.x, CannonXZ.y);
            Pack("Barrel", crew, new Vector3(gun.x - 2.6f, BluffTop, gun.z - 2.4f), 30f, 0.5f);
            Pack("Box_1", crew, new Vector3(gun.x - 3.4f, BluffTop, gun.z + 2.6f), 10f, 0.5f);
            Vector3 balls = new Vector3(gun.x - 1.9f, BluffTop, gun.z + 1.9f);
            Vector3[] ballAt = { new Vector3(0f, 0.17f, 0f), new Vector3(0.36f, 0.17f, 0f), new Vector3(0.18f, 0.17f, 0.32f), new Vector3(0.18f, 0.45f, 0.1f) };
            foreach (Vector3 b in ballAt)
            {
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                s.name = "Cannonball";
                s.layer = 2;
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.transform.SetParent(crew, true);
                s.transform.position = balls + b;
                s.transform.localScale = Vector3.one * 0.36f;
                s.GetComponent<Renderer>().sharedMaterial = M("SG_Iron");
            }
            Cube("Bluff_Lantern_Post", crew, new Vector3(gun.x - 3.6f, BluffTop + 1.1f, gun.z - 0.4f), new Vector3(0.12f, 2.2f, 0.12f), M("SG_WoodDark")).layer = 2;
            Cube("Bluff_Lantern_Arm", crew, new Vector3(gun.x - 3.35f, BluffTop + 2.15f, gun.z - 0.4f), new Vector3(0.6f, 0.08f, 0.08f), M("SG_WoodDark")).layer = 2;
            Lantern(crew, lights, "Bluff_Lantern", new Vector3(gun.x - 3.1f, BluffTop + 1.85f, gun.z - 0.4f), 9f, 2.2f);

            // The inner cave's stock: Barnaby's rum and the Vargrave wines (seen once the wall is down)
            Transform hoard = Group("Inner_Cave_Stock", props);
            (float x, float z, float s)[] kegs = { (21.6f, 11.4f, 0.62f), (22.4f, 12.6f, 0.62f), (21.2f, 16.6f, 0.6f), (16.6f, 17.4f, 0.6f), (17.8f, 17.8f, 0.55f) };
            foreach (var k in kegs) Pack("Barrel", hoard, OnGround(k.x, k.z), rng.Next(360), k.s);
            Pack("Box_2", hoard, OnGround(22.2f, 15f), 15f, 0.6f);
            Pack("Box_3", hoard, OnGround(16.4f, 11f), 40f, 0.5f);
            Pack("Crystal_2", hoard, OnGround(22.8f, 17.6f), 20f, 1.1f, false);
            Pack("Crystal_4", hoard, OnGround(15.6f, 16.2f), 200f, 0.8f, false);
            Point(lights, "Inner_Cave_Glow", OnGround(19f, 14.5f, 2.6f), new Color(0.55f, 0.85f, 1f), 10f, 1.6f, false);
        }

        private static void BuildDoors(Scene scene, Transform doors, Transform lights)
        {
            // Up the tunnel to the marsh (walk in under the rock)
            Vector3 mouth = new Vector3(ExitMouth.x, Height(ExitMouth.x, ExitMouth.z), ExitMouth.z);
            WalkDoor(doors, DoorToMarsh, mouth + new Vector3(0f, 1.6f, 1.7f), 0f, new Vector3(5.6f, 3.2f, 1.6f),
                "Zone_8_BlackfenMarsh", MarshSpawn, "Swamp", "Climb the tunnel up to Blackfen Marsh", new Vector3(0f, 5.6f, -4.3f));
            Point(lights, "Tunnel_Lamp", mouth + new Vector3(2.4f, 3.6f, -2.2f), Lamp, 9f, 2.2f, true);

            GameObject arrive = Spawn(doors, SpawnFromMarsh, ArrivalPoint, ArrivalYaw);
            arrive.AddComponent<StartSpawnPoint>();
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "PlayerHero") r.transform.SetPositionAndRotation(ArrivalPoint, Quaternion.Euler(0f, ArrivalYaw, 0f));
                if (r.name == "Main Camera") r.transform.SetPositionAndRotation(ArrivalPoint + new Vector3(0f, 13f, 11f), Quaternion.Euler(50f, 180f, 0f));
            }

            // The smugglers' rowboat at the jetty head: to the manor's dock once Casimir has been met
            BoatDoor(doors, DoorBoatToManor, BoatPosition, 90f, "Zone_9_VargraveManor", ManorSpawn, "Manor", "Row the smugglers' boat to Vargrave Manor");
            Cube("Boat_Mooring_Line", doors, new Vector3(BoatPosition.x + 2.5f, 0.3f, BoatPosition.z + 0.6f), new Vector3(0.05f, 0.05f, 1.2f), M("SG_Rope"), new Vector3(-15f, 20f, 0f)).layer = 2;
            Spawn(doors, SpawnFromBoat, BoatArrival, 270f);
        }

        private static Transform Anchor(Transform parent, string name, Vector3 worldPos, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));
            return go.transform;
        }

        private static void Part(Transform parent, string name, Vector3 local, Vector3 size, Material mat, Vector3 euler = default)
        {
            GameObject go = Cube(name, parent, Vector3.zero, size, mat);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(euler);
        }

        /// <summary>
        /// Station_Pirate with the anchors of the test scene contract (Chart, Cannon/Pivot/Barrel/Muzzle, SeaWall, the three
        /// marks, ChestSpot, Spawn_UQ_Pirate) at cave scale, then <see cref="UniqueQuestsWiring"/> adds the quest exactly as
        /// in the test scene (the firing solution is solved from this geometry).
        /// </summary>
        private static PowderbeardCannon BuildStation(Scene scene, Transform lights)
        {
            var holder = new GameObject("Station_Holder");
            SceneManager.MoveGameObjectToScene(holder, scene);
            var stationGo = new GameObject(StationName);
            Transform st = stationGo.transform;
            st.SetParent(holder.transform, false);

            Anchor(st, "Spawn_UQ_Pirate", OnGround(-12f, 14.2f, 0.3f), 180f);
            Anchor(st, "ChestSpot", OnGround(ChestXZ.x, ChestXZ.y), 250f);

            // The sea wall: collapsed masonry closing the inner cave; its children are the pieces it bursts into
            Transform wall = Anchor(st, "SeaWall", new Vector3(SeaWallPosition.x, Height(SeaWallPosition.x, SeaWallPosition.z) - 0.05f, SeaWallPosition.z));
            (string m, float dz, float dy, float yaw)[] pieces =
            {
                ("SG_SeaWall_A", -1.75f, 0f, 90f), ("SG_SeaWall_B", 1.75f, 0f, 270f), ("SG_SeaWall_C", -1.3f, 1.7f, 270f), ("SG_SeaWall_D", 1.5f, 1.7f, 90f),
            };
            foreach (var p in pieces)
            {
                GameObject piece = Prop(p.m, wall, wall.position + new Vector3(0f, p.dy, p.dz), p.yaw);
                piece.name = p.m.Replace("SG_", "");
            }
            Vector3 target = WorldBounds(wall.gameObject).center;
            var blocker = new GameObject("SeaWall_Blocker");
            blocker.transform.SetParent(wall, false);
            blocker.transform.localPosition = new Vector3(0.2f, 1.8f, -0.4f);
            blocker.AddComponent<BoxCollider>().size = new Vector3(2.2f, 3.8f, 8.4f);

            // The long nine on the bluff: Cannon / Pivot (yaw) / Barrel (pitch, +Z at rest) / Muzzle.
            // At rest she points TargetYawOnSlider degrees to larboard of the wall, so the chart's numbers come out whole.
            Vector3 gun = new Vector3(CannonXZ.x, Height(CannonXZ.x, CannonXZ.y), CannonXZ.y);
            Vector3 pivotPos = gun + Vector3.up * 1.05f;
            float rest = CannonBallistics.YawTo(pivotPos, target) - TargetYawOnSlider;
            Transform cannon = Anchor(st, "Cannon", gun, rest);
            GameObject carriage = Prop("SG_Cannon_Carriage", cannon, gun, rest);
            carriage.name = "Carriage";
            Transform pivot = Anchor(cannon, "Pivot", pivotPos, rest);
            Transform barrel = Anchor(pivot, "Barrel", pivotPos, rest);
            GameObject tube = Prop("SG_Cannon_Barrel", barrel, pivotPos, rest);
            tube.name = "Tube";
            if (barrel.InverseTransformPoint(WorldBounds(tube).center).z < 0f)
            {
                Debug.LogWarning("[SmugglersGrottoSetup] barrel model points backwards; turned.");
                tube.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                carriage.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            Transform muzzle = Anchor(barrel, "Muzzle", pivotPos, rest);
            muzzle.localPosition = new Vector3(0f, 0f, 2.05f);
            var cbox = cannon.gameObject.AddComponent<BoxCollider>();
            cbox.center = new Vector3(0f, 0.75f, 0.3f);
            cbox.size = new Vector3(1.9f, 1.5f, 3.4f);

            // Landmarks, laid out from the gun so the chart's riddle works in whole hands and degrees
            Vector3 Along(float sliderYaw, float distance)
            {
                float a = (rest + sliderYaw) * Mathf.Deg2Rad;
                return new Vector3(pivotPos.x + Mathf.Sin(a) * distance, WaterY, pivotPos.z + Mathf.Cos(a) * distance);
            }
            Transform post = Anchor(st, "Mark_LeaningPost", Along(PostYawOnSlider, PostDistance));
            Prop("SG_Mooring_Post", post, post.position, 200f).name = "Post";
            Transform rock = Anchor(st, "Mark_Rock", Along(RockYawOnSlider, RockDistance));
            Prop("SG_Islet", rock, rock.position, 25f).name = "Islet";
            Transform nest = Anchor(st, "Mark_CrowsNest", Along(RockYawOnSlider, WreckDistance));
            Prop("SG_Wreck", nest, nest.position, 215f).name = "Wreck";
            SetLayer(post.gameObject, 2);
            SetLayer(rock.gameObject, 2);
            SetLayer(nest.gameObject, 2);
            Point(lights, "Wreck_Glow", nest.position + new Vector3(0f, 3f, 0f), new Color(0.55f, 0.80f, 1f), 12f, 1.2f, false);

            // Powderbeard's chart on a board by the way in, its face (-Z) toward the arriving party
            Vector3 chartPos = OnGround(ChartXZ.x, ChartXZ.y);
            Vector3 toArrival = ArrivalPoint - chartPos;
            Transform chart = Anchor(st, "Chart", chartPos, Mathf.Atan2(-toArrival.x, -toArrival.z) * Mathf.Rad2Deg);
            Part(chart, "Post_L", new Vector3(-0.85f, 0.95f, 0.05f), new Vector3(0.14f, 1.9f, 0.14f), M("SG_WoodDark"));
            Part(chart, "Post_R", new Vector3(0.85f, 0.95f, 0.05f), new Vector3(0.14f, 1.9f, 0.14f), M("SG_WoodDark"));
            Part(chart, "Board", new Vector3(0f, 1.4f, 0.05f), new Vector3(1.9f, 1.15f, 0.1f), M("SG_Wood"), new Vector3(-10f, 0f, 0f));
            Material dunMap = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/NewZones/M_Dun_Map.mat");
            Part(chart, "Chart_Parchment", new Vector3(0f, 1.42f, -0.02f), new Vector3(1.55f, 0.92f, 0.02f), dunMap != null ? dunMap : M("SG_Parchment"), new Vector3(-10f, 0f, 0f));
            Part(chart, "Chart_X", new Vector3(0.3f, 1.35f, -0.06f), new Vector3(0.16f, 0.03f, 0.01f), M("SG_ClothRed"), new Vector3(-10f, 0f, 45f));
            Part(chart, "Chart_X2", new Vector3(0.3f, 1.35f, -0.06f), new Vector3(0.16f, 0.03f, 0.01f), M("SG_ClothRed"), new Vector3(-10f, 0f, -45f));
            var chartBox = chart.gameObject.AddComponent<BoxCollider>();
            chartBox.center = new Vector3(0f, 1f, 0.05f);
            chartBox.size = new Vector3(1.95f, 2f, 0.4f);
            Lantern(chart, lights, "Chart_Lantern", chart.TransformPoint(new Vector3(1.05f, 2.0f, -0.1f)), 7f, 1.8f);

            Physics.SyncTransforms();
            UniqueQuestsWiring.All(holder.transform);

            // The station is its own root, as the contract names it
            st.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(stationGo, scene);
            Object.DestroyImmediate(holder);

            PowderbeardCannon gunComponent = cannon.GetComponent<PowderbeardCannon>();
            VerifyAim(gunComponent, post, rock, nest);
            return gunComponent;
        }

        /// <summary>Lays the gun the way the chart tells the player to (whole degrees) and logs where the ball lands.</summary>
        private static void VerifyAim(PowderbeardCannon cannon, Transform post, Transform rock, Transform nest)
        {
            if (cannon == null) { Debug.LogError("[SmugglersGrottoSetup] AIM: the wiring added no PowderbeardCannon."); return; }
            float postBearing = cannon.BearingOf(post);
            int hands = Mathf.RoundToInt((cannon.TargetYaw - postBearing) / PowderbeardCannon.HandDegrees);
            float laid = Mathf.Round(postBearing) + hands * PowderbeardCannon.HandDegrees;
            float elev = Mathf.Round(cannon.TargetElevation);
            cannon.SetAim(laid, elev);
            float miss = cannon.AimError;
            int dc = cannon.AimDc;
            Vector3 muzzle = cannon.MuzzlePosition;
            float vy = cannon.MuzzleSpeed * Mathf.Sin(elev * Mathf.Deg2Rad);
            float apex = muzzle.y + vy * vy / (2f * CannonBallistics.Gravity);
            float vyMax = cannon.MuzzleSpeed * Mathf.Sin(PowderbeardCannon.MaxElevation * Mathf.Deg2Rad);
            float apexMax = muzzle.y + vyMax * vyMax / (2f * CannonBallistics.Gravity);
            Debug.Log($"[SmugglersGrottoSetup] AIM solved {cannon.IsSolved}: target yaw {cannon.TargetYaw:F2}, elevation {cannon.TargetElevation:F0}, speed {cannon.MuzzleSpeed:F2} m/s, " +
                      $"range {CannonBallistics.FlatDistance(muzzle, cannon.TargetPoint):F1} m; post bearing {postBearing:F2}, rock {cannon.BearingOf(rock):F2}, nest {cannon.BearingOf(nest):F2}; " +
                      $"riddle = post + {hands} hands -> laid {laid:F0}/{elev:F0}: miss {miss:F2} m, DC {dc} (8 = spot on); apex {apex:F1} m (at 40 deg {apexMax:F1} m); yaw range {cannon.YawRange:F0}.");
            // one degree off either way must still be a fair shot
            foreach (float off in new[] { -1f, 1f })
            {
                cannon.SetAim(laid + off, elev);
                Debug.Log($"[SmugglersGrottoSetup] AIM {off:+0;-0} degree: miss {cannon.AimError:F2} m, DC {cannon.AimDc}");
            }
            Debug.Log("[SmugglersGrottoSetup] RIDDLE: " + cannon.BuildRiddle().Replace("\n", " | "));
            cannon.SetAim(laid, elev);
            if (cannon.AimDc != CannonBallistics.SpotOnDc) Debug.LogError("[SmugglersGrottoSetup] AIM: the chart's solution is not spot on!");
            cannon.SetAim(0f, 0f);
            EditorUtility.SetDirty(cannon);
        }

        private static void BuildLights(Scene scene, Transform lights)
        {
            // Pale daylight falling in through the cave mouth, low from the south
            var sunGo = new GameObject("Mouth_Daylight");
            sunGo.transform.SetParent(lights, false);
            sunGo.transform.rotation = Quaternion.Euler(36f, -14f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.66f, 0.80f, 1f);
            sun.intensity = 0.95f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;

            // Shafts through cracks in the rock overhead
            void Shaft(string name, Vector3 at, float angle, float intensity)
            {
                var go = new GameObject(name);
                go.transform.SetParent(lights, false);
                go.transform.position = at + Vector3.up * 17f + new Vector3(1.5f, 0f, -2f);
                go.transform.rotation = Quaternion.LookRotation(at - go.transform.position);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(0.86f, 0.93f, 1f);
                l.range = 30f;
                l.spotAngle = angle;
                l.innerSpotAngle = angle * 0.6f;
                l.intensity = intensity;
                l.shadows = LightShadows.None;
            }
            Shaft("Crack_Shaft_Beach", new Vector3(-3f, 0f, 13.5f), 34f, 9f);
            Shaft("Crack_Shaft_Bluff", new Vector3(-19.5f, 3f, -6f), 36f, 9f);
            Shaft("Crack_Shaft_Islet", new Vector3(-2f, 0f, -5f), 30f, 8f);
            Shaft("Crack_Shaft_Yard", new Vector3(-16f, 0f, -17f), 34f, 7f);

            RenderSettings.sun = sun;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.27f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.15f, 0.20f, 0.25f);
            RenderSettings.ambientGroundColor = new Color(0.09f, 0.11f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.05f, 0.09f, 0.12f);
            RenderSettings.fogDensity = 0.011f;
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name != "Main Camera") continue;
                Camera cam = r.GetComponent<Camera>();
                if (cam == null) continue;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = RenderSettings.fogColor;
            }
        }

        #endregion

        #region Walk checks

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
            Debug.Log($"[SmugglersGrottoSetup] WALK ({tag}) to {what}: {result}");
        }

        private static void CountUnreadable(string tag, Vector3 centre)
        {
            var sources = new List<NavMeshBuildSource>();
            RuntimeNavMesh.CollectSources(new Bounds(centre, new Vector3(120f, 60f, 120f)), null, sources);
            int unreadable = 0;
            foreach (NavMeshBuildSource s in sources)
                if (s.shape == NavMeshBuildSourceShape.Mesh && s.sourceObject is Mesh m && !m.isReadable) unreadable++;
            Debug.Log($"[SmugglersGrottoSetup] NavMesh ({tag}): {sources.Count} sources, {unreadable} unreadable meshes.");
        }

        private static void VerifyWalks(PowderbeardCannon cannon)
        {
            Physics.SyncTransforms();
            RuntimeNavMesh.Clear();
            Vector3 chest = OnGround(ChestXZ.x - 1.6f, ChestXZ.y);
            for (int pass = 0; pass < 2; pass++)
            {
                string tag = pass == 0 ? "wall up" : "wall down";
                if (pass == 1)
                {
                    if (cannon == null) break;
                    foreach (Collider c in cannon.Blockers) if (c != null) c.enabled = false;
                    Physics.SyncTransforms();
                    RuntimeNavMesh.Clear();
                }
                if (!RuntimeNavMesh.EnsureCovers(ArrivalPoint, chest, null)) { Debug.LogError("[SmugglersGrottoSetup] WALK: no NavMesh built."); break; }
                if (pass == 0) CountUnreadable("grotto", Vector3.zero);
                LogPath(tag, "chart", ArrivalPoint, OnGround(ChartXZ.x - 1.2f, ChartXZ.y + 1f));
                LogPath(tag, "cannon", ArrivalPoint, OnGround(CannonXZ.x - 1.6f, CannonXZ.y));
                LogPath(tag, "jetty head / boat", ArrivalPoint, BoatArrival);
                LogPath(tag, "shack door", ArrivalPoint, OnGround(ShackXZ.x + 4.2f, ShackXZ.y + 1.3f));
                LogPath(tag, "tunnel door", BoatArrival, OnGround(ExitMouth.x, ExitMouth.z + 1.2f));
                LogPath(tag, "sea wall front", ArrivalPoint, OnGround(SeaWallPosition.x - 2.6f, SeaWallPosition.z));
                LogPath(tag, "hoard chest (must not be Complete while the wall is up)", ArrivalPoint, chest);
                LogPath(tag, "lagoon (must fail)", ArrivalPoint, new Vector3(2f, -1f, -4f));
            }
            if (cannon != null)
            {
                foreach (Collider c in cannon.Blockers) if (c != null) c.enabled = true;
            }
            RuntimeNavMesh.Clear();
        }

        #endregion

        #region Blackfen Marsh: the cave mouth

        private static float RayGround(float x, float z, Transform ignore)
        {
            float best = float.MinValue;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(x, 40f, z), Vector3.down, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                if (h.collider.name == "Safety_Floor") continue;
                if (h.point.y > best) best = h.point.y;
            }
            return best == float.MinValue ? 0f : best;
        }

        private static Transform FreshRoot(Scene scene, string name)
        {
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == name) Object.DestroyImmediate(r);
            }
            Physics.SyncTransforms();
            return Root(scene, name);
        }

        private static void AddMarshEntrance()
        {
            rng = new System.Random(88);
            Scene scene = EditorSceneManager.OpenScene(MarshScenePath, OpenSceneMode.Single);
            Transform root = FreshRoot(scene, MarshRoot);
            Physics.SyncTransforms();

            float mx = MarshMouthXZ.x, mz = MarshMouthXZ.y;
            float floorY = Mathf.Min(RayGround(mx + 2.4f, mz - 0.5f, root), RayGround(mx, mz - 0.5f, root)) + 0.03f;
            root.position = new Vector3(mx, floorY, mz);

            // The lake-shore cliff with its dark mouth, facing north into the fen
            GameObject cliff = Prop("SG_Cliff_Mouth", root, root.position, 0f);
            cliff.name = "Grotto_Cliff";
            MouthColliders(cliff);
            // Shoulders running out along the palisade so the rock reads as the shore's cliff, not a lone boulder
            GameObject west = Prop("SG_Wall_C", root, new Vector3(mx - 12.5f, RayGround(mx - 12.5f, mz - 4.5f, root) - 1.2f, mz - 4.5f), 0f, new Vector3(0.75f, 0.42f, 0.7f));
            west.name = "Cliff_Shoulder_W";
            LocalBox(west, new Vector3(0f, 6f, -0.3f), new Vector3(9.8f, 15f, 4.2f));
            GameObject east = Prop("SG_Wall_A", root, new Vector3(mx + 9.6f, RayGround(mx + 9.6f, mz - 5f, root) - 1.4f, mz - 5f), 0f, new Vector3(0.5f, 0.36f, 0.6f));
            east.name = "Cliff_Shoulder_E";
            LocalBox(east, new Vector3(0f, 6f, -0.3f), new Vector3(9.8f, 15f, 4.2f));

            // What the smugglers dropped by the mouth
            Transform dress = Group("Entrance_Dressing", root);
            Pack("Barrel", dress, new Vector3(mx + 4.6f, RayGround(mx + 4.6f, mz + 3.6f, root), mz + 3.6f), 20f, 0.55f);
            Pack("Box_1", dress, new Vector3(mx + 5.7f, RayGround(mx + 5.7f, mz + 4.3f, root), mz + 4.3f), 40f, 0.5f);
            Pack("Rock_1", dress, new Vector3(mx - 4.6f, RayGround(mx - 4.6f, mz + 4.2f, root) - 0.2f, mz + 4.2f), 60f, 0.35f, false, M("SG_Rock"));
            Pack("Rock_2", dress, new Vector3(mx + 3.4f, RayGround(mx + 3.4f, mz + 5.2f, root) - 0.1f, mz + 5.2f), 10f, 0.2f, false, M("SG_RockDark"));
            Point(root, "Mouth_Lantern_Light", root.position + new Vector3(-2.2f, 3.0f, 1.7f), Lamp, 9f, 2.2f, true);
            Point(root, "Mouth_Cold_Glow", root.position + new Vector3(0f, 1.8f, -1.2f), new Color(0.45f, 0.8f, 0.95f), 6f, 1.2f, false);

            WalkDoor(root, MarshDoor, root.position + new Vector3(0f, 1.6f, -1.6f), 180f, new Vector3(5.6f, 3.2f, 1.6f),
                MapExpansionZones.GrottoScene, SpawnFromMarsh, "SmugglersGrotto", "Climb down into Smugglers' Grotto", new Vector3(0f, 5.2f, -4.4f));

            float ax = MarshArrivalXZ.x, az = MarshArrivalXZ.y;
            Spawn(root, MarshSpawn, new Vector3(ax, RayGround(ax, az, root) + 0.5f, az), 20f);

            Physics.SyncTransforms();
            RuntimeNavMesh.Clear();
            Vector3 arrival = new Vector3(ax, RayGround(ax, az, root), az);
            Vector3 forest = new Vector3(1.65f, 0.2f, -39f);
            if (RuntimeNavMesh.EnsureCovers(arrival, forest, null))
            {
                CountUnreadable("marsh", arrival);
                LogPath("marsh", "the forest gate's arrival", arrival, forest);
                LogPath("marsh", "the cave mouth door", forest, root.position + new Vector3(0f, 0f, -1.2f));
                LogPath("marsh", "the ferry landing", arrival, new Vector3(9.6f, 0.6f, -14.2f));
            }
            RuntimeNavMesh.Clear();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SmugglersGrottoSetup] Marsh: {MarshRoot} at {root.position}, door {root.Find(MarshDoor).position}, arrival {root.Find(MarshSpawn).position}");
        }

        #endregion

        #region Vargrave Manor: the rowboat at the dock

        private static void AddManorLanding()
        {
            Scene scene = EditorSceneManager.OpenScene(ManorScenePath, OpenSceneMode.Single);
            Transform root = FreshRoot(scene, ManorRoot);
            root.position = ManorBoatPosition;

            BoatDoor(root, ManorDoor, ManorBoatPosition, 0f, MapExpansionZones.GrottoScene, SpawnFromBoat, "SmugglersGrotto", "Row the smugglers' boat to Smugglers' Grotto");
            Cube("Boat_Mooring_Line", root, ManorBoatPosition + new Vector3(0.75f, 0.75f, 1.9f), new Vector3(0.05f, 0.05f, 1.2f), M("SG_Rope"), new Vector3(-25f, 80f, 0f)).layer = 2;
            Spawn(root, ManorSpawn, ManorArrival, 0f);

            Physics.SyncTransforms();
            RuntimeNavMesh.Clear();
            Vector3 fromMarsh = new Vector3(17.4f, 0.3f, -32.8f);
            if (RuntimeNavMesh.EnsureCovers(ManorArrival, fromMarsh, null))
            {
                LogPath("manor", "the ferry's arrival", ManorArrival, fromMarsh);
                LogPath("manor", "the front door", ManorArrival, new Vector3(17.4f, 0.1f, -3f));
            }
            RuntimeNavMesh.Clear();
            foreach (Collider c in Physics.OverlapBox(ManorBoatPosition + Vector3.up * 0.4f, new Vector3(0.95f, 0.65f, 2.45f)))
            {
                if (!c.transform.IsChildOf(root)) Debug.Log("[SmugglersGrottoSetup] Manor: boat box overlaps " + c.name + " (layer " + c.gameObject.layer + ")");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[SmugglersGrottoSetup] Manor: {ManorRoot} boat door at {ManorBoatPosition}, arrival {ManorArrival}");
        }

        #endregion

        #region Review shots

        public static void CaptureShots()
        {
            System.IO.Directory.CreateDirectory(ShotFolder);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Shot("g01_overview_from_mouth", new Vector3(-1f, 0f, -1f), 52f, 0f, 62f, 50f);
            Shot("g02_overview_high", new Vector3(0f, 0f, -1f), 78f, 0f, 70f, 50f);
            Shot("g03_arrival", ArrivalPoint + Vector3.up, 42f, 180f, 20f, 50f);
            Shot("g04_arrival_game_camera_north", ArrivalPoint + Vector3.up, 50f, 0f, 20f, 50f);
            Shot("g05_tunnel_door", new Vector3(ExitMouth.x, 2.5f, ExitMouth.z - 1f), 18f, 0f, 15f, 50f);
            Shot("g06_chart", OnGround(ChartXZ.x, ChartXZ.y, 1.2f), 22f, 135f, 8f, 45f);
            Shot("g07_bluff_cannon", OnGround(CannonXZ.x, CannonXZ.y, 1f), 30f, 310f, 9f, 50f);
            Shot("g08_cannon_view_to_wall", OnGround(CannonXZ.x, CannonXZ.y, 2f), 22f, 55f, 12f, 55f);
            Shot("g09_bluff_ramp", new Vector3(-21f, 1.5f, 3f), 35f, 200f, 18f, 50f);
            Shot("g10_sea_wall", new Vector3(SeaWallPosition.x, 1.5f, SeaWallPosition.z), 25f, 90f, 13f, 50f);
            Shot("g11_inner_cave", OnGround(ChestXZ.x, ChestXZ.y, 1f), 50f, 60f, 13f, 50f);
            Shot("g12_lagoon_marks", new Vector3(0f, 0f, -3f), 30f, 60f, 34f, 50f);
            Shot("g13_wreck", new Vector3(11f, 3f, -4f), 20f, 30f, 20f, 50f);
            Shot("g14_post", new Vector3(-7.5f, 1.5f, 3f), 25f, 120f, 10f, 50f);
            Shot("g15_jetty_boat", new Vector3(-4f, 0.5f, -17.5f), 35f, 20f, 14f, 50f);
            Shot("g16_boat_close", BoatPosition + Vector3.up * 0.5f, 28f, 330f, 7f, 50f);
            Shot("g17_shack_yard", new Vector3(-17f, 1f, -17.5f), 35f, 250f, 15f, 50f);
            Shot("g18_shack_game_camera", new Vector3(-16f, 1f, -17f), 50f, 0f, 20f, 50f);
            Shot("g19_north_beach", new Vector3(0f, 1f, 13f), 45f, 0f, 24f, 50f);
            Shot("g20_mouth_from_inside", new Vector3(4f, 1f, -20f), 12f, 170f, 26f, 55f);
            Bright();
            Ortho("g00_top_bright", new Vector3(0f, 80f, -2f), 34f);

            EditorSceneManager.OpenScene(MarshScenePath, OpenSceneMode.Single);
            GameObject entrance = GameObject.Find(MarshRoot);
            if (entrance != null)
            {
                Vector3 p = entrance.transform.position;
                Shot("m01_entrance_from_north", p + new Vector3(0f, 2f, 0f), 22f, 180f, 22f, 50f);
                Shot("m02_entrance_from_ne", p + new Vector3(0f, 2f, 0f), 30f, 215f, 26f, 50f);
                Shot("m03_entrance_game_camera", p + new Vector3(0f, 1f, 4f), 50f, 0f, 20f, 50f);
                Shot("m04_arrival", p + new Vector3(0.6f, 1f, 5.4f), 35f, 150f, 14f, 50f);
                Shot("m05_from_forest_gate", new Vector3(-8f, 2f, -34f), 25f, 255f, 22f, 50f);
                Bright();
                Shot("m06_entrance_bright", p + new Vector3(0f, 2f, 0f), 30f, 195f, 30f, 50f);
                Ortho("m00_top_bright", new Vector3(p.x + 6f, 60f, p.z + 6f), 20f);
            }

            EditorSceneManager.OpenScene(ManorScenePath, OpenSceneMode.Single);
            Shot("v01_dock_boat", ManorBoatPosition + new Vector3(1f, 1f, 0f), 30f, 60f, 11f, 50f);
            Shot("v02_dock_from_shore", new Vector3(17.4f, 1f, -32f), 35f, 180f, 14f, 50f);
            Shot("v03_dock_game_camera", ManorArrival + Vector3.up, 50f, 0f, 18f, 50f);
            Bright();
            Ortho("v00_dock_top_bright", new Vector3(17f, 40f, -32f), 9f);
            Debug.Log("[SmugglersGrottoSetup] Shots written to " + ShotFolder);
        }

        private static void Bright()
        {
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white * 0.85f;
        }

        private static void Ortho(string name, Vector3 from, float halfSize)
        {
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = halfSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.farClipPlane = 200f;
            go.transform.SetPositionAndRotation(from, Quaternion.Euler(90f, 0f, 0f));
            Render(cam, name, 1400, 1400);
            Object.DestroyImmediate(go);
        }

        private static void Shot(string name, Vector3 look, float pitch, float yaw, float distance, float fov)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 400f;
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(look - rot * Vector3.forward * distance, rot);
            Render(cam, name, 1600, 900);
            Object.DestroyImmediate(go);
        }

        private static void Render(Camera cam, string name, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotFolder, name + ".png"), tex.EncodeToPNG());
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
