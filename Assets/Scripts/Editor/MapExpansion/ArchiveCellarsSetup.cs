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
    /// One-off setup of the Archive Cellars (map expansion, 2026-12-03). Batch only, not in any menu:
    /// <c>-executeMethod CastleOfTheD20.Editor.ArchiveCellarsSetup.BatchSetup</c> (and <c>BatchShots</c>).
    /// <list type="bullet">
    /// <item>Imports the Blender props (BlenderSources/MapExpansion/ArchiveCellars_build.py) onto
    /// CastleOfDice/Village Triplanar materials.</item>
    /// <item>Creates <c>Zone_15_ArchiveCellars</c> from the Great Hall's framework: a 30 x 30 m stone cellar under the
    /// Grand Archives with blind arcades, fallen shelves, book chests, the cauldron, glowing mushrooms and
    /// <c>Station_Warlock</c> (anchors of UNIQUE_QUESTS_DESIGN.md, wired by <see cref="UniqueQuestsWiring"/>). The
    /// south-centre 12 x 12 m (x -6..6, z -13.5..-1.5) is left free of props. An existing scene is only rebuilt with
    /// <c>-forceCellarsRebuild</c>.</item>
    /// <item>Adds the stair head to the Grand Archives as one root <c>Archive_Cellars_Entrance</c> against the south
    /// wall; nothing else in the library is touched.</item>
    /// </list>
    /// </summary>
    public static class ArchiveCellarsSetup
    {
        public const string ScenePath = "Assets/Scenes/Zone_15_ArchiveCellars.unity";
        public const string SceneName = "Zone_15_ArchiveCellars";
        public const string LibraryScenePath = "Assets/Scenes/Zone_4_Library.unity";
        public const string LibrarySceneName = "Zone_4_Library";
        public const string ModelFolder = "Assets/Models/MapExpansion/ArchiveCellars";
        public const string MaterialFolder = "Assets/Materials/MapExpansion/ArchiveCellars";
        public const string FrameworkScenePath = "Assets/Scenes/Zone_5_CastleHall.unity";
        public const string ForceFlag = "-forceCellarsRebuild";
        public const string ShotFolder = @"D:\Unity\_shots\2026-12-03_map-expansion\ArchiveCellars";
        private const string DetailDir = "Assets/Materials/VillageStyle/Textures/VS_Detail_";
        private const string ShaderName = "CastleOfDice/Village Triplanar";

        private static readonly string[] FrameworkRoots = { "Main Camera", "EventSystem", "Managers", "PlayerHero" };

        public const string StationName = "Station_Warlock";
        public const string CellarDoorName = "Door_Cellars_To_Library";
        public const string CellarSpawnName = "Spawn_Cellars_From_Library";
        public const string LibraryRootName = "Archive_Cellars_Entrance";
        public const string LibraryDoorName = "Door_Library_To_Cellars";
        public const string LibrarySpawnName = "Spawn_Library_From_Cellars";

        /// <summary>Cellar interior: x, z -15..15, walls 7 m.</summary>
        public const float Half = 15f, WallHeight = 7f;
        public static readonly Vector3 ArrivalPoint = new Vector3(0f, 0.5f, -11.5f);
        public static readonly Vector3 StationPosition = new Vector3(0f, 0f, 3f);
        public static readonly Vector3 CauldronPosition = new Vector3(0f, 0f, 0f);

        /// <summary>Grand Archives: the stair head stands against the south wall, east of the wall shelves, facing north.</summary>
        public static readonly Vector3 LibraryEntrancePosition = new Vector3(25f, 0f, -41f);
        public static readonly Vector3 LibraryArrivalPoint = new Vector3(25f, 0.5f, -34.5f);

        private static bool HasArg(string flag) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), flag) >= 0;

        public static void BatchSetup()
        {
            bool ok = true;
            try
            {
                SetupMaterials();
                ImportModels();
                if (HasArg(ForceFlag) || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) BuildScene();
                else Debug.Log("[ArchiveCellarsSetup] The cellar scene exists; left as it is (use " + ForceFlag + " to rebuild).");
                AddLibraryEntrance();
                AddToBuildSettings();
                AssetDatabase.SaveAssets();
                Debug.Log("[ArchiveCellarsSetup] Done.");
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                ok = false;
            }
            EditorApplication.Exit(ok ? 0 : 1);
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
            EnsureFolder(MaterialFolder);
            mats = new Dictionary<string, Material>();
            void Add(string n, string detail, Color c, float tile, float contrast = 1f, float smooth = 0.06f, float glow = 0f, bool grain = false)
                => mats[n] = Mat(n, detail, c, tile, contrast, smooth, glow, grain);

            // The room
            Add("AC_Floor", "Floor", new Color(0.36f, 0.36f, 0.42f), 2f, 1.1f);
            Add("AC_Wall", "Brick", new Color(0.38f, 0.38f, 0.45f), 2.4f, 1.1f);
            // Blender props (names as in ArchiveCellars_build.py)
            Add("AC_Stone", "Plaster", new Color(0.44f, 0.44f, 0.50f), 1.6f, 1.1f);
            Add("AC_StoneDark", "Plaster", new Color(0.28f, 0.28f, 0.34f), 1.6f, 1.2f);
            Add("AC_StoneTrim", "Plaster", new Color(0.58f, 0.57f, 0.60f), 1.4f, 1.0f);
            Add("AC_RuneViolet", "Crystal", new Color(0.66f, 0.36f, 1f), 0.6f, 0.6f, 0.2f, 1.8f);
            Add("AC_Crystal", "Crystal", new Color(0.60f, 0.32f, 0.95f), 0.5f, 0.8f, 0.5f, 1.2f);
            Add("AC_Wood", "Wood", new Color(0.30f, 0.21f, 0.14f), 0.7f, 1.1f, 0.06f, 0f, true);
            Add("AC_WoodLight", "Wood", new Color(0.46f, 0.33f, 0.21f), 0.7f, 1f, 0.06f, 0f, true);
            Add("AC_Iron", "Iron", new Color(0.20f, 0.20f, 0.24f), 0.4f, 1f, 0.35f);
            Add("AC_BookRed", "Plaster", new Color(0.50f, 0.14f, 0.14f), 0.4f, 0.9f);
            Add("AC_BookBlue", "Plaster", new Color(0.17f, 0.25f, 0.48f), 0.4f, 0.9f);
            Add("AC_BookGreen", "Plaster", new Color(0.18f, 0.38f, 0.24f), 0.4f, 0.9f);
            Add("AC_BookBrown", "Plaster", new Color(0.40f, 0.27f, 0.15f), 0.4f, 0.9f);
            Add("AC_Page", "Plaster", new Color(0.82f, 0.76f, 0.60f), 0.4f, 0.7f);
            Add("AC_Mould", "Ground", new Color(0.36f, 0.48f, 0.34f), 0.8f, 1.2f);
            Add("AC_Brew", "Water", new Color(0.66f, 0.30f, 1f), 0.6f, 0.6f, 0.5f, 1.8f);
            Add("AC_MushCap", "Plaster", new Color(0.30f, 0.90f, 0.85f), 0.5f, 0.6f, 0.2f, 1.5f);
            Add("AC_MushStem", "Plaster", new Color(0.74f, 0.82f, 0.78f), 0.5f, 0.8f, 0.1f, 0.25f);
            Add("AC_Void", "Plaster", new Color(0.03f, 0.03f, 0.04f), 1f, 0.3f);
            Add("AC_Ember", "Lava", new Color(1f, 0.45f, 0.12f), 0.4f, 0.6f, 0.1f, 2f);
            Add("AC_Wax", "Plaster", new Color(0.90f, 0.86f, 0.72f), 0.4f, 0.7f, 0.1f, 0.2f);
            Add("AC_Flame", "Plaster", new Color(1f, 0.74f, 0.32f), 0.4f, 0.5f, 0.1f, 2.6f);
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
                importer.isReadable = false; // only box colliders stand in for these props
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (var pair in mats)
                {
                    if (pair.Value != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
                }
                importer.SaveAndReimport();
            }
        }

        private static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + name + ".fbx");
        private static GameObject PackPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/" + name + ".prefab");

        #endregion

        #region Building blocks

        private enum Col { None, Box }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform Root(Scene scene, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Disc(string name, Transform parent, Vector3 pos, float radius, float height, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.layer = 2;
            return go;
        }

        private static GameObject Blocker(Transform parent, string name, Vector3 localCentre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCentre;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// <summary>A box collider around the object's meshes, in its own space (so it also fits turned props).</summary>
        private static void AddLocalBox(GameObject go, float shrinkXZ = 1f)
        {
            bool has = false;
            Bounds local = new Bounds();
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = go.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!has) { local = new Bounds(p, Vector3.zero); has = true; }
                    else local.Encapsulate(p);
                }
            }
            if (!has) return;
            var box = go.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = new Vector3(local.size.x * shrinkXZ, local.size.y, local.size.z * shrinkXZ);
        }

        /// <summary>One of this area's Blender props, origin on the floor.</summary>
        private static GameObject Prop(string model, Transform parent, float x, float z, float yaw, Col col = Col.Box, float scale = 1f, float shrink = 1f)
        {
            GameObject source = Model(model);
            if (source == null) throw new System.Exception("Model missing: " + model);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.name = model;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 0f, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (col == Col.Box) AddLocalBox(go, shrink);
            return go;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(false);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>A LowPolyVillageAll prefab scaled to a height and set on the floor; its unreadable UCX hull is switched off.</summary>
        private static GameObject Pack(string prefab, Transform parent, float x, float z, float yaw, float height, Col col = Col.Box, Material over = null)
        {
            GameObject source = PackPrefab(prefab);
            if (source == null) { Debug.LogWarning("[ArchiveCellarsSetup] Pack prefab missing: " + prefab); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            go.name = prefab;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 0f, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * go.transform.rotation;
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                if (child != go.transform && child.name.StartsWith("UCX_")) child.gameObject.SetActive(false);
            }
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Bounds b = WorldBounds(go);
            if (b.size.y > 0.01f) go.transform.localScale *= height / b.size.y;
            b = WorldBounds(go);
            go.transform.position += Vector3.up * (0f - b.min.y);
            if (over != null)
            {
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(false))
                {
                    Material[] slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = over;
                    r.sharedMaterials = slots;
                }
            }
            if (col == Col.Box) AddLocalBox(go, 0.85f);
            return go;
        }

        private static Light Point(Transform parent, string name, Vector3 pos, Color color, float range, float intensity, bool flicker = false)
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
            if (flicker) go.AddComponent<LightFlicker>().Amount = 0.1f;
            return l;
        }

        #endregion

        #region The cellar scene

        private static readonly Color Violet = new Color(0.68f, 0.36f, 1f);
        private static readonly Color Candle = new Color(1f, 0.72f, 0.40f);
        private static readonly Color Teal = new Color(0.35f, 0.95f, 0.85f);

        private static void BuildScene()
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

            Transform arch = Root(scene, "Cellar_Architecture");
            Transform props = Root(scene, "Cellar_Props");
            Transform lights = Root(scene, "Cellar_Lights");
            BuildArchitecture(arch);
            BuildProps(props);
            BuildStation(scene);
            BuildLights(scene, lights);
            BuildSpawnsAndExit(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[ArchiveCellarsSetup] Built " + ScenePath);
        }

        private static void BuildArchitecture(Transform arch)
        {
            Material floor = M("AC_Floor"), wall = M("AC_Wall"), trim = M("AC_StoneTrim"), dark = M("AC_StoneDark");
            float h = WallHeight;

            // Floor in nine slabs (each takes its own nearest lights), a safety floor far below
            float[] edges = { -16f, -5f, 5f, 16f };
            Transform floors = Group("Floor", arch);
            for (int ix = 0; ix < 3; ix++)
            {
                for (int iz = 0; iz < 3; iz++)
                {
                    float x0 = edges[ix], x1 = edges[ix + 1], z0 = edges[iz], z1 = edges[iz + 1];
                    Cube("Floor_" + ix + "_" + iz, floors, new Vector3((x0 + x1) / 2f, -0.5f, (z0 + z1) / 2f), new Vector3(x1 - x0, 1f, z1 - z0), floor);
                }
            }
            Cube("Floor_Stair_Foot", floors, new Vector3(0f, -0.5f, -17.5f), new Vector3(4f, 1f, 3f), floor);
            var safety = new GameObject("Safety_Floor");
            safety.transform.SetParent(arch, false);
            safety.transform.localPosition = new Vector3(0f, -4f, 0f);
            safety.AddComponent<BoxCollider>().size = new Vector3(60f, 1f, 60f);

            // Walls in bays of 7.5 m
            Transform walls = Group("Walls", arch);
            for (int i = 0; i < 4; i++)
            {
                float c = -11.25f + 7.5f * i;
                Cube("Wall_North_" + i, walls, new Vector3(c, h / 2f, Half + 0.5f), new Vector3(7.5f, h, 1f), wall);
                Cube("Wall_West_" + i, walls, new Vector3(-Half - 0.5f, h / 2f, c), new Vector3(1f, h, 7.5f), wall);
                Cube("Wall_East_" + i, walls, new Vector3(Half + 0.5f, h / 2f, c), new Vector3(1f, h, 7.5f), wall);
            }
            foreach (float cx in new[] { -16f, 16f, })
            {
                foreach (float cz in new[] { -16f, 16f }) Cube("Wall_Corner", walls, new Vector3(cx * 0.96875f, h / 2f, cz * 0.96875f), new Vector3(1f, h, 1f), wall);
            }
            // South wall around the 4 m stair opening
            for (int s = -1; s <= 1; s += 2)
            {
                Cube("Wall_South_Outer", walls, new Vector3(s * 11.75f, h / 2f, -Half - 0.5f), new Vector3(6.5f, h, 1f), wall);
                Cube("Wall_South_Inner", walls, new Vector3(s * 5.25f, h / 2f, -Half - 0.5f), new Vector3(6.5f, h, 1f), wall);
            }
            Cube("Wall_South_Lintel", walls, new Vector3(0f, 5.8f, -Half - 0.5f), new Vector3(4f, 2.4f, 1f), wall);
            Cube("Stair_Arch_Trim", walls, new Vector3(0f, 4.45f, -Half + 0.05f), new Vector3(4.6f, 0.4f, 0.3f), trim, false);
            for (int s = -1; s <= 1; s += 2)
            {
                Cube("Stair_Jamb", walls, new Vector3(s * 2.15f, 2.125f, -Half + 0.05f), new Vector3(0.4f, 4.25f, 0.3f), trim, false);
            }

            // Stairs up to the Grand Archives: stone steps climbing south into a dark well
            Transform stairs = Group("Stairs_Up", arch);
            for (int i = 0; i < 7; i++)
            {
                float y = 0.22f * (i + 1);
                Cube("Step_" + i, stairs, new Vector3(0f, y / 2f, -Half - 0.25f - 0.5f * i), new Vector3(3.8f, y, 0.5f), i % 2 == 0 ? trim : dark, false);
            }
            Cube("Stair_Well_Dark", stairs, new Vector3(0f, 3f, -Half - 3.7f), new Vector3(4.2f, 6f, 0.2f), M("AC_Void"), false);
            Cube("Stair_Well_Roof", stairs, new Vector3(0f, 4.7f, -Half - 2.4f), new Vector3(4.2f, 0.2f, 2.8f), M("AC_Void"), false);
            for (int s = -1; s <= 1; s += 2)
            {
                Cube("Stair_Cheek", stairs, new Vector3(s * 2.3f, h / 2f, -Half - 2.4f), new Vector3(0.6f, h, 2.8f), wall);
            }

            // Blind arcades along the walls give the vaulted look; pillars with broken ribs carry what is left of the vault
            Transform arcades = Group("Arcades", arch);
            foreach (float c in new[] { -11.25f, -3.75f, 3.75f, 11.25f })
            {
                Arcade(arcades, c, Half, 180f);
                Arcade(arcades, -Half, c, 90f);
                Arcade(arcades, Half, c, -90f);
            }
            Arcade(arcades, -9f, -Half, 0f);
            Arcade(arcades, 9f, -Half, 0f);

            Transform pillars = Group("Pillars", arch);
            foreach (Vector2 p in new[] { new Vector2(-8.5f, -8.5f), new Vector2(8.5f, -8.5f), new Vector2(-8.5f, 8.5f), new Vector2(8.5f, 8.5f) })
            {
                GameObject pillar = Prop("Cellar_Pillar", pillars, p.x, p.y, 0f, Col.None);
                var box = pillar.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 2.5f, 0f);
                box.size = new Vector3(1.35f, 5f, 1.35f);
            }
        }

        private static void Arcade(Transform parent, float x, float z, float yaw)
        {
            GameObject a = Prop("Wall_Arcade", parent, x, z, yaw, Col.None);
            // only the two pilasters stand in the way
            for (int s = -1; s <= 1; s += 2) Blocker(a.transform, "Pilaster", new Vector3(s * 2.65f, 1.7f, 0.25f), new Vector3(0.9f, 3.4f, 0.5f));
        }

        private static void BuildProps(Transform props)
        {
            // Standing shelves in the wall bays
            Transform shelves = Group("Shelves", props);
            Prop("Bookshelf_Ruined", shelves, -11.25f, 14.62f, 180f);
            Prop("Bookshelf_Ruined", shelves, 11.25f, 14.62f, 180f);
            Prop("Bookshelf_Ruined", shelves, -14.62f, 3.75f, 90f);
            Prop("Bookshelf_Ruined", shelves, -14.62f, 11.25f, 90f);
            Prop("Bookshelf_Ruined", shelves, -14.62f, -3.75f, 90f);
            Prop("Bookshelf_Ruined", shelves, 14.62f, -11.25f, -90f);
            Prop("Bookshelf_Ruined", shelves, 14.62f, 3.75f, -90f);
            Prop("Bookshelf_Ruined", shelves, 14.62f, -3.75f, -90f);
            Prop("Bookshelf_Ruined", shelves, -9f, -14.62f, 0f);
            // Fallen ones with their books spilled (the collider is the shelf, not the spill)
            Prop("Bookshelf_Toppled", shelves, -10.6f, -2.6f, 100f, Col.Box, 1f, 0.62f);
            Prop("Bookshelf_Toppled", shelves, 11.2f, 0.4f, 15f, Col.Box, 1f, 0.62f);
            Prop("Bookshelf_Toppled", shelves, 9.6f, -12.2f, -80f, Col.Box, 1f, 0.62f);

            // Iron-bound book chests
            Transform chests = Group("Book_Chests", props);
            Prop("Book_Chest", chests, -12.6f, 8.9f, 110f);
            Prop("Book_Chest", chests, -11.6f, 12.4f, 165f);
            Prop("Book_Chest_Open", chests, -12.3f, 6.6f, 80f, Col.Box, 1f, 0.6f);
            Prop("Book_Chest_Open", chests, 11.7f, 12.2f, -155f, Col.Box, 1f, 0.6f);
            Prop("Book_Chest", chests, 13.3f, 8.3f, -90f);
            Prop("Book_Chest", chests, 3.75f, 13.9f, 180f);
            Prop("Book_Chest_Open", chests, -3.75f, 13.6f, 172f, Col.Box, 1f, 0.6f);
            Prop("Book_Chest", chests, 12.9f, -6.2f, -80f);
            Prop("Book_Chest", chests, 12.7f, -8.1f, -105f);
            GameObject stacked = Prop("Book_Chest", chests, 12.95f, -7.1f, -84f, Col.None, 0.85f);
            stacked.transform.position += Vector3.up * 1.04f;

            // Mouldy book piles
            Transform piles = Group("Book_Piles", props);
            Prop("Book_Pile_A", piles, -13.3f, -6.9f, 20f, Col.Box, 1f, 0.6f);
            Prop("Book_Pile_B", piles, -12.9f, 1.3f, 60f, Col.None);
            Prop("Book_Pile_A", piles, 13.5f, -2.3f, 140f, Col.Box, 1f, 0.6f);
            Prop("Book_Pile_B", piles, 7.3f, 13.3f, 10f, Col.None);
            Prop("Book_Pile_A", piles, -7.4f, 13.6f, 250f, Col.Box, 1f, 0.6f);
            Prop("Book_Pile_B", piles, 12.9f, 5.9f, 200f, Col.None);
            Prop("Book_Pile_A", piles, -6.9f, -13.9f, 300f, Col.Box, 1f, 0.6f);
            Prop("Book_Pile_B", piles, 6.9f, -14.0f, 90f, Col.None);
            Prop("Book_Pile_A", piles, 0.9f, 14.1f, 70f, Col.Box, 1f, 0.6f);
            Prop("Book_Pile_B", piles, -9.8f, 5.6f, 130f, Col.None);

            // The cauldron in the middle
            GameObject cauldron = Prop("Pact_Cauldron", props, CauldronPosition.x, CauldronPosition.z, 25f, Col.None);
            var cb = cauldron.AddComponent<BoxCollider>();
            cb.center = new Vector3(0f, 0.8f, 0f);
            cb.size = new Vector3(2.5f, 1.6f, 2.5f);

            // Glowing mushrooms in the damp corners
            Transform shrooms = Group("Mushrooms", props);
            Prop("Glow_Mushrooms_A", shrooms, -13.4f, -13.3f, 30f, Col.None, 1.25f);
            Prop("Glow_Mushrooms_B", shrooms, -11.9f, -14.1f, 200f, Col.None, 1.0f);
            Prop("Glow_Mushrooms_B", shrooms, -14.1f, -11.4f, 80f, Col.None, 0.9f);
            Prop("Glow_Mushrooms_B", shrooms, 13.3f, -13.6f, 10f, Col.None, 1.25f);
            Prop("Glow_Mushrooms_A", shrooms, 14.0f, -9.3f, 100f, Col.None, 0.8f);
            Prop("Glow_Mushrooms_A", shrooms, -13.7f, 13.8f, 140f, Col.None, 1.2f);
            Prop("Glow_Mushrooms_B", shrooms, -13.9f, 9.9f, 0f, Col.None, 0.8f);
            Prop("Glow_Mushrooms_B", shrooms, 13.8f, 13.7f, 260f, Col.None, 1.3f);
            Prop("Glow_Mushrooms_A", shrooms, 14.0f, 10.9f, 60f, Col.None, 0.9f);
            Prop("Glow_Mushrooms_A", shrooms, 8.9f, 9.8f, 220f, Col.None, 0.6f);
            Prop("Glow_Mushrooms_B", shrooms, -9.1f, -9.7f, 300f, Col.None, 0.6f);

            // Candles
            Transform candles = Group("Candles", props);
            foreach (Vector2 p in new[] { new Vector2(-2.9f, -14.3f), new Vector2(2.9f, -14.3f), new Vector2(-2.5f, 13.9f), new Vector2(2.4f, 12.3f),
                         new Vector2(-10.9f, 10.3f), new Vector2(11.7f, -4.6f), new Vector2(-7.1f, 4.2f), new Vector2(7.1f, 4.2f), new Vector2(-10.2f, -6.3f) })
            {
                Prop("Candle_Cluster", candles, p.x, p.y, p.x * 37f, Col.None);
            }

            // From the pack: rubble, barrels, crystals
            Transform pack = Group("Pack_Props", props);
            Pack("Barrel", pack, -13.6f, -9.2f, 10f, 1.3f);
            Pack("Barrel", pack, 13.7f, 6.9f, 70f, 1.3f);
            Pack("Box_2", pack, 6.6f, 14.0f, 15f, 1.0f);
            Pack("Pillar_ruined_1", pack, 6.6f, -13.2f, 30f, 2.3f);
            Pack("Pillar_ruined_2", pack, -6.4f, 11.6f, -20f, 1.9f);
            Pack("Rock_3", pack, -14.0f, -0.6f, 40f, 0.6f, Col.None);
            Pack("Rock_4", pack, 13.9f, 1.9f, 160f, 0.5f, Col.None);
            Pack("Rock_1", pack, 4.9f, -14.3f, 80f, 0.45f, Col.None);
            Pack("Crystal_2", pack, -1.5f, 14.3f, 15f, 1.3f, Col.None, M("AC_Crystal"));
            Pack("Crystal_4", pack, 5.6f, 14.2f, -30f, 1.1f, Col.None, M("AC_Crystal"));
            Pack("Crystal_3", pack, -14.2f, 7.6f, 60f, 1.0f, Col.None, M("AC_Crystal"));
            Pack("Crystal_5", pack, 14.2f, -0.6f, 200f, 0.9f, Col.None, M("AC_Crystal"));
        }

        /// <summary>
        /// Station_Warlock with the anchors of the test scene contract (Sigil_1..3, ChestSpot, Spawn_UQ_Warlock), the
        /// sigils being this area's ruined seal stones. <see cref="UniqueQuestsWiring"/> then adds the quest exactly
        /// as in the test scene.
        /// </summary>
        private static void BuildStation(Scene scene)
        {
            var holder = new GameObject("Station_Holder");
            SceneManager.MoveGameObjectToScene(holder, scene);
            Transform st = new GameObject(StationName).transform;
            st.SetParent(holder.transform, false);
            st.position = StationPosition;

            Group("Spawn_UQ_Warlock", st).localPosition = new Vector3(0f, 0.1f, -8f);
            Group("ChestSpot", st).localPosition = new Vector3(0f, 0f, 3f);

            // The summoning circle where the hoard appears
            Disc("Circle_Rim", st, new Vector3(0f, 0.015f, 3f), 2.9f, 0.03f, M("AC_RuneViolet"));
            Disc("Circle_Stone", st, new Vector3(0f, 0.025f, 3f), 2.65f, 0.03f, M("AC_StoneDark"));
            Disc("Circle_Inner", st, new Vector3(0f, 0.035f, 3f), 0.9f, 0.03f, M("AC_RuneViolet"));
            Disc("Circle_Core", st, new Vector3(0f, 0.045f, 3f), 0.75f, 0.03f, M("AC_StoneDark"));
            Point(st, "Circle_Glow", new Vector3(0f, 1.5f, 3f), Violet, 7f, 1.3f);

            Vector3[] sigils = { new Vector3(0f, 0f, 7f), new Vector3(-4.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f) };
            float[] yaws = { 180f, 135f, -135f }; // carved faces turned to the circle and the stairs
            for (int i = 0; i < 3; i++)
            {
                Transform s = Group("Sigil_" + (i + 1), st);
                s.localPosition = sigils[i];
                GameObject stone = Prop("Seal_Stone_" + (i + 1), s, 0f, 0f, 0f, Col.None);
                stone.transform.localPosition = Vector3.zero;
                stone.transform.localRotation = Quaternion.Euler(0f, yaws[i], 0f);
                Blocker(s, "Sigil_Collider", new Vector3(0f, 1.4f, 0f), new Vector3(2.3f, 2.8f, 2.3f));
                Point(s, "Sigil_Glow", new Vector3(0f, 1.6f, 0f) + Quaternion.Euler(0f, yaws[i], 0f) * new Vector3(0f, 0f, 1.3f), Violet, 5.5f, 1.5f);
            }

            Physics.SyncTransforms();
            UniqueQuestsWiring.All(holder.transform);

            st.SetParent(null, true);
            Object.DestroyImmediate(holder);

            WarlockCircle circle = st.GetComponent<WarlockCircle>();
            if (circle == null || circle.Chest == null) throw new System.Exception("The warlock's wiring did not attach (WarlockCircle or its chest missing).");
            WarlockSigil[] wired = st.GetComponentsInChildren<WarlockSigil>(true);
            if (wired.Length != 3) throw new System.Exception("The warlock's wiring found " + wired.Length + " sigils, not 3.");
            foreach (WarlockSigil sigil in wired)
            {
                if (sigil.Crystal == null || sigil.Circle != circle) throw new System.Exception("Sigil " + sigil.StoneNumber + " is not wired.");
            }
            Debug.Log("[ArchiveCellarsSetup] Station_Warlock wired: chest at " + circle.Chest.transform.position);
        }

        private static void BuildLights(Scene scene, Transform lights)
        {
            Point(lights, "Brew_Glow", CauldronPosition + new Vector3(0f, 2.4f, 0f), new Color(0.75f, 0.4f, 1f), 7.5f, 1.6f, true);
            Point(lights, "Candles_Stairs", new Vector3(0f, 2.6f, -12.8f), Candle, 11f, 2.4f, true);
            Point(lights, "Candles_North", new Vector3(0f, 2.4f, 12.8f), Candle, 9f, 2.0f, true);
            Point(lights, "Candles_West", new Vector3(-11.2f, 2.0f, 9.6f), Candle, 9f, 2.2f, true);
            Point(lights, "Candles_East", new Vector3(11.6f, 2.0f, -5.4f), Candle, 9f, 2.2f, true);
            Point(lights, "Candles_SouthWest", new Vector3(-10.2f, 1.8f, -5.6f), Candle, 9f, 2.0f, true);
            Point(lights, "Mushrooms_SW", new Vector3(-12.8f, 1.6f, -12.8f), Teal, 7f, 1.5f);
            Point(lights, "Mushrooms_SE", new Vector3(12.9f, 1.6f, -12.4f), Teal, 7f, 1.4f);
            Point(lights, "Mushrooms_NW", new Vector3(-13.0f, 1.6f, 12.6f), Teal, 7f, 1.4f);
            Point(lights, "Mushrooms_NE", new Vector3(13.0f, 1.6f, 12.8f), Teal, 7f, 1.5f);
            Point(lights, "Fill_South", new Vector3(0f, 6.5f, -6f), new Color(0.62f, 0.56f, 0.90f), 26f, 1.5f);
            Point(lights, "Fill_North", new Vector3(0f, 6.5f, 8f), new Color(0.64f, 0.52f, 0.92f), 26f, 1.4f);

            RenderSettings.sun = null;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            Color ambient = new Color(0.36f, 0.33f, 0.50f);
            RenderSettings.ambientSkyColor = ambient;
            RenderSettings.ambientEquatorColor = ambient * 0.75f;
            RenderSettings.ambientGroundColor = ambient * 0.45f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.05f, 0.04f, 0.08f);
            RenderSettings.fogDensity = 0.012f;

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name != "Main Camera") continue;
                Camera cam = r.GetComponent<Camera>();
                if (cam == null) continue;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.05f, 0.04f, 0.08f);
            }
        }

        private static void BuildSpawnsAndExit(Scene scene)
        {
            var spawn = new GameObject(CellarSpawnName);
            SceneManager.MoveGameObjectToScene(spawn, scene);
            spawn.transform.SetPositionAndRotation(ArrivalPoint, Quaternion.identity);
            spawn.AddComponent<StartSpawnPoint>();

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "PlayerHero") r.transform.SetPositionAndRotation(ArrivalPoint, Quaternion.identity);
            }

            // Climbing the stairs back up: the walk trigger on the bottom steps
            var exit = new GameObject(CellarDoorName);
            SceneManager.MoveGameObjectToScene(exit, scene);
            exit.transform.position = new Vector3(0f, 1.5f, -Half - 1.3f);
            var box = exit.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3.8f, 3f, 1.8f);
            exit.AddComponent<DoorTeleporter>().InitializeSceneTeleporter(LibrarySceneName, LibrarySpawnName, "Library",
                "Climb the stairs to the Grand Archives", 4.5f, true);
        }

        #endregion

        #region Grand Archives entrance

        private static void AddLibraryEntrance()
        {
            Scene scene = EditorSceneManager.OpenScene(LibraryScenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == LibraryRootName) Object.DestroyImmediate(r);
            }

            Transform root = Root(scene, LibraryRootName);
            root.position = LibraryEntrancePosition;

            GameObject head = Prop("Cellar_Stair_Head", root, 0f, 0f, 0f, Col.None);
            head.name = "Stair_Head";
            head.transform.localPosition = Vector3.zero;
            head.transform.localRotation = Quaternion.identity;

            // Solid stone: the back wall and the kerbs; the front step and the dais front are walked on
            Blocker(root, "Solid_Back", new Vector3(0f, 1.95f, -2.65f), new Vector3(4.9f, 3.9f, 0.8f));
            for (int s = -1; s <= 1; s += 2)
            {
                Blocker(root, "Solid_Kerb", new Vector3(s * 1.75f, 1.0f, 0.1f), new Vector3(1.1f, 2.0f, 4.9f));
            }
            Blocker(root, "Walk_Front_Step", new Vector3(0f, 0.125f, 3.3f), new Vector3(3.8f, 0.25f, 0.6f));
            Blocker(root, "Walk_Dais_Front", new Vector3(0f, 0.25f, 2.45f), new Vector3(4.6f, 0.5f, 1.1f));
            Blocker(root, "Solid_Well_End", new Vector3(0f, 0.6f, -1.2f), new Vector3(2.4f, 1.2f, 2.2f));

            // Stepping up to the well takes the party down
            var door = new GameObject(LibraryDoorName);
            door.transform.SetParent(root, false);
            door.transform.localPosition = new Vector3(0f, 1.5f, 2.3f);
            var box = door.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2.4f, 3f, 2.8f);
            door.AddComponent<DoorTeleporter>().InitializeSceneTeleporter(SceneName, CellarSpawnName, "ArchiveCellars",
                "Descend into the Archive Cellars", 4.5f, true);

            Point(root, "Stair_Light", new Vector3(0f, 3.2f, 1.6f), Violet, 11f, 3.2f);
            Point(root, "Candle_Light", new Vector3(0f, 2.4f, 3.6f), Candle, 9f, 2.4f, true);

            Transform spawn = Group(LibrarySpawnName, root);
            spawn.SetPositionAndRotation(LibraryArrivalPoint, Quaternion.identity);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ArchiveCellarsSetup] Grand Archives: stair head added at " + LibraryEntrancePosition);
        }

        private static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (list.Exists(s => s.path == ScenePath)) return;
            list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        #endregion

        #region Review shots and walk check

        public static void BatchShots()
        {
            bool ok = true;
            try
            {
                System.IO.Directory.CreateDirectory(ShotFolder);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                CheckWalking("cellar", new Bounds(Vector3.zero, new Vector3(80f, 40f, 80f)), ArrivalPoint, new[]
                {
                    ("sigil 1", StationPosition + new Vector3(0f, 0f, 5.2f)), ("sigil 2", StationPosition + new Vector3(-3.2f, 0f, -0.8f)),
                    ("sigil 3", StationPosition + new Vector3(3.2f, 0f, -0.8f)), ("chest", StationPosition + new Vector3(0f, 0f, 1.6f)),
                    ("stairs", new Vector3(0f, 0f, -14.6f)), ("nw corner", new Vector3(-11f, 0f, 11f)), ("se corner", new Vector3(11f, 0f, -10f)),
                });
                Shot("cellar_top", new Vector3(0f, 0f, 0f), 89f, 0f, 44f, 45f);
                Shot("cellar_overview", new Vector3(0f, 0.5f, 1f), 50f, 0f, 36f, 50f);
                Shot("cellar_game_camera", new Vector3(0f, 1f, -6f), 48f, 0f, 20f, 50f);
                Shot("cellar_station", StationPosition + new Vector3(0f, 1f, 3f), 35f, 0f, 15f, 50f);
                Shot("cellar_sigil_close", StationPosition + new Vector3(-4.5f, 1.2f, 0.5f), 18f, -45f, 6.5f, 45f);
                Shot("cellar_cauldron", CauldronPosition + new Vector3(0f, 1f, 0f), 25f, 30f, 9f, 45f);
                Shot("cellar_stairs_exit", new Vector3(0f, 1.5f, -13f), 25f, 180f, 13f, 50f);
                Shot("cellar_west_side", new Vector3(-10f, 1f, 3f), 35f, -90f, 16f, 50f);
                Shot("cellar_east_side", new Vector3(10f, 1f, -2f), 35f, 90f, 16f, 50f);
                Shot("cellar_nw_corner", new Vector3(-11.5f, 1f, 11f), 30f, -45f, 10f, 50f);
                Shot("cellar_hero_height", new Vector3(0f, 1.8f, 4f), 6f, 0f, 14f, 60f);

                EditorSceneManager.OpenScene(LibraryScenePath, OpenSceneMode.Single);
                CheckWalking("library", new Bounds(Vector3.zero, new Vector3(120f, 40f, 120f)), LibraryArrivalPoint, new[]
                {
                    ("stair head step", LibraryEntrancePosition + new Vector3(0f, 0f, 4.2f)), ("hall door", new Vector3(40f, 0f, 0f)),
                });
                Shot("library_entrance", LibraryEntrancePosition + new Vector3(0f, 1.5f, 1f), 30f, 180f, 13f, 50f);
                Shot("library_entrance_side", LibraryEntrancePosition + new Vector3(0f, 1.2f, 1f), 22f, 130f, 11f, 50f);
                Shot("library_entrance_wide", LibraryEntrancePosition + new Vector3(0f, 1f, 6f), 45f, 180f, 28f, 55f);
                Shot("library_entrance_top", LibraryEntrancePosition + new Vector3(0f, 0f, 3f), 89f, 0f, 22f, 50f, 7.4f);
                Debug.Log("[ArchiveCellarsSetup] Shots written to " + ShotFolder);
            }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void Shot(string name, Vector3 look, float pitch, float yaw, float distance, float fov, float maxHeight = 0f)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 400f;
            cam.fieldOfView = fov;
            Vector3 pos = look - rot * Vector3.forward * distance;
            if (maxHeight > 0f && pos.y > maxHeight)
            {
                // under an upper floor: start the view below it
                cam.nearClipPlane = pos.y - maxHeight;
            }
            go.transform.SetPositionAndRotation(pos, rot);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotFolder, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }

        /// <summary>Builds the NavMesh the way RuntimeNavMesh does and logs whether the party can walk where it should.</summary>
        private static void CheckWalking(string tag, Bounds bounds, Vector3 from, (string what, Vector3 to)[] targets)
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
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
            NavMeshBuilder.CollectSources(bounds, mask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component is Collider col && col.isTrigger);
            int unreadable = 0;
            foreach (NavMeshBuildSource s in sources)
            {
                if (s.shape == NavMeshBuildSourceShape.Mesh && s.sourceObject is Mesh m && !m.isReadable) unreadable++;
            }
            if (tag == "library")
            {
                // the library's own unreadable hulls are not this setup's business; leave them out as the WebGL player does
                sources.RemoveAll(s => s.shape == NavMeshBuildSourceShape.Mesh && s.sourceObject is Mesh m && !m.isReadable);
            }
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data);
            Debug.Log($"[ArchiveCellarsSetup] NavMesh ({tag}): {sources.Count} sources, {unreadable} unreadable meshes.");
            foreach ((string what, Vector3 to) in targets)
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
                Debug.Log($"[ArchiveCellarsSetup] walk ({tag}) to {what}: {result}");
            }
            instance.Remove();
        }

        #endregion
    }
}
