using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Map expansion v2 (2026-12-03): one-off setup for the three existing-zone extensions:
    /// <list type="bullet">
    /// <item>Courtyard chapel yard (<c>Zone_3_CastleCourtyard</c>, root <c>Cleric_Chapel_Yard</c> / <c>Station_Cleric</c>).</item>
    /// <item>Blackfen Marsh withered grove (<c>Zone_8_BlackfenMarsh</c>, root <c>Druid_Withered_Grove</c> / <c>Station_Druid</c>).</item>
    /// <item>Vargrave Manor &lt;-&gt; Undercroft return stair (<c>Zone_9_VargraveManor</c> root <c>Manor_Undercroft_Stair</c> +
    /// <c>Zone_11_VargraveUndercroft</c> root <c>Undercroft_Manor_Stair</c>, unlocked once <c>Vargrave_HollowDefeated</c> is set).</item>
    /// </list>
    /// Batch only via <c>D:\Unity\_tools_uq\uq-unity.ps1</c>. Survey helpers live in the sibling partial file <c>ZoneExtensionsSurvey.cs</c>.
    /// </summary>
    public static partial class ZoneExtensionsSetup
    {
        public const string CourtyardScenePath = "Assets/Scenes/Zone_3_CastleCourtyard.unity";
        public const string MarshScenePath = "Assets/Scenes/Zone_8_BlackfenMarsh.unity";
        public const string ManorScenePath = "Assets/Scenes/Zone_9_VargraveManor.unity";
        public const string UndercroftScenePath = "Assets/Scenes/Zone_11_VargraveUndercroft.unity";

        public const string ModelFolder = "Assets/Models/MapExpansion/ZoneExtensions";
        public const string MaterialFolder = "Assets/Materials/MapExpansion/ZoneExtensions";
        public const string GraveyardFolder = "Assets/Models/Graveyard";
        public const string ShotFolder = @"D:\Unity\_shots\2026-12-03_map-expansion\ZoneExtensions";
        private const string DetailDir = "Assets/Materials/VillageStyle/Textures/VS_Detail_";
        private const string ShaderName = "CastleOfDice/Village Triplanar";

        public const string CourtyardRootName = "Cleric_Chapel_Yard";
        public const string MarshRootName = "Druid_Withered_Grove";
        public const string ManorStairRootName = "Manor_Undercroft_Stair";
        public const string UndercroftStairRootName = "Undercroft_Manor_Stair";
        public const string HollowFlag = "Vargrave_HollowDefeated";

        public static readonly Vector3 ClericStationPos = new Vector3(6.8f, -0.06f, -122f);
        public static readonly Vector3 DruidStationPos = new Vector3(28f, 0f, -28f);
        public static readonly Vector3 ManorStairPos = new Vector3(14.5f, 0f, 3.6f);
        public static readonly Vector3 UndercroftStairPos = new Vector3(12.3f, 0f, 20.6f);

        private static Dictionary<string, Material> mats;

        public static void BatchSetup()
        {
            bool ok = true;
            try
            {
                SetupMaterials();
                ImportModels();
                BuildCourtyardChapel();
                BuildMarshGrove();
                BuildManorAndUndercroftStairs();
                AssetDatabase.SaveAssets();
                Debug.Log("[ZoneExtensionsSetup] Setup completed cleanly.");
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                ok = false;
            }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BatchShots()
        {
            bool ok = true;
            try
            {
                CaptureAllShots();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                ok = false;
            }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BatchSetupAndShots()
        {
            bool ok = true;
            try
            {
                SetupMaterials();
                ImportModels();
                BuildCourtyardChapel();
                BuildMarshGrove();
                BuildManorAndUndercroftStairs();
                AssetDatabase.SaveAssets();
                CaptureAllShots();
                Debug.Log("[ZoneExtensionsSetup] Setup and shots completed cleanly.");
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

        #region Materials and Models

        private static Material M(string name) => mats[name];

        private static void SetupMaterials()
        {
            EnsureFolder(MaterialFolder);
            mats = new Dictionary<string, Material>();
            void Add(string n, string detail, Color c, float tile, float contrast = 1f, float smooth = 0.06f, float glow = 0f, bool grain = false, Vector2 scroll = default)
                => mats[n] = CreateMat(n, detail, c, tile, contrast, smooth, glow, grain, scroll);

            Add("ZE_Stone", "Plaster", new Color(0.50f, 0.50f, 0.49f), 1.8f, 1.1f);
            Add("ZE_StoneDark", "Plaster", new Color(0.29f, 0.29f, 0.31f), 1.8f, 1.2f);
            Add("ZE_StonePale", "Plaster", new Color(0.72f, 0.72f, 0.70f), 1.6f, 0.9f);
            Add("ZE_Roof", "Brick", new Color(0.19f, 0.22f, 0.29f), 1.6f, 1.1f, 0.25f);
            Add("ZE_Wood", "Wood", new Color(0.36f, 0.25f, 0.16f), 0.7f, 1.0f, 0.06f, 0f, true);
            Add("ZE_WoodDark", "Wood", new Color(0.18f, 0.13f, 0.09f), 0.7f, 1.1f, 0.06f, 0f, true);
            Add("ZE_Iron", "Iron", new Color(0.14f, 0.14f, 0.16f), 0.4f, 1.0f, 0.40f);
            Add("ZE_Bronze", "Iron", new Color(0.62f, 0.45f, 0.20f), 0.4f, 0.9f, 0.55f);
            Add("ZE_GlowBlue", "Crystal", new Color(0.45f, 0.72f, 1.0f), 0.5f, 0.6f, 0.3f, 2.2f);
            Add("ZE_Moss", "Ground", new Color(0.27f, 0.37f, 0.19f), 1.0f, 1.1f);
            Add("ZE_Engraving", "Plaster", new Color(0.12f, 0.12f, 0.13f), 0.8f, 1.2f);
            Add("ZE_Pit", "Plaster", new Color(0.03f, 0.03f, 0.04f), 1.0f, 0.3f);
            Add("ZE_BarkGrey", "Wood", new Color(0.43f, 0.41f, 0.39f), 0.9f, 1.2f, 0.04f, 0f, true);
            Add("ZE_BarkGreyDark", "Wood", new Color(0.27f, 0.25f, 0.24f), 0.9f, 1.2f, 0.04f, 0f, true);
            Add("ZE_Hollow", "Plaster", new Color(0.06f, 0.05f, 0.04f), 1.0f, 0.5f);
            Add("ZE_Fungus", "Plaster", new Color(0.78f, 0.69f, 0.50f), 0.6f, 0.9f);
            Add("ZE_Bark", "Wood", new Color(0.36f, 0.26f, 0.17f), 0.9f, 1.2f, 0.05f, 0f, true);
            Add("ZE_Leaf", "Plaster", new Color(0.30f, 0.52f, 0.21f), 0.8f, 0.9f);
            Add("ZE_LeafLight", "Plaster", new Color(0.47f, 0.66f, 0.27f), 0.8f, 0.8f);
            Add("ZE_Thorn", "Wood", new Color(0.21f, 0.15f, 0.12f), 0.6f, 1.1f, 0.05f, 0f, true);
            Add("ZE_Mud", "Ground", new Color(0.44f, 0.37f, 0.28f), 1.4f, 1.1f);
            Add("ZE_MudDark", "Ground", new Color(0.20f, 0.16f, 0.13f), 1.4f, 1.1f);
            Add("ZE_ReedDead", "Plaster", new Color(0.56f, 0.49f, 0.31f), 0.6f, 0.9f);
            Add("ZE_Reed", "Plaster", new Color(0.36f, 0.56f, 0.24f), 0.6f, 0.9f);
            Add("ZE_Water", "Water", new Color(0.20f, 0.42f, 0.46f), 2.5f, 0.7f, 0.65f, 0f, false, new Vector2(0.02f, 0.01f));
            Add("ZE_Flower", "Plaster", new Color(0.93f, 0.62f, 0.78f), 0.5f, 0.7f);
        }

        private static Material CreateMat(string name, string detail, Color c, float tile, float contrast, float smooth, float glow, bool grain, Vector2 scroll)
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
            mat.SetVector("_ScrollSpeed", new Vector4(scroll.x, scroll.y, 0f, 0f));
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
                importer.isReadable = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (var pair in mats)
                {
                    if (pair.Value != null)
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
                }
                importer.SaveAndReimport();
            }
        }

        private static GameObject ZEModel(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + name + ".fbx");
        private static GameObject GYModel(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(GraveyardFolder + "/" + name + ".fbx");

        #endregion

        #region Helpers

        private static void DestroyRootNamed(Scene scene, string name)
        {
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == name) Object.DestroyImmediate(r);
            }
        }

        private static Transform NewRoot(Scene scene, string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        private static Transform Group(string name, Transform parent, Vector3 localPos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static GameObject SpawnZE(string fbxName, Transform parent, Vector3 localPos, float yaw, bool addBoxCollider = false, float shrinkXZ = 0.9f)
        {
            GameObject prefab = ZEModel(fbxName);
            if (prefab == null) throw new System.Exception("Missing ZoneExtensions model: " + fbxName);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = fbxName;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            if (addBoxCollider) AddLocalBox(go, shrinkXZ);
            return go;
        }

        private static GameObject SpawnGY(string fbxName, Transform parent, Vector3 localPos, float yaw, float scale = 1f)
        {
            GameObject prefab = GYModel(fbxName);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = fbxName;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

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
            box.size = new Vector3(Mathf.Max(0.3f, local.size.x * shrinkXZ), Mathf.Max(0.3f, local.size.y), Mathf.Max(0.3f, local.size.z * shrinkXZ));
        }

        private static GameObject Blocker(Transform parent, string name, Vector3 localCenter, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private static GameObject Slab(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Light PointLight(Transform parent, string name, Vector3 localPos, Color color, float range, float intensity, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        private static float GroundY(Vector3 worldXZ, float fallbackY = 0f)
        {
            if (Physics.Raycast(new Vector3(worldXZ.x, 40f, worldXZ.z), Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return fallbackY;
        }

        #endregion

        #region 1. Courtyard Chapel Yard (Cleric - Maren)

        private static void BuildCourtyardChapel()
        {
            Scene scene = EditorSceneManager.OpenScene(CourtyardScenePath, OpenSceneMode.Single);
            DestroyRootNamed(scene, CourtyardRootName);

            Transform root = NewRoot(scene, CourtyardRootName);
            var holder = new GameObject("Station_Holder");
            SceneManager.MoveGameObjectToScene(holder, scene);

            Transform st = Group("Station_Cleric", holder.transform);
            st.position = ClericStationPos;
            st.rotation = Quaternion.Euler(0f, 90f, 0f); // -Z entrance faces -X toward forest road

            Group("Spawn_UQ_Cleric", st, new Vector3(0f, 0.1f, -9f));
            Group("ChestSpot", st, new Vector3(0f, 0.35f, 4.5f));

            // Flagstone path connecting the road to the chapel yard
            Slab("Approach_Gravel", st, new Vector3(0f, 0.01f, -3.5f), new Vector3(3.2f, 0.04f, 11f), M("ZE_Mud"), false);

            // Four restless graves in gentle semicircle in front of the crypt
            Vector3[] gravePos =
            {
                new Vector3(-5.2f, 0f, -0.5f),
                new Vector3(-1.8f, 0f, -2.0f),
                new Vector3(1.8f, 0f, -2.0f),
                new Vector3(5.2f, 0f, -0.5f),
            };
            string[] headstones = { "GY_Tomb_Cross", "GY_Tomb_Round", "GY_Tomb_Pointed", "GY_Tomb_Obelisk" };
            for (int i = 0; i < 4; i++)
            {
                Transform g = Group("Grave_" + (i + 1), st, gravePos[i]);
                Slab("Grave_Earth", g, new Vector3(0f, 0.01f, 0.3f), new Vector3(1.7f, 0.05f, 3.0f), M("ZE_MudDark"), false);
                SpawnGY("GY_Grave_Mound", g, new Vector3(0f, 0f, -0.1f), 180f, 1f);
                SpawnGY(headstones[i], g, new Vector3(0f, 0f, 1.35f), 180f, i == 3 ? 0.85f : 1f);
                var box = g.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.65f, 0.5f);
                box.size = new Vector3(1.4f, 1.3f, 2.8f);
            }

            // Crypt base + sliding CryptSlab
            Transform crypt = Group("Crypt", st, new Vector3(0f, 0f, 4.5f));
            SpawnZE("ZE_Crypt", crypt, Vector3.zero, 180f, true, 0.92f);
            Transform slab = Group("CryptSlab", crypt, new Vector3(0f, 0.35f, 0f));
            SpawnZE("ZE_CryptLid", slab, Vector3.zero, 180f, true, 0.95f);

            // Low chapel backdrop + spirit lanterns
            SpawnZE("ZE_Chapel", st, new Vector3(0f, 0f, 10.6f), 180f, true, 0.92f);
            foreach (int sx in new[] { -1, 1 })
            {
                Vector3 lp = new Vector3(sx * 4.8f, 0f, 7.2f);
                SpawnZE("ZE_SpiritLantern", st, lp, 180f, true, 0.7f);
                PointLight(st, sx < 0 ? "Lantern_Light_L" : "Lantern_Light_R", lp + new Vector3(0f, 2.2f, -0.35f),
                    new Color(0.45f, 0.72f, 1f), 8.5f, 1.8f);
            }

            // Wire Cleric quest components via UniqueQuestsWiring
            Physics.SyncTransforms();
            UniqueQuestsWiring.All(holder.transform);

            st.SetParent(root, true);
            Object.DestroyImmediate(holder);

            var yard = st.GetComponent<ClericChapelYard>();
            var graves = st.GetComponentsInChildren<ClericGrave>(true);
            if (yard == null || yard.Chest == null || yard.CryptSlab == null || graves.Length != 4)
                throw new System.Exception($"[ZoneExtensionsSetup] Station_Cleric wiring incomplete (yard={yard != null}, graves={graves.Length}).");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ZoneExtensionsSetup] Built Cleric_Chapel_Yard in " + CourtyardScenePath);
        }

        #endregion

        #region 2. Marsh Withered Grove (Druid - Wren)

        private static void BuildMarshGrove()
        {
            Scene scene = EditorSceneManager.OpenScene(MarshScenePath, OpenSceneMode.Single);
            DestroyRootNamed(scene, MarshRootName);
            Physics.SyncTransforms();

            Transform root = NewRoot(scene, MarshRootName);
            var holder = new GameObject("Station_Holder");
            SceneManager.MoveGameObjectToScene(holder, scene);

            float baseY = GroundY(DruidStationPos, 2.0f);
            Transform st = Group("Station_Druid", holder.transform);
            st.position = new Vector3(DruidStationPos.x, baseY, DruidStationPos.z);
            st.rotation = Quaternion.Euler(0f, 135f, 0f); // -Z faces NW toward marsh ferry/path

            void SnapToGround(Transform t, float yOff = 0f)
            {
                Vector3 w = t.position;
                t.position = new Vector3(w.x, GroundY(w, baseY) + yOff, w.z);
            }

            Transform sp = Group("Spawn_UQ_Druid", st, new Vector3(0f, 0f, -8f));
            SnapToGround(sp, 0.15f);

            Transform wolf = Group("Wolf", st, new Vector3(0f, 0f, 2.2f));
            SnapToGround(wolf, 0f);

            Transform oak = Group("HollowOak", st, new Vector3(0f, 0f, 7.6f));
            SnapToGround(oak, -0.08f);
            SpawnZE("ZE_HollowOak", oak, Vector3.zero, 180f, true, 0.85f);
            Transform brambles = Group("Brambles", oak, new Vector3(0f, 0f, -2.25f));
            SpawnZE("ZE_OakBrambles", brambles, Vector3.zero, 180f, true, 0.9f);

            Transform chestSpot = Group("ChestSpot", st, new Vector3(0f, 0f, 6.9f));
            SnapToGround(chestSpot, 0.05f);

            Transform deadProps = Group("DeadProps", st);
            Transform dgA = SpawnZE("ZE_DeadGrove_A", deadProps, new Vector3(-5.2f, 0f, 1.8f), 170f, true, 0.7f).transform;
            SnapToGround(dgA, -0.05f);
            Transform dgB = SpawnZE("ZE_DeadGrove_B", deadProps, new Vector3(5.2f, 0f, 2.6f), 195f, true, 0.7f).transform;
            SnapToGround(dgB, -0.05f);
            Transform pond = SpawnZE("ZE_DriedPond", deadProps, new Vector3(-2.4f, 0f, -2.6f), 180f, false).transform;
            SnapToGround(pond, 0.02f);

            Transform regrowth = Group("Regrowth", st);
            Transform ggA = SpawnZE("ZE_GreenGrove_A", regrowth, Vector3.zero, 170f, false).transform;
            ggA.position = dgA.position;
            ggA.rotation = dgA.rotation;
            Transform ggB = SpawnZE("ZE_GreenGrove_B", regrowth, Vector3.zero, 195f, false).transform;
            ggB.position = dgB.position;
            ggB.rotation = dgB.rotation;
            Transform pw = SpawnZE("ZE_PondWater", regrowth, Vector3.zero, 180f, false).transform;
            pw.position = pond.position;
            pw.rotation = pond.rotation;
            Transform crown = SpawnZE("ZE_OakRegrowth", regrowth, Vector3.zero, 180f, false).transform;
            crown.position = oak.position;
            crown.rotation = oak.rotation;

            PointLight(st, "Grove_Light", new Vector3(0f, 3.8f, 1.5f), new Color(0.75f, 0.95f, 0.72f), 14f, 1.5f);

            Physics.SyncTransforms();
            UniqueQuestsWiring.All(holder.transform);

            st.SetParent(root, true);
            Object.DestroyImmediate(holder);

            var dw = st.GetComponentInChildren<DruidWolf>(true);
            if (dw == null || dw.WolfVisual == null || dw.Chest == null || dw.Regrowth == null || dw.DeadProps == null)
                throw new System.Exception("[ZoneExtensionsSetup] Station_Druid wiring incomplete.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ZoneExtensionsSetup] Built Druid_Withered_Grove in " + MarshScenePath);
        }

        #endregion

        #region 3. Manor <-> Undercroft Return Stair

        private static void BuildManorAndUndercroftStairs()
        {
            // A. Vargrave Manor: stair descending into the south hall wall (lowpoly_mesh yaw=0 -> mouth +Z north into room, well -Z south)
            Scene manor = EditorSceneManager.OpenScene(ManorScenePath, OpenSceneMode.Single);
            DestroyRootNamed(manor, ManorStairRootName);

            Transform mRoot = NewRoot(manor, ManorStairRootName);
            GameObject down = SpawnZE("ZE_StairDown", mRoot, ManorStairPos, 0f, false);
            Blocker(down.transform, "Solid_Wall_L", new Vector3(-1.3f, 0.65f, -1.4f), new Vector3(0.45f, 1.3f, 3.2f));
            Blocker(down.transform, "Solid_Wall_R", new Vector3(1.3f, 0.65f, -1.4f), new Vector3(0.45f, 1.3f, 3.2f));
            Blocker(down.transform, "Solid_Arch_Back", new Vector3(0f, 1.6f, -3.2f), new Vector3(3.0f, 3.2f, 0.6f));

            GameObject mRubble = SpawnZE("ZE_StairRubble", mRoot, ManorStairPos + new Vector3(0f, 0.04f, 0.7f), 0f, true, 0.95f);
            PointLight(mRoot, "Stair_Torch", ManorStairPos + new Vector3(0f, 2.2f, 1.4f), new Color(1f, 0.72f, 0.42f), 8f, 1.6f);

            var mFlag = mRoot.gameObject.AddComponent<StoryFlagProp>();
            mFlag.StoryFlag = HollowFlag;
            mFlag.WhileMissing = new[] { mRubble };
            mFlag.WhenSet = new GameObject[0];

            var mDoorGo = new GameObject("Door_Manor_To_Undercroft");
            mDoorGo.transform.SetParent(mRoot, false);
            mDoorGo.transform.position = ManorStairPos + new Vector3(0f, 1.3f, 0.6f);
            var mBox = mDoorGo.AddComponent<BoxCollider>();
            mBox.isTrigger = true;
            mBox.size = new Vector3(2.2f, 2.6f, 1.8f);
            var mDoor = mDoorGo.AddComponent<DoorTeleporter>();
            mDoor.InitializeSceneTeleporter("Zone_11_VargraveUndercroft", "Spawn_Undercroft_From_Manor", "Undercroft",
                "Descend into the Undercroft", 3.5f, true);
            mDoor.RequiredStoryFlag = HollowFlag;
            mDoor.LockedMessage = "Fallen masonry blocks the stair down. Break Mother Hollow's hold first.";

            EditorSceneManager.MarkSceneDirty(manor);
            EditorSceneManager.SaveScene(manor);
            Debug.Log("[ZoneExtensionsSetup] Added Manor_Undercroft_Stair in " + ManorScenePath);

            // B. Vargrave Undercroft: physical stair behind the throne (yaw=180 -> mouth -Z south into room, rising back +Z north)
            Scene under = EditorSceneManager.OpenScene(UndercroftScenePath, OpenSceneMode.Single);
            DestroyRootNamed(under, UndercroftStairRootName);

            Transform uRoot = NewRoot(under, UndercroftStairRootName);
            GameObject up = SpawnZE("ZE_StairUp", uRoot, UndercroftStairPos, 180f, false);
            Blocker(up.transform, "Solid_Wall_L", new Vector3(-1.55f, 2.2f, -1.8f), new Vector3(0.55f, 4.4f, 3.8f));
            Blocker(up.transform, "Solid_Wall_R", new Vector3(1.55f, 2.2f, -1.8f), new Vector3(0.55f, 4.4f, 3.8f));
            Blocker(up.transform, "Solid_Back", new Vector3(0f, 2.2f, -3.85f), new Vector3(3.6f, 4.4f, 0.6f));

            GameObject uRubble = SpawnZE("ZE_StairRubble", uRoot, UndercroftStairPos + new Vector3(0f, 0.04f, -0.5f), 180f, true, 0.95f);
            PointLight(uRoot, "Stair_Glow", UndercroftStairPos + new Vector3(0f, 2.4f, -1.2f), new Color(0.95f, 0.76f, 0.48f), 9f, 1.8f);

            var uFlag = uRoot.gameObject.AddComponent<StoryFlagProp>();
            uFlag.StoryFlag = HollowFlag;
            uFlag.WhileMissing = new[] { uRubble };
            uFlag.WhenSet = new GameObject[0];

            var uSpawn = new GameObject("Spawn_Undercroft_From_Manor");
            uSpawn.transform.SetParent(uRoot, false);
            uSpawn.transform.SetPositionAndRotation(new Vector3(12.3f, 0.5f, 17.8f), Quaternion.Euler(0f, 180f, 0f));

            EditorSceneManager.MarkSceneDirty(under);
            EditorSceneManager.SaveScene(under);
            Debug.Log("[ZoneExtensionsSetup] Added Undercroft_Manor_Stair in " + UndercroftScenePath);
        }

        #endregion

        #region Review Shots

        private static void CaptureAllShots()
        {
            string dir = ShotFolder + @"\shots";
            System.IO.Directory.CreateDirectory(dir);

            EditorSceneManager.OpenScene(CourtyardScenePath, OpenSceneMode.Single);
            Persp(dir, "courtyard_chapel_overview", ClericStationPos + new Vector3(3f, 1f, 0f), 42f, 100f, 28f, 50f);
            Persp(dir, "courtyard_chapel_hero", ClericStationPos + new Vector3(4f, 1.5f, 0f), 14f, 90f, 15f, 55f);

            EditorSceneManager.OpenScene(MarshScenePath, OpenSceneMode.Single);
            float mY = GroundY(DruidStationPos, 2.0f);
            Transform reg = GameObject.Find("Druid_Withered_Grove/Station_Druid/Regrowth")?.transform;
            Transform dead = GameObject.Find("Druid_Withered_Grove/Station_Druid/DeadProps")?.transform;
            Transform br = GameObject.Find("Druid_Withered_Grove/Station_Druid/HollowOak/Brambles")?.transform;
            if (reg != null) reg.gameObject.SetActive(false);
            if (dead != null) dead.gameObject.SetActive(true);
            if (br != null) br.gameObject.SetActive(true);
            Persp(dir, "marsh_grove_dead", new Vector3(DruidStationPos.x, mY + 1f, DruidStationPos.z), 42f, 315f, 26f, 50f);
            // Toggle regrowth on and dead off temporarily for healed preview (never saved)
            if (reg != null) reg.gameObject.SetActive(true);
            if (dead != null) dead.gameObject.SetActive(false);
            if (br != null) br.gameObject.SetActive(false);
            Persp(dir, "marsh_grove_healed", new Vector3(DruidStationPos.x, mY + 1f, DruidStationPos.z), 42f, 315f, 26f, 50f);

            EditorSceneManager.OpenScene(ManorScenePath, OpenSceneMode.Single);
            Persp(dir, "manor_stair_sealed", ManorStairPos + new Vector3(0f, 1.2f, -0.5f), 26f, 165f, 9f, 55f);
            GameObject.Find("Manor_Undercroft_Stair/ZE_StairRubble")?.SetActive(false);
            Persp(dir, "manor_stair_open", ManorStairPos + new Vector3(0f, 1.2f, -0.5f), 26f, 165f, 9f, 55f);

            EditorSceneManager.OpenScene(UndercroftScenePath, OpenSceneMode.Single);
            Persp(dir, "undercroft_stair_sealed", UndercroftStairPos + new Vector3(0f, 1.5f, -0.8f), 22f, -18f, 9f, 55f);
            GameObject.Find("Undercroft_Manor_Stair/ZE_StairRubble")?.SetActive(false);
            Persp(dir, "undercroft_stair_open", UndercroftStairPos + new Vector3(0f, 1.5f, -0.8f), 22f, -18f, 9f, 55f);

            Debug.Log("[ZoneExtensionsSetup] Review shots saved to " + dir);
        }

        #endregion
    }
}
