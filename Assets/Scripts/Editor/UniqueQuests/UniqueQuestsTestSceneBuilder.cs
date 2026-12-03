using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;
using Object = UnityEngine.Object;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Builds "Assets/Scenes/Test/Unique quests test scene.unity" (2026-12-03): a paved hub (well, lampposts, party
    /// board, reset altar, signposts) and a ring of seven stations, one per newer hero, each with its own environment
    /// made from the project's existing prefabs, the Graveyard kit and triplanar primitives, the named anchors of the
    /// "Test scene contract" in UNIQUE_QUESTS_DESIGN.md and a stand-in quest giver. Then
    /// <see cref="UniqueQuestsWiring.All"/> adds each quest's mechanics. The game framework (camera, event system,
    /// managers, hero) is copied from the Great Hall the first time; a rebuild replaces only UniqueQuests_Root.
    /// Batch only:
    ///   -executeMethod CastleOfTheD20.Editor.UniqueQuestsTestSceneBuilder.BatchBuild
    ///   -executeMethod CastleOfTheD20.Editor.UniqueQuestsTestSceneBuilder.BatchShots
    /// </summary>
    public static class UniqueQuestsTestSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Test/Unique quests test scene.unity";
        private const string FrameworkScenePath = "Assets/Scenes/Zone_5_CastleHall.unity";
        private const string MatFolder = "Assets/Materials/UniqueQuests";
        private const string DetailDir = "Assets/Materials/VillageStyle/Textures/VS_Detail_";
        private const string ShaderName = "CastleOfDice/Village Triplanar";
        public const string ShotFolder = @"D:\Unity\_shots\2026-12-03_unique-quests";

        private static readonly string[] FrameworkRoots = { "Main Camera", "EventSystem", "Managers", "PlayerHero" };

        /// <summary>Distance from the hub centre to each station's centre.</summary>
        public const float RingRadius = 36f;

        /// <summary>Stations clockwise from north.</summary>
        public static readonly CharacterClassType[] StationOrder =
        {
            CharacterClassType.Cleric, CharacterClassType.Ranger, CharacterClassType.Barbarian, CharacterClassType.Bard,
            CharacterClassType.Druid, CharacterClassType.Warlock, CharacterClassType.Pirate
        };

        private static readonly Vector3 SpawnLocal = new Vector3(0f, 0.1f, -9.6f);
        private static readonly Color FogColor = new Color(0.62f, 0.70f, 0.74f);

        private static Dictionary<string, Material> mats;
        private static System.Random rng;

        #region Entry points

        public static void BatchBuild()
        {
            bool ok = true;
            try { Build(); }
            catch (Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BatchShots()
        {
            bool ok = true;
            try { CaptureShots(ShotFolder); }
            catch (Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Build, then shots, in one Unity run.</summary>
        public static void BatchBuildAndShots()
        {
            bool ok = true;
            try { Build(); CaptureShots(ShotFolder); }
            catch (Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void Build()
        {
            rng = new System.Random(20261203);
            mats = SetupMaterials();
            Scene scene = OpenScene();

            foreach (GameObject old in scene.GetRootGameObjects())
            {
                if (old.name == UniqueQuestsTestBootstrap.RootName) Object.DestroyImmediate(old);
            }
            var root = new GameObject(UniqueQuestsTestBootstrap.RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.AddComponent<UniqueQuestsTestBootstrap>();

            BuildLighting(root.transform);
            BuildWorldGround(root.transform);
            Transform hub = BuildHub(root.transform);
            for (int i = 0; i < StationOrder.Length; i++) BuildStation(root.transform, StationOrder[i], StationYaw(i));
            BuildRingFiller(root.transform);
            SetupFramework(scene, hub);

            UniqueQuestsWiring.All(root.transform);

            Lightmapping.lightingDataAsset = null;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            ReportFramework(scene);
            Debug.Log("[UniqueQuestsTestSceneBuilder] Built " + ScenePath);
        }

        public static float StationYaw(int index) => index * 360f / StationOrder.Length;

        #endregion

        #region Scene & framework

        private static Scene OpenScene()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes/Test")) AssetDatabase.CreateFolder("Assets/Scenes", "Test");
            bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null;
            if (fresh)
            {
                AssetDatabase.CopyAsset(FrameworkScenePath, ScenePath);
                AssetDatabase.Refresh();
            }
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (fresh)
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (Array.IndexOf(FrameworkRoots, root.name) < 0) Object.DestroyImmediate(root);
                }
            }
            return scene;
        }

        private static void SetupFramework(Scene scene, Transform hub)
        {
            Transform spawn = hub.Find(UniqueQuestsTestBootstrap.HubSpawnName);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "PlayerHero")
                {
                    root.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                }
                else if (root.name == "Main Camera")
                {
                    Camera cam = root.GetComponent<Camera>();
                    if (cam != null)
                    {
                        cam.clearFlags = CameraClearFlags.SolidColor;
                        cam.backgroundColor = FogColor;
                        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 400f);
                    }
                    root.transform.position = spawn.position + new Vector3(0f, 14f, -14f);
                    root.transform.LookAt(spawn.position + Vector3.up);
                }
            }
        }

        private static void ReportFramework(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                QuestManager qm = root.GetComponentInChildren<QuestManager>(true);
                if (qm == null) continue;
                var so = new SerializedObject(qm);
                Debug.Log($"[UniqueQuestsTestSceneBuilder] QuestManager questDatabase has {so.FindProperty("questDatabase").arraySize} quest assets (framework copy).");
            }
            int starts = Object.FindObjectsByType<StartSpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Debug.Log($"[UniqueQuestsTestSceneBuilder] StartSpawnPoints in scene: {starts}.");
        }

        private static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path != ScenePath) continue;
                if (!scenes[i].enabled)
                {
                    scenes[i] = new EditorBuildSettingsScene(ScenePath, true);
                    EditorBuildSettings.scenes = scenes.ToArray();
                }
                return;
            }
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        #endregion

        #region Materials

        private static Dictionary<string, Material> SetupMaterials()
        {
            if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Materials", "UniqueQuests");
            var d = new Dictionary<string, Material>();
            void Add(string n, string detail, Color c, float tile, float contrast = 1f, float smooth = 0.06f, float glow = 0f, bool grain = false, Vector2 scroll = default)
                => d[n] = Mat(n, detail, c, tile, contrast, smooth, glow, grain, scroll);

            Add("Grass", "Ground", new Color(0.47f, 0.62f, 0.29f), 2.5f);
            Add("GrassDark", "Ground", new Color(0.31f, 0.46f, 0.22f), 2.5f);
            Add("GrassNight", "Ground", new Color(0.18f, 0.30f, 0.30f), 2.5f);
            Add("GrassDry", "Ground", new Color(0.63f, 0.56f, 0.36f), 2.5f);
            Add("WorldGrass", "Ground", new Color(0.43f, 0.58f, 0.27f), 3f);
            Add("Dirt", "Ground", new Color(0.52f, 0.41f, 0.28f), 2.5f);
            Add("Path", "Ground", new Color(0.68f, 0.56f, 0.40f), 2.5f);
            Add("PathNight", "Ground", new Color(0.46f, 0.47f, 0.50f), 2.5f);
            Add("PathDark", "Ground", new Color(0.30f, 0.28f, 0.32f), 2.5f);
            Add("GraveDirt", "Ground", new Color(0.40f, 0.31f, 0.24f), 2f);
            Add("Mud", "Ground", new Color(0.56f, 0.47f, 0.36f), 1.2f, 1.4f);
            Add("MudDark", "Ground", new Color(0.40f, 0.33f, 0.26f), 1.2f, 1.4f);
            Add("DarkSoil", "Ground", new Color(0.24f, 0.21f, 0.25f), 2.5f);
            Add("Sand", "Ground", new Color(0.88f, 0.79f, 0.57f), 2.5f, 0.8f);
            Add("Gravel", "Ground", new Color(0.55f, 0.52f, 0.47f), 1.6f, 1.2f);
            Add("Paving", "Floor", new Color(0.66f, 0.63f, 0.57f), 2.4f);
            Add("PavingEdge", "Floor", new Color(0.46f, 0.44f, 0.41f), 2.4f);
            Add("Rock", "Plaster", new Color(0.40f, 0.38f, 0.36f), 1.6f, 1.3f);
            Add("RockDark", "Plaster", new Color(0.30f, 0.27f, 0.32f), 1.6f, 1.3f);
            Add("RockSea", "Plaster", new Color(0.35f, 0.37f, 0.39f), 1.6f, 1.3f);
            Add("StoneBlock", "Brick", new Color(0.60f, 0.58f, 0.54f), 3.2f);
            Add("StoneDark", "Brick", new Color(0.33f, 0.31f, 0.34f), 3.2f);
            Add("StonePale", "Brick", new Color(0.83f, 0.85f, 0.88f), 3.2f, 0.8f);
            Add("Wood", "Wood", new Color(0.58f, 0.40f, 0.23f), 0.6f, 1f, 0.06f, 0f, true);
            Add("WoodDark", "Wood", new Color(0.33f, 0.23f, 0.15f), 0.6f, 1f, 0.06f, 0f, true);
            Add("Bark", "Wood", new Color(0.34f, 0.26f, 0.19f), 0.8f, 1.2f, 0.04f, 0f, true);
            Add("BarkDead", "Wood", new Color(0.40f, 0.31f, 0.22f), 0.8f, 1.3f, 0.04f, 0f, true);
            Add("Iron", "Iron", new Color(0.24f, 0.24f, 0.27f), 0.4f, 1f, 0.35f);
            Add("Water", "Water", new Color(0.20f, 0.42f, 0.52f), 4f, 0.8f, 0.5f, 0f, false, new Vector2(0.03f, 0.015f));
            Add("PondWater", "Water", new Color(0.18f, 0.38f, 0.40f), 3f, 0.8f, 0.3f, 0f, false, new Vector2(0.02f, 0.01f));
            Add("Parchment", "Plaster", new Color(0.92f, 0.85f, 0.66f), 0.6f, 0.6f);
            Add("ClothRed", "Plaster", new Color(0.62f, 0.16f, 0.12f), 0.6f);
            Add("DeadLeaf", "Plaster", new Color(0.52f, 0.42f, 0.28f), 0.4f);
            Add("Hollow", "Plaster", new Color(0.07f, 0.05f, 0.04f), 1f, 0.5f);
            Add("Gold", "Iron", new Color(0.95f, 0.75f, 0.30f), 0.4f, 0.8f, 0.5f);
            Add("CrystalViolet", "Crystal", new Color(0.66f, 0.36f, 0.98f), 0.35f, 1f, 0.5f, 1.6f);
            Add("CrystalWhite", "Crystal", new Color(0.86f, 0.95f, 1f), 0.35f, 1f, 0.5f, 1.4f);
            Add("Note1", "Crystal", new Color(0.98f, 0.38f, 0.36f), 0.35f, 1f, 0.5f, 1.5f);
            Add("Note2", "Crystal", new Color(0.99f, 0.76f, 0.30f), 0.35f, 1f, 0.5f, 1.5f);
            Add("Note3", "Crystal", new Color(0.46f, 0.92f, 0.50f), 0.35f, 1f, 0.5f, 1.5f);
            Add("Note4", "Crystal", new Color(0.40f, 0.66f, 1f), 0.35f, 1f, 0.5f, 1.5f);
            Add("Note5", "Crystal", new Color(0.78f, 0.48f, 1f), 0.35f, 1f, 0.5f, 1.5f);
            Add("RuneViolet", "Plaster", new Color(0.52f, 0.24f, 0.86f), 0.5f, 0.6f, 0.1f, 1.3f);
            Add("RuneBlue", "Plaster", new Color(0.45f, 0.75f, 1f), 0.5f, 0.6f, 0.1f, 2.2f);
            Add("BrewGreen", "Water", new Color(0.45f, 0.95f, 0.40f), 1f, 0.6f, 0.4f, 2f, false, new Vector2(0.05f, 0.03f));
            Add("Firefly", "Plaster", new Color(0.95f, 1f, 0.55f), 1f, 0.5f, 0.1f, 3f);
            Add("LampGlow", "Plaster", new Color(1f, 0.80f, 0.45f), 1f, 0.5f, 0.1f, 2.5f);
            return d;
        }

        private static Material Mat(string name, string detail, Color c, float tile, float contrast, float smooth, float glow, bool grain, Vector2 scroll)
        {
            string path = MatFolder + "/UQ_" + name + ".mat";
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
            if (detail == "Crystal")
            {
                mat.SetFloat("_Shine", 1f);
                mat.SetColor("_RimColor", (c * 0.5f + Color.white * 0.25f) * 0.6f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material M(string name) => mats[name];

        #endregion

        #region Lighting & world

        private static void BuildLighting(Transform root)
        {
            var go = new GameObject("Sun");
            go.transform.SetParent(root, false);
            go.transform.rotation = Quaternion.Euler(52f, 32f, 0f);
            Light sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.92f, 0.80f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;

            RenderSettings.sun = sun;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.62f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.44f, 0.45f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.20f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 70f;
            RenderSettings.fogEndDistance = 220f;
        }

        /// <summary>Visual grass under everything (no collider: only the hub, paths and stations are walked).</summary>
        private static void BuildWorldGround(Transform root)
        {
            Transform g = Group("World_Ground", root);
            Slab("World_Grass", g, Vector3.zero, new Vector2(170f, 170f), -0.15f, 0.4f, M("WorldGrass"), false);
        }

        #endregion

        #region Hub

        private static Transform BuildHub(Transform root)
        {
            Transform hub = Group("Hub", root);
            Slab("Hub_Paving", hub, Vector3.zero, new Vector2(16f, 16f), 0f, 0.4f, M("Paving"), true);
            Slab("Hub_Paving_Edge", hub, Vector3.zero, new Vector2(17.2f, 17.2f), -0.04f, 0.4f, M("PavingEdge"), false);

            // Paths to the stations (3 m wide), from the hub's edge to each station's entrance
            Transform paths = Group("Paths", hub);
            for (int i = 0; i < StationOrder.Length; i++)
            {
                float yaw = StationYaw(i);
                float inner = 7.5f, outer = RingRadius - 10.6f;
                Vector3 c = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, (inner + outer) * 0.5f);
                GameObject p = Slab("Path_To_" + StationOrder[i], paths, c, new Vector2(3f, outer - inner), -0.02f, 0.4f, M("Path"), true);
                p.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                // Edge stones along the path
                for (float r = inner + 2f; r < outer - 1f; r += 2.6f)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3 at = Quaternion.Euler(0f, yaw, 0f) * new Vector3(s * (1.85f + (float)rng.NextDouble() * 0.3f), 0f, r + (float)rng.NextDouble());
                        if (rng.NextDouble() < 0.5) P(PF("Grass_" + (1 + rng.Next(3))), paths, at, rng.Next(360), 0.8f, Col.Decor);
                        else if (rng.NextDouble() < 0.4) P(PF("Flowers_" + (1 + rng.Next(2))), paths, at, rng.Next(360), 0.6f, Col.Decor);
                    }
                }
            }

            // The well in the middle, lampposts in the gaps between the paths
            P(PF("Well"), hub, Vector3.zero, 15f, 1f, Col.Keep);
            float half = 180f / StationOrder.Length;
            float[] lampGaps = { half, StationYaw(1) + half, StationYaw(5) + half, StationYaw(6) + half };
            foreach (float a in lampGaps)
            {
                Vector3 at = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 7.2f);
                P(PF("Lamppost"), hub, at, a + 180f, 0.85f, Col.Keep);
                PointL(hub, "Lamp_Light", at + Vector3.up * 4.1f, new Color(1f, 0.78f, 0.5f), 1.6f, 11f);
            }
            P(PF("Village/Village_Bench"), hub, Quaternion.Euler(0f, half, 0f) * new Vector3(0f, 0f, 3.2f), half + 180f, 1f, Col.Keep);
            P(PF("Village/Village_Bench"), hub, Quaternion.Euler(0f, StationYaw(6) + half, 0f) * new Vector3(0f, 0f, 3.2f), StationYaw(6) + half + 180f, 1f, Col.Keep);
            foreach (float a in new[] { StationYaw(1) + half, StationYaw(5) + half })
            {
                P(PF("Flowers_2"), hub, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 5.2f), a, 0.9f, Col.Decor);
            }

            // Spawn: the scene's only StartSpawnPoint, facing north over the well
            var spawn = new GameObject(UniqueQuestsTestBootstrap.HubSpawnName);
            spawn.transform.SetParent(hub, false);
            spawn.transform.localPosition = new Vector3(0f, 0.1f, -5.2f);
            spawn.AddComponent<StartSpawnPoint>();
            var sc = spawn.AddComponent<BoxCollider>();
            sc.isTrigger = true;
            sc.size = new Vector3(2f, 2f, 2f);
            spawn.layer = 2;

            BuildPartyBoard(hub, new Vector3(-3.8f, 0f, -3.0f), spawn.transform.localPosition);
            BuildResetStation(hub, new Vector3(3.8f, 0f, -3.0f), spawn.transform.localPosition);

            // A signpost by each path: "Sister Maren (Cleric) / The Restless Chapel Yard"
            for (int i = 0; i < StationOrder.Length; i++)
            {
                CharacterClassType cls = StationOrder[i];
                float yaw = StationYaw(i);
                Vector3 at = Quaternion.Euler(0f, yaw, 0f) * new Vector3(2.7f, 0f, 9.6f);
                Signpost(hub, "Signpost_" + cls, at, yaw, StationLine1(cls), StationLine2(cls));
            }
            return hub;
        }

        private static void BuildPartyBoard(Transform hub, Vector3 at, Vector3 faceTo)
        {
            var root = new GameObject("PartyBoard");
            root.transform.SetParent(hub, false);
            root.transform.localPosition = at;
            root.transform.localRotation = FaceRotation(faceTo, at);
            Cube("Post_L", root.transform, new Vector3(-1.25f, 1.3f, 0.05f), new Vector3(0.2f, 2.6f, 0.2f), M("WoodDark"), false);
            Cube("Post_R", root.transform, new Vector3(1.25f, 1.3f, 0.05f), new Vector3(0.2f, 2.6f, 0.2f), M("WoodDark"), false);
            Cube("Board", root.transform, new Vector3(0f, 1.55f, 0.05f), new Vector3(2.4f, 1.5f, 0.12f), M("Wood"), false);
            Cube("Roof", root.transform, new Vector3(0f, 2.62f, 0f), new Vector3(2.9f, 0.12f, 0.6f), M("WoodDark"), false, new Vector3(-12f, 0f, 0f));
            string[] notes = { "Note_A", "Note_B", "Note_C", "Note_D", "Note_E" };
            for (int n = 0; n < notes.Length; n++)
            {
                float x = -0.85f + n * 0.43f;
                float y = 1.35f + (n % 2) * 0.28f;
                Cube(notes[n], root.transform, new Vector3(x, y, -0.02f), new Vector3(0.34f, 0.42f, 0.02f), M("Parchment"), false, new Vector3(0f, 0f, (n - 2) * 4f));
            }
            Label(root.transform, "Title", new Vector3(0f, 2.05f, -0.03f), "PARTY BOARD", 2.2f, new Vector2(2.2f, 0.4f), UITheme.GoldAccent, true);
            Label(root.transform, "Subtitle", new Vector3(0f, 0.72f, -0.03f), "Choose who leads", 1.5f, new Vector2(2.2f, 0.3f), UITheme.ParchmentText, false);
            SetLayer(root, 8);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.4f, 0f);
            box.size = new Vector3(2.7f, 2.8f, 0.5f);
            var board = root.AddComponent<UniqueQuestsPartyBoard>();
            var so = new SerializedObject(board);
            so.FindProperty("promptMessage").stringValue = "Choose who leads";
            so.FindProperty("interactionRadius").floatValue = 3f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildResetStation(Transform hub, Vector3 at, Vector3 faceTo)
        {
            var root = new GameObject("ResetStation");
            root.transform.SetParent(hub, false);
            root.transform.localPosition = at;
            root.transform.localRotation = FaceRotation(faceTo, at);
            GameObject altar = P(PF("Altar"), root.transform, Vector3.zero, 0f, 0.8f, Col.Keep);
            altar.name = "Altar";
            // An hourglass on the altar
            Transform glass = Group("Hourglass", root.transform, new Vector3(0f, 2.15f, 0f));
            Cyl("Base", glass, new Vector3(0f, 0f, 0f), 0.32f, 0.08f, M("WoodDark"), Vector3.zero, false);
            Cyl("Top", glass, new Vector3(0f, 0.72f, 0f), 0.32f, 0.08f, M("WoodDark"), Vector3.zero, false);
            Cyl("Sand_Low", glass, new Vector3(0f, 0.18f, 0f), 0.2f, 0.28f, M("CrystalWhite"), Vector3.zero, false);
            Cyl("Sand_High", glass, new Vector3(0f, 0.52f, 0f), 0.2f, 0.28f, M("CrystalWhite"), Vector3.zero, false);
            for (int s = 0; s < 3; s++)
            {
                Vector3 off = Quaternion.Euler(0f, s * 120f, 0f) * new Vector3(0.27f, 0.36f, 0f);
                Cyl("Rod_" + s, glass, off, 0.03f, 0.72f, M("Gold"), Vector3.zero, false);
            }
            PointL(root.transform, "Altar_Glow", new Vector3(0f, 2.8f, -0.4f), new Color(0.6f, 0.8f, 1f), 1.4f, 5f);
            Label(root.transform, "Title", new Vector3(0f, 3.35f, 0f), "RESET THE QUESTS", 2.0f, new Vector2(3f, 0.4f), UITheme.GoldAccent, true);
            SetLayer(root, 8);
            SetLayer(altar, 0); // the altar itself stays in the NavMesh's way
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.3f, 0f);
            box.size = new Vector3(1.8f, 2.6f, 1.8f);
            var reset = root.AddComponent<UniqueQuestsResetStation>();
            var so = new SerializedObject(reset);
            so.FindProperty("promptMessage").stringValue = "Reset the unique quests";
            so.FindProperty("interactionRadius").floatValue = 3f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #region Ring filler

        /// <summary>Trees and rocks between the stations and around the ring, framing each station.</summary>
        private static void BuildRingFiller(Transform root)
        {
            Transform g = Group("Ring_Filler", root);
            float half = 180f / StationOrder.Length;
            string[] trees = { "Pine_tree_2", "Tree_2", "Pine_tree", "Tree_4", "Pine_tree_2_1", "Tree_2_1" };
            for (int i = 0; i < StationOrder.Length; i++)
            {
                float a = StationYaw(i) + half;
                // Close to the hub: bushes and a rock
                for (int k = 0; k < 3; k++)
                {
                    float r = 12f + k * 4f + (float)rng.NextDouble() * 2f;
                    float da = (float)(rng.NextDouble() - 0.5) * 6f;
                    Vector3 at = Quaternion.Euler(0f, a + da, 0f) * new Vector3(0f, 0f, r);
                    string kind = k == 1 ? "Rock_1" : (k == 0 ? "Bush_1" : "Bush_2");
                    P(PF(kind), g, at, rng.Next(360), 0.8f + (float)rng.NextDouble() * 0.3f, Col.Decor);
                    P(PF("Flowers_" + (1 + rng.Next(2))), g, at + new Vector3(1.6f, 0f, 0.8f), rng.Next(360), 0.8f, Col.Decor);
                }
                // In the gap between two stations: trees
                for (float r = 33f; r < 52f; r += 5.5f)
                {
                    float da = (float)(rng.NextDouble() - 0.5) * 4f;
                    Vector3 at = Quaternion.Euler(0f, a + da, 0f) * new Vector3(0f, 0f, r);
                    P(PF(trees[rng.Next(trees.Length)]), g, at, rng.Next(360), 0.8f + (float)rng.NextDouble() * 0.35f, Col.Decor);
                }
            }
            // An outer belt of trees behind the stations
            for (float a = 0f; a < 360f; a += 7.5f)
            {
                float r = 56f + (float)rng.NextDouble() * 8f;
                Vector3 at = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, r);
                P(PF(trees[rng.Next(trees.Length)]), g, at, rng.Next(360), 0.95f + (float)rng.NextDouble() * 0.4f, Col.Decor);
            }
        }

        #endregion

        #region Stations

        private static string HeroName(CharacterClassType cls)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:CharacterClassSO"))
            {
                var so = AssetDatabase.LoadAssetAtPath<CharacterClassSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null && so.ClassType == cls && !string.IsNullOrEmpty(so.CharacterName)) return so.CharacterName;
            }
            return cls.ToString();
        }

        private static string StationLine1(CharacterClassType cls) => $"{HeroName(cls)} ({cls})";
        private static string StationLine2(CharacterClassType cls) => ClassQuests.For(cls)?.Title ?? string.Empty;

        private static void BuildStation(Transform root, CharacterClassType cls, float yaw)
        {
            var go = new GameObject(UniqueQuestsWiring.StationName(cls));
            Transform st = go.transform;
            st.SetParent(root, false);
            st.localPosition = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, RingRadius);
            st.localRotation = Quaternion.Euler(0f, yaw, 0f);

            var spawn = new GameObject("Spawn_UQ_" + cls);
            spawn.transform.SetParent(st, false);
            spawn.transform.localPosition = SpawnLocal;
            Signpost(st, "Station_Sign", new Vector3(3.4f, 0f, -10.1f), 0f, StationLine1(cls), StationLine2(cls));

            switch (cls)
            {
                case CharacterClassType.Cleric: Cleric(st); break;
                case CharacterClassType.Ranger: Ranger(st); break;
                case CharacterClassType.Barbarian: Barbarian(st); break;
                case CharacterClassType.Bard: Bard(st); break;
                case CharacterClassType.Druid: Druid(st); break;
                case CharacterClassType.Warlock: Warlock(st); break;
                case CharacterClassType.Pirate: Pirate(st); break;
            }
        }

        private static void StationGround(Transform st, Material ground, Material path, float pathEndZ)
        {
            Slab("Ground", st, new Vector3(0f, 0f, 0.5f), new Vector2(24f, 23.5f), 0f, 0.4f, ground, true);
            if (path != null)
            {
                float z0 = -11.25f;
                Slab("Trail", st, new Vector3(0f, 0f, (z0 + pathEndZ) * 0.5f), new Vector2(2.8f, pathEndZ - z0), 0.012f, 0.1f, path, false);
            }
        }

        private static Transform Anchor(Transform parent, string name, Vector3 lp, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        // ---------------------------------------------------------------- Cleric
        private static void Cleric(Transform st)
        {
            StationGround(st, M("Grass"), M("Gravel"), 4f);
            Anchor(st, "ChestSpot", new Vector3(0f, 0f, 6f));
            Giver(st, CharacterClassType.Cleric, "Assets/PREFABS/NPCs/NPC_Othelia_3dmodel.prefab", "Elder Othelia", new Vector3(-4.6f, 0f, -8.2f), 1f, false);

            // The four restless graves: mound, headstone and a dirt patch
            Vector3[] graves = { new Vector3(-6f, 0f, 0f), new Vector3(-2f, 0f, -1.5f), new Vector3(2f, 0f, -1.5f), new Vector3(6f, 0f, 0f) };
            string[] stones = { "GY_Tomb_Cross", "GY_Tomb_Round", "GY_Tomb_Pointed", "GY_Tomb_Obelisk" };
            for (int i = 0; i < 4; i++)
            {
                Transform g = Anchor(st, "Grave_" + (i + 1), graves[i]);
                Slab("Grave_Dirt", g, new Vector3(0f, 0f, 0.35f), new Vector2(1.8f, 3.4f), 0.02f, 0.05f, M("GraveDirt"), false);
                GY("GY_Grave_Mound", g, new Vector3(0f, 0f, -0.1f), 0f, 1f);
                GY(stones[i], g, new Vector3(0f, 0f, 1.45f), 0f, i == 3 ? 0.85f : 1f);
                var box = g.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.7f, 0.6f);
                box.size = new Vector3(1.3f, 1.4f, 3.1f);
            }

            // The crypt: a stone platform with its slab, framed by a gate arch, the chapel behind
            Transform crypt = Anchor(st, "Crypt", new Vector3(0f, 0f, 6f));
            Cube("Platform", crypt, new Vector3(0f, 0.15f, 0f), new Vector3(5f, 0.3f, 4.2f), M("StoneBlock"), true);
            GameObject slab = Cube("CryptSlab", crypt, new Vector3(0f, 0.42f, 0f), new Vector3(2.0f, 0.24f, 2.9f), M("StonePale"), true);
            Cube("Slab_Cross_V", slab.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.12f, 0.2f, 0.7f), M("StoneDark"), false);
            Cube("Slab_Cross_H", slab.transform, new Vector3(0f, 0.55f, 0.12f), new Vector3(0.5f, 0.2f, 0.08f), M("StoneDark"), false);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    P(PF("Pillar_ruined_2"), crypt, new Vector3(sx * 2.15f, 0.3f, sz * 1.75f), rng.Next(4) * 90f, 0.42f, Col.None);
            GameObject arch = GY("GY_Arch", st, new Vector3(0f, 0f, 9.4f), 0f, 0.9f);
            for (int s = -1; s <= 1; s += 2) Blocker(arch.transform.parent, "Arch_Pillar_Collider_" + (s < 0 ? "L" : "R"), new Vector3(s * 2.55f, 1.8f, 9.4f), new Vector3(1.05f, 3.6f, 1.2f));
            GY("GY_Chapel", st, new Vector3(0f, 0f, 16.5f), 0f, 1f);
            Blocker(st, "Chapel_Collider", new Vector3(0f, 2.6f, 16.5f), new Vector3(7f, 5.2f, 10.8f));

            // Iron-dark fence round the yard, open at the gate
            Transform fence = Group("Fence", st);
            for (int k = 0; k < 7; k++)
            {
                GY("GY_Fence", fence, new Vector3(-11.6f, 0f, -10.3f + k * 3f), -90f, 1f);
                GY("GY_Fence", fence, new Vector3(11.6f, 0f, -10.3f + k * 3f), -90f, 1f);
            }
            for (int k = 0; k < 3; k++)
            {
                GY("GY_Fence", fence, new Vector3(-11.6f + 3f + k * 3f, 0f, -10.9f), -180f, 1f);
                GY("GY_Fence", fence, new Vector3(11.6f - k * 3f, 0f, -10.9f), -180f, 1f);
            }
            foreach (Vector3 p in new[] { new Vector3(-2.3f, 0f, -10.9f), new Vector3(2.3f, 0f, -10.9f), new Vector3(-11.6f, 0f, -10.9f), new Vector3(11.6f, 0f, -10.9f), new Vector3(-11.6f, 0f, 10.7f), new Vector3(11.6f, 0f, 10.7f) })
                GY("GY_FencePost", fence, p, 0f, 1f);
            Blocker(fence, "Fence_Collider_L", new Vector3(-11.6f, 1f, 0f), new Vector3(0.4f, 2f, 22f));
            Blocker(fence, "Fence_Collider_R", new Vector3(11.6f, 1f, 0f), new Vector3(0.4f, 2f, 22f));
            Blocker(fence, "Fence_Collider_FL", new Vector3(-6.9f, 1f, -10.9f), new Vector3(9.4f, 2f, 0.4f));
            Blocker(fence, "Fence_Collider_FR", new Vector3(6.9f, 1f, -10.9f), new Vector3(9.4f, 2f, 0.4f));

            // More of the old yard: tombs to the sides, dead trees, lanterns
            Transform yard = Group("Yard_Decor", st);
            string[] kinds = { "GY_Tomb_Round", "GY_Tomb_Pointed", "GY_WoodCross", "GY_Tomb_Cross", "GY_WoodCross" };
            for (int side = -1; side <= 1; side += 2)
            {
                for (float z = -6f; z <= 8.5f; z += 3.4f)
                {
                    float x = side * (9f + (float)rng.NextDouble() * 0.8f);
                    GameObject t = GY(kinds[rng.Next(kinds.Length)], yard, new Vector3(x, 0f, z), (float)rng.NextDouble() * 16f - 8f, 0.9f);
                    t.transform.Rotate(Vector3.right, (float)rng.NextDouble() * 10f - 5f, Space.Self);
                    if (rng.NextDouble() < 0.5) GY("GY_Grave_Mound", yard, new Vector3(x, 0f, z - 1.4f), 0f, 0.85f);
                    Blocker(yard, "Tomb_Collider", new Vector3(x, 0.7f, z), new Vector3(1f, 1.4f, 0.6f));
                }
            }
            GY("GY_DeadTree_A", yard, new Vector3(-8.8f, 0f, 10f), 40f, 0.9f);
            GY("GY_DeadTree_B", yard, new Vector3(9.4f, 0f, -7.6f), 200f, 1f);
            GY("GY_Coffin_Closed", yard, new Vector3(5.6f, 0f, 4.2f), 80f, 1f);
            Blocker(yard, "Coffin_Collider", new Vector3(5.6f, 0.33f, 4.2f), new Vector3(2.1f, 0.66f, 1f));
            foreach (Vector3 l in new[] { new Vector3(-3.2f, 0f, 3.8f), new Vector3(3.2f, 0f, 3.8f) })
            {
                GY("GY_LanternPost", yard, l, l.x < 0 ? 90f : -90f, 1f);
                Blocker(yard, "Lantern_Collider", l + Vector3.up * 1.2f, new Vector3(0.3f, 2.4f, 0.3f));
                PointL(yard, "Spirit_Lantern", l + new Vector3(l.x < 0 ? 0.8f : -0.8f, 1.8f, 0f), new Color(0.55f, 0.75f, 1f), 1.6f, 8f);
            }
            PointL(st, "Graves_Glow", new Vector3(0f, 3.5f, -0.5f), new Color(0.55f, 0.72f, 1f), 1.2f, 13f);
            PointL(st, "Gate_Lamp", new Vector3(-2.3f, 2.6f, -11f), new Color(1f, 0.75f, 0.45f), 1.2f, 7f);
        }

        // ---------------------------------------------------------------- Ranger
        private static void Ranger(Transform st)
        {
            StationGround(st, M("GrassDark"), null, 0f);
            Anchor(st, "ChestSpot", new Vector3(0f, 0f, 8f));
            Giver(st, CharacterClassType.Ranger, "Assets/Characters/NPC_UBC/ForestHermit/NPC_ForestHermit.prefab", "Old Hermit", new Vector3(-4.8f, 0f, -8.6f), 1.65f, true);
            P(PF("Log_1"), st, new Vector3(-6.6f, 0f, -7.6f), 70f, 1f, Col.Keep, null, 0.33f);
            P(PF("Village/Village_Woodpile"), st, new Vector3(-9.2f, 0f, -8.4f), 90f, 0.8f, Col.Keep);

            // The trail: a centre line and three forks, each with a left and a right branch
            Transform trail = Group("Trail", st);
            Slab("Trail_Main", trail, new Vector3(0f, 0f, -1.6f), new Vector2(3.6f, 19.4f), 0.012f, 0.1f, M("Dirt"), false);
            float[] forkZ = { -6f, -1f, 4f };
            for (int f = 0; f < 3; f++)
            {
                float z = forkZ[f];
                Transform fork = Anchor(st, "Fork_" + (f + 1), new Vector3(0f, 0f, z));
                Cube("Track_Stone", fork, new Vector3(-2.1f, 0.06f, -0.6f), new Vector3(0.7f, 0.12f, 0.6f), M("Rock"), false, new Vector3(0f, 25f, 0f));
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 end = new Vector3(s * 4f, 0f, z + 2.5f);
                    Transform endT = Anchor(st, "Fork_" + (f + 1) + (s < 0 ? "_L" : "_R"), end);
                    float yaw = Mathf.Atan2(s * 4f, 2.5f) * Mathf.Rad2Deg;
                    GameObject b = Slab("Branch_" + (f + 1) + (s < 0 ? "_L" : "_R"), trail, new Vector3(s * 2.2f, 0f, z + 1.35f), new Vector2(1.5f, 5.2f), 0.014f + f * 0.001f, 0.1f, M("Dirt"), false);
                    b.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    // The branch runs out at a fallen log
                    P(PF("Log_2"), endT, new Vector3(s * 1.1f, 0f, 0.9f), yaw + 90f, 1.1f, Col.Keep, null, 0.14f);
                }
            }
            // Bushes and ferns between the branches (the "tree walls"), dense trees down both sides
            Transform walls = Group("Tree_Walls", st);
            foreach (float z in new[] { -7.6f, -2.6f, 2.4f, 7.2f })
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    P(PF(z > 7f ? "Fern" : "Bush_1"), walls, new Vector3(s * 3.2f, 0f, z), rng.Next(360), 0.75f, Col.Keep);
                    P(PF("Bush_2"), walls, new Vector3(s * 5.6f, 0f, z + 0.3f), rng.Next(360), 1.0f, Col.Keep);
                    P(PF("Fern"), walls, new Vector3(s * 7.2f, 0f, z - 0.4f), rng.Next(360), 0.7f, Col.Decor);
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                for (float z = -9.5f; z <= 11f; z += 3.4f)
                {
                    string kind = rng.NextDouble() < 0.6 ? "Pine_tree_2" : "Tree_2";
                    P(PF(kind), walls, new Vector3(s * (9.6f + (float)rng.NextDouble()), 0f, z), rng.Next(360), 0.8f + (float)rng.NextDouble() * 0.3f, Col.Keep);
                }
            }
            for (float x = -7f; x <= 7f; x += 3.5f)
            {
                if (Mathf.Abs(x) < 1f) continue;
                P(PF("Pine_tree_2"), walls, new Vector3(x, 0f, 11.6f + (float)rng.NextDouble()), rng.Next(360), 0.9f, Col.Keep);
            }
            foreach (Vector3 p in new[] { new Vector3(-7.5f, 0f, -4.5f), new Vector3(7f, 0f, 0.5f), new Vector3(-7f, 0f, 5.5f), new Vector3(6.8f, 0f, -9f) })
                P(PF("Mushroom_" + (1 + rng.Next(4))), walls, p, rng.Next(360), 0.6f, Col.Decor);
            P(PF("Stump"), walls, new Vector3(6.5f, 0f, 9.8f), 20f, 0.8f, Col.Keep);

            // The cache tree: a tall dead tree with a branch reaching over the chest spot
            Transform cache = Anchor(st, "CacheTree", new Vector3(0f, 0f, 9f));
            GY("GY_DeadTree_B", cache, new Vector3(0f, 0f, 0.8f), 180f, 1.15f);
            Blocker(cache, "Trunk_Collider", new Vector3(0f, 2f, 0.8f), new Vector3(0.8f, 4f, 0.8f));
            GameObject branch = Cyl("Cache_Branch", cache, new Vector3(0f, 4.2f, 0f), 0.13f, 2.4f, M("Bark"), new Vector3(78f, 0f, 0f), false);
            branch.name = "Cache_Branch";
            Anchor(cache, "Rope_Point", new Vector3(0f, 3.95f, -1.0f));
            PointL(st, "Glade_Sun", new Vector3(0f, 6f, 2f), new Color(1f, 0.92f, 0.7f), 1.0f, 16f);
        }

        // ---------------------------------------------------------------- Barbarian
        private static void Barbarian(Transform st)
        {
            StationGround(st, M("Gravel"), M("Dirt"), 6f);
            Anchor(st, "ChestSpot", new Vector3(0f, 0f, 10.5f));
            Giver(st, CharacterClassType.Barbarian, "Assets/PREFABS/NPCs/NPC_Baldur_Smith.prefab", "Baldur the Smith", new Vector3(-4.8f, 0f, -8f), 1f, false);

            // The mine: the pack's mine entrance set into a rocky slope, mouth at z ~ 9.3
            Transform mine = Anchor(st, "Mine", new Vector3(0f, 0f, 10f));
            GameObject model = P(PF("Mine"), mine, new Vector3(0f, 0f, 5.0f), 180f, 1f, Col.None);
            model.name = "Mine_Model";
            Slab("Mine_Floor", mine, new Vector3(0f, 0f, 0.3f), new Vector2(5.4f, 3.4f), 0.02f, 0.1f, M("MudDark"), false);
            Blocker(mine, "Mine_Side_L", new Vector3(-4.3f, 2.5f, 5.5f), new Vector3(3f, 5f, 8f));
            Blocker(mine, "Mine_Side_R", new Vector3(4.3f, 2.5f, 5.5f), new Vector3(3f, 5f, 8f));
            Blocker(mine, "Mine_Back", new Vector3(0f, 2.5f, 6.8f), new Vector3(6f, 5f, 4f));
            // Rock shoulders either side of the boulders, so nobody walks round them to the mouth
            for (int s = -1; s <= 1; s += 2)
            {
                P(PF("Rock_3"), mine, new Vector3(s * 4.9f, 0f, -0.2f), 60f * s, 0.72f, Col.None, M("Rock"));
                Blocker(mine, s < 0 ? "Shoulder_L" : "Shoulder_R", new Vector3(s * 4.65f, 1.5f, -0.15f), new Vector3(3.7f, 3f, 3.3f));
            }
            PointL(mine, "Mine_Lamp", new Vector3(0f, 2.6f, 0.6f), new Color(1f, 0.7f, 0.4f), 1.8f, 7f);

            // Three boulders sealing it (Boulder_3 behind the two)
            Vector3[] boulders = { new Vector3(-1.6f, 0f, 7f), new Vector3(1.6f, 0f, 7f), new Vector3(0f, 0f, 8.2f) };
            string[] kinds = { "Rock_3", "Rock_3", "Rock_1" };
            float[] scales = { 0.55f, 0.52f, 0.85f };
            for (int i = 0; i < 3; i++)
            {
                Transform b = Anchor(st, "Boulder_" + (i + 1), boulders[i]);
                P(PF(kinds[i]), b, Vector3.zero, 40f + i * 70f, scales[i], Col.None, M("Rock"));
                AddBoundsBox(b.gameObject, 0.9f);
            }

            // Rails out of the mine, a tipped trolley, mining clutter
            Transform yard = Group("Mine_Yard", st);
            P(PF("Railway_1"), yard, new Vector3(0f, 0f, 3.2f), 0f, 1f, Col.Decor);
            P(PF("Railway_2"), yard, new Vector3(0f, 0f, -1.8f), 0f, 1f, Col.Decor);
            GameObject trolley = P(PF("Trolley"), yard, new Vector3(3.6f, 0f, 0.4f), 18f, 1f, Col.Keep, null, 0.35f);
            trolley.transform.localRotation = Quaternion.Euler(0f, 18f, 24f);
            P(PF("Trolley_wheel"), yard, new Vector3(5.2f, 0.33f, -1.2f), 70f, 1f, Col.Decor);
            P(PF("Barrel"), yard, new Vector3(-4.2f, 0f, 4.6f), 10f, 0.8f, Col.Keep);
            P(PF("Box_1"), yard, new Vector3(-5.6f, 0f, 3.4f), 30f, 0.7f, Col.Keep, null, 0.14f);
            P(PF("Box_2"), yard, new Vector3(4.8f, 0f, 5.2f), -20f, 0.7f, Col.Keep, null, 0.14f);
            P(PF("Village/Village_Woodpile"), yard, new Vector3(-6.4f, 0f, -2.6f), 0f, 0.9f, Col.Keep);
            P(PF("Anvil"), yard, new Vector3(5.6f, 0f, -4.4f), 60f, 0.7f, Col.Keep);
            P(PF("Hammer"), yard, new Vector3(5.6f, 0.82f, -4.2f), 20f, 0.4f, Col.Decor, null, 0.24f);
            foreach (Vector3 l in new[] { new Vector3(-6.8f, 0f, 3.8f), new Vector3(6.8f, 0f, 3.8f) })
            {
                GY("GY_LanternPost", yard, l, l.x < 0 ? 90f : -90f, 1f);
                Blocker(yard, "Lantern_Collider", l + Vector3.up * 1.2f, new Vector3(0.3f, 2.4f, 0.3f));
                PointL(yard, "Lantern_Light", l + new Vector3(l.x < 0 ? 0.8f : -0.8f, 1.8f, 0f), new Color(1f, 0.72f, 0.42f), 1.6f, 8f);
            }

            // The rocky slope: big rocks down the sides and stacked up behind the mine
            Transform slope = Group("Rocky_Slope", st);
            RockAt(slope, "Rock_2", new Vector3(-9.6f, 0f, 7.5f), 1.15f);
            RockAt(slope, "Rock_2", new Vector3(9.8f, 0f, 8f), 1.2f);
            RockAt(slope, "Rock_3", new Vector3(-10f, 0f, 1.5f), 1.0f);
            RockAt(slope, "Rock_3", new Vector3(10.2f, 0f, 1f), 0.95f);
            RockAt(slope, "Rock_4", new Vector3(-10.2f, 0f, -4.5f), 0.9f);
            RockAt(slope, "Rock_4", new Vector3(10.2f, 0f, -5.5f), 0.8f);
            RockAt(slope, "Rock_1", new Vector3(-9.8f, 0f, -9.2f), 0.9f);
            RockAt(slope, "Rock_1", new Vector3(9.6f, 0f, -9.4f), 0.8f);
            RockAt(slope, "Rock_2", new Vector3(-6.5f, 0f, 12.8f), 1.3f);
            RockAt(slope, "Rock_2", new Vector3(6.8f, 0f, 12.6f), 1.3f);
            RockAt(slope, "Rock_3", new Vector3(0f, 2.2f, 15f), 1.5f);
            P(PF("Bush_2_snowy"), slope, new Vector3(-7.6f, 0f, -0.5f), 30f, 0.9f, Col.Decor);
            P(PF("Bush_2"), slope, new Vector3(7.8f, 0f, 4.5f), 30f, 0.9f, Col.Decor);
            PointL(st, "Slope_Fill", new Vector3(0f, 6f, 0f), new Color(1f, 0.9f, 0.75f), 0.8f, 16f);
        }

        // ---------------------------------------------------------------- Bard
        private static void Bard(Transform st)
        {
            StationGround(st, M("GrassNight"), M("PathNight"), -2.5f);
            Anchor(st, "ChestSpot", new Vector3(0f, 0f, 11.3f));
            Giver(st, CharacterClassType.Bard, "Assets/Characters/BlondeElf/BlondeElf.prefab", "The Blonde Elf", new Vector3(-5f, 0f, -7.6f), 1f, true);

            // The echo stone on its round dais, five singing stones on a 5 m circle round it
            Cyl("Dais", st, new Vector3(0f, 0.03f, 2f), 1.8f, 0.06f, M("StonePale"), Vector3.zero, false);
            Cyl("Ring_Path", st, new Vector3(0f, 0.015f, 2f), 6.2f, 0.02f, M("PathNight"), Vector3.zero, false);
            Cyl("Ring_Grass", st, new Vector3(0f, 0.02f, 2f), 4.1f, 0.02f, M("GrassNight"), Vector3.zero, false);
            Transform echo = Anchor(st, "EchoStone", new Vector3(0f, 0f, 2f));
            P(PF("Pillar_ruined_2"), echo, Vector3.zero, 0f, 1.25f, Col.None, M("StonePale"));
            P(PF("Crystal_3"), echo, new Vector3(0f, 2.1f, 0f), 0f, 0.75f, Col.None, M("CrystalWhite"));
            Blocker(echo, "Echo_Collider", new Vector3(0f, 1.6f, 0f), new Vector3(1.6f, 3.2f, 1.6f));
            PointL(echo, "Echo_Glow", new Vector3(0f, 3.4f, -0.6f), new Color(0.75f, 0.9f, 1f), 1.6f, 6f);

            float[] angles = { 252f, 324f, 36f, 108f, 180f };
            Color[] notes = { new Color(0.98f, 0.38f, 0.36f), new Color(0.99f, 0.76f, 0.30f), new Color(0.46f, 0.92f, 0.50f), new Color(0.40f, 0.66f, 1f), new Color(0.78f, 0.48f, 1f) };
            for (int i = 0; i < 5; i++)
            {
                Vector3 at = new Vector3(0f, 0f, 2f) + Quaternion.Euler(0f, angles[i], 0f) * new Vector3(0f, 0f, 5f);
                Transform s = Anchor(st, "Stone_" + (i + 1), at, angles[i] + 180f);
                P(PF("Rock_1"), s, Vector3.zero, 30f * i, 0.45f, Col.None, M("Rock"));
                P(PF("Crystal_" + (i + 1)), s, new Vector3(0f, 0.3f, 0f), 15f * i, 1.15f, Col.None, M("Note" + (i + 1)));
                Blocker(s, "Stone_Collider", new Vector3(0f, 1.2f, 0f), new Vector3(1.4f, 2.4f, 1.4f));
                PointL(s, "Stone_Glow", new Vector3(0f, 1.4f, 0f), notes[i], 1.1f, 4.5f);
            }

            // The elven vault: two slender pillars and a pale lintel in a rock face, a stone door, an alcove behind
            Transform vault = Anchor(st, "VaultArch", new Vector3(0f, 0f, 10f));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                GameObject pil = P(PF("Pillar"), vault, new Vector3(sx * 2.3f, 0f, 0f), 0f, 1f, Col.None, M("StonePale"));
                pil.transform.localScale = new Vector3(0.75f, 1f, 0.75f);
                Blocker(vault, "Pillar_Collider", new Vector3(sx * 2.3f, 2.3f, 0f), new Vector3(1.1f, 4.6f, 1.1f));
                P(PF("Crystal_2"), vault, new Vector3(sx * 2.3f, 4.6f, 0f), 0f, 0.4f, Col.None, M("CrystalWhite"));
            }
            Cube("Lintel", vault, new Vector3(0f, 4.95f, 0f), new Vector3(6.2f, 0.7f, 1.3f), M("StonePale"), false);
            Cube("Lintel_Cap", vault, new Vector3(0f, 5.55f, 0f), new Vector3(3.2f, 0.5f, 1.1f), M("StonePale"), false);
            P(PF("Crystal_4"), vault, new Vector3(0f, 5.8f, 0f), 0f, 0.55f, Col.None, M("Note4"));
            Transform door = Anchor(vault, "VaultDoor", new Vector3(0f, 0f, 0.1f));
            var doorBox = door.gameObject.AddComponent<BoxCollider>();
            doorBox.center = new Vector3(0f, 2.1f, 0f);
            doorBox.size = new Vector3(3.4f, 4.2f, 0.35f);
            Cube("Door_Slab", door, new Vector3(0f, 2.1f, 0f), new Vector3(3.4f, 4.2f, 0.35f), M("StoneBlock"), false);
            Cyl("Door_Rune", door, new Vector3(0f, 2.4f, -0.19f), 0.55f, 0.04f, M("RuneBlue"), new Vector3(90f, 0f, 0f), false);
            Cube("Door_Seam", door, new Vector3(0f, 2.1f, -0.18f), new Vector3(0.05f, 4.0f, 0.04f), M("RuneBlue"), false);
            // Alcove behind the door (the chest's place) and the rock face round it
            Slab("Alcove_Floor", vault, new Vector3(0f, 0f, 1.35f), new Vector2(3.2f, 2.6f), 0.03f, 0.1f, M("StonePale"), false);
            Cube("Alcove_Wall_L", vault, new Vector3(-1.95f, 2.3f, 1.4f), new Vector3(0.5f, 4.6f, 2.7f), M("StonePale"), true);
            Cube("Alcove_Wall_R", vault, new Vector3(1.95f, 2.3f, 1.4f), new Vector3(0.5f, 4.6f, 2.7f), M("StonePale"), true);
            Cube("Alcove_Back", vault, new Vector3(0f, 2.3f, 2.85f), new Vector3(4.4f, 4.6f, 0.5f), M("StonePale"), true);
            Cube("Alcove_Roof", vault, new Vector3(0f, 4.65f, 1.4f), new Vector3(4.4f, 0.3f, 3.2f), M("StonePale"), false);
            PointL(vault, "Vault_Glow", new Vector3(0f, 3.4f, -1.6f), new Color(0.55f, 0.75f, 1f), 1.8f, 8f);
            RockAt(st, "Rock_2", new Vector3(-6.2f, 0f, 12.2f), 1.1f);
            RockAt(st, "Rock_2", new Vector3(6.4f, 0f, 12.0f), 1.15f);
            RockAt(st, "Rock_3", new Vector3(0f, 0f, 14.6f), 1.5f);

            // The glade: trees round the edge, flowers, fireflies, cold moonlight from local lights
            Transform glade = Group("Glade", st);
            for (int s = -1; s <= 1; s += 2)
            {
                for (float z = -9f; z <= 8f; z += 4.2f)
                    P(PF(rng.NextDouble() < 0.5 ? "Tree_4" : "Tree_2"), glade, new Vector3(s * (10.2f + (float)rng.NextDouble()), 0f, z), rng.Next(360), 0.6f + (float)rng.NextDouble() * 0.2f, Col.Keep);
            }
            for (int k = 0; k < 14; k++)
            {
                float a = (float)rng.NextDouble() * 360f;
                float r = 7.2f + (float)rng.NextDouble() * 2.2f;
                Vector3 at = new Vector3(0f, 0f, 2f) + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, r);
                if (at.z > 8.5f || at.z < -9f || Mathf.Abs(at.x) > 9.5f) continue;
                P(PF(k % 3 == 0 ? "Flowers_1" : k % 3 == 1 ? "Flowers_2" : "Grass_2"), glade, at, rng.Next(360), 0.8f, Col.Decor);
            }
            for (int k = 0; k < 26; k++)
            {
                Vector3 at = new Vector3((float)(rng.NextDouble() - 0.5) * 18f, 0.7f + (float)rng.NextDouble() * 1.8f, -7f + (float)rng.NextDouble() * 16f);
                GameObject fly = Sphere("Firefly", glade, at, 0.07f, M("Firefly"));
                fly.layer = 2;
            }
            PointL(st, "Moon_Left", new Vector3(-6f, 9f, -2f), new Color(0.5f, 0.6f, 1f), 1.8f, 20f);
            PointL(st, "Moon_Entrance", new Vector3(0f, 7f, -7f), new Color(0.45f, 0.55f, 1f), 1.2f, 14f);
            PointL(st, "Moon_Right", new Vector3(6f, 9f, 6f), new Color(0.5f, 0.6f, 1f), 1.4f, 20f);
        }

        // ---------------------------------------------------------------- Druid
        private static void Druid(Transform st)
        {
            StationGround(st, M("GrassDry"), M("Dirt"), 0.5f);
            Anchor(st, "ChestSpot", new Vector3(0f, 0f, 8.4f));
            Giver(st, CharacterClassType.Druid, "Assets/PREFABS/NPCs/NPC_Mirabel_3dmodel.prefab", "Mirabel the Herbalist", new Vector3(-4.8f, 0f, -8f), 1f, false);

            // The wounded wolf
            Transform wolf = Anchor(st, "Wolf", new Vector3(0f, 0f, 3.5f));
            GameObject wv = P("Assets/PREFABS/Characters/Visual_Enemy_Wolf.prefab", wolf, Vector3.zero, 0f, 1f, Col.None);
            wv.name = "Wolf_Visual";
            wv.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Cyl("Bolt", wolf, new Vector3(0.45f, 1.0f, 0.2f), 0.03f, 0.7f, M("WoodDark"), new Vector3(0f, 0f, 55f), false);

            // The dried pond
            Transform pond = Group("Dried_Pond", st, new Vector3(5.4f, 0f, -1.8f));
            Cyl("Pond_Mud", pond, new Vector3(0f, 0.012f, 0f), 3.1f, 0.03f, M("Mud"), Vector3.zero, false);
            Cyl("Pond_Bed", pond, new Vector3(0f, 0.02f, 0f), 2.1f, 0.03f, M("MudDark"), Vector3.zero, false);
            for (int k = 0; k < 9; k++)
            {
                Vector3 at = Quaternion.Euler(0f, k * 40f + 10f, 0f) * new Vector3(0f, 0f, 3.15f);
                P(PF("Rock_1"), pond, at, rng.Next(360), 0.16f + (float)rng.NextDouble() * 0.08f, Col.Decor, M("Rock"));
            }

            // The hollow oak: a ring of bark slabs open to the front, a dead crown on top, brambles over the mouth
            Transform oak = Anchor(st, "HollowOak", new Vector3(0f, 0f, 9.5f));
            float[] slabs = { 0f, 45f, -45f, 90f, -90f, 135f, -135f };
            for (int i = 0; i < slabs.Length; i++)
            {
                float a = slabs[i];
                Vector3 at = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 2f);
                float h = 4.4f + (float)rng.NextDouble() * 1.2f;
                Cube("Bark_Slab_" + i, oak, at + Vector3.up * h * 0.5f, new Vector3(1.75f, h, 0.55f), M("BarkDead"), true, new Vector3((float)(rng.NextDouble() - 0.5) * 6f, a, 0f));
                P(PF("Log_3"), oak, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0.12f, 2.7f), a + 90f, 0.9f, Col.Decor, M("BarkDead"));
            }
            Cyl("Hollow_Floor", oak, new Vector3(0f, 0.025f, 0f), 1.9f, 0.04f, M("Hollow"), Vector3.zero, false);
            Cyl("Hollow_Top", oak, new Vector3(0f, 4.3f, 0f), 2.1f, 0.3f, M("BarkDead"), Vector3.zero, false);
            GY("GY_DeadTree_A", oak, new Vector3(0f, 4.2f, 0.4f), 0f, 1.1f);
            Transform brambles = Group("Brambles", oak, new Vector3(0f, 0f, -1.7f));
            for (int k = 0; k < 7; k++)
            {
                float x = -1.2f + k * 0.4f;
                Cyl("Thorn_" + k, brambles, new Vector3(x, 1.0f + (k % 3) * 0.35f, 0f), 0.06f, 2.6f, M("WoodDark"), new Vector3(0f, 0f, (k % 2 == 0 ? 1f : -1f) * (40f + k * 6f)), false);
            }
            GY("GY_DeadTree_B", brambles, new Vector3(0.6f, 0f, -0.1f), 40f, 0.3f);
            GY("GY_DeadTree_B", brambles, new Vector3(-0.7f, 0f, 0f), 200f, 0.26f);
            Blocker(brambles, "Brambles_Collider", new Vector3(0f, 1.2f, 0f), new Vector3(2.8f, 2.4f, 0.6f));

            // Withered now ...
            Transform dead = Group("DeadProps", st);
            Vector3[] treeSpots = { new Vector3(-8.2f, 0f, 6.2f), new Vector3(8.6f, 0f, 8.2f), new Vector3(-9f, 0f, -3f), new Vector3(9.2f, 0f, -7.2f), new Vector3(-5.2f, 0f, 10.6f), new Vector3(5.4f, 0f, 11f) };
            for (int i = 0; i < treeSpots.Length; i++) GY(i % 2 == 0 ? "GY_DeadTree_A" : "GY_DeadTree_B", dead, treeSpots[i], rng.Next(360), 0.85f + (float)rng.NextDouble() * 0.2f);
            Vector3[] bushSpots = { new Vector3(-6f, 0f, 0.5f), new Vector3(3.4f, 0f, 6.8f), new Vector3(-3.2f, 0f, -4.2f), new Vector3(7.4f, 0f, 3.2f), new Vector3(-7.4f, 0f, -7f), new Vector3(4.2f, 0f, -8.4f) };
            foreach (Vector3 b in bushSpots) GY("GY_DeadTree_B", dead, b, rng.Next(360), 0.28f);
            P(PF("Stump"), dead, new Vector3(-2.8f, 0f, 6.6f), 30f, 0.7f, Col.Decor);
            P(PF("Log_1"), dead, new Vector3(6.8f, 0f, 6.2f), 50f, 1f, Col.Decor, null, 0.33f);

            // ... green again when the wolf is mended (full size here; the quest shrinks them at start)
            Transform green = Group("Regrowth", st);
            string[] greenTrees = { "Tree_2", "Tree_4", "Tree_2_1", "Tree_4", "Tree_2", "Tree_2_1" };
            for (int i = 0; i < treeSpots.Length; i++) P(PF(greenTrees[i]), green, treeSpots[i] + new Vector3(0.4f, 0f, 0.3f), rng.Next(360), 0.62f, Col.Decor);
            foreach (Vector3 b in bushSpots) P(PF(rng.NextDouble() < 0.5 ? "Bush_1" : "Bush_2"), green, b + new Vector3(0.3f, 0f, 0f), rng.Next(360), 0.85f, Col.Decor);
            for (int k = 0; k < 12; k++)
            {
                Vector3 at = new Vector3((float)(rng.NextDouble() - 0.5) * 18f, 0f, -8f + (float)rng.NextDouble() * 15f);
                if (Mathf.Abs(at.x) < 1.6f) at.x += 3f;
                P(PF(k % 3 == 0 ? "Flowers_1" : k % 3 == 1 ? "Flowers_2" : "Fern"), green, at, rng.Next(360), k % 3 == 2 ? 0.6f : 0.85f, Col.Decor);
            }
            GameObject water = Cyl("Pond_Water", green, new Vector3(5.4f, 0.05f, -1.8f), 2.9f, 0.04f, M("PondWater"), Vector3.zero, false);
            water.layer = 2;
            P(PF("Plant"), green, new Vector3(3.8f, 0f, 0.4f), 0f, 0.8f, Col.Decor);

            // Edge of the grove
            RockAt(st, "Rock_4", new Vector3(-10.6f, 0f, 1.5f), 0.8f);
            RockAt(st, "Rock_3", new Vector3(10.6f, 0f, 2.6f), 0.7f);
            RockAt(st, "Rock_1", new Vector3(-10.4f, 0f, -9.6f), 0.8f);
            PointL(st, "Grove_Light", new Vector3(0f, 6f, 3f), new Color(1f, 0.85f, 0.6f), 1.0f, 16f);
        }

        // ---------------------------------------------------------------- Warlock
        private static void Warlock(Transform st)
        {
            StationGround(st, M("DarkSoil"), M("PathDark"), -3f);
            Anchor(st, "ChestSpot", new Vector3(0f, 0f, 3f));
            Giver(st, CharacterClassType.Warlock, "Assets/PREFABS/Characters/Visual_NPC_Pip_Ghost.prefab", "Pip the Peddler", new Vector3(-4.8f, 0f, -8f), 1f, true);

            // The summoning circle where the hoard appears
            Cyl("Circle_Rim", st, new Vector3(0f, 0.015f, 3f), 2.9f, 0.03f, M("RuneViolet"), Vector3.zero, false);
            Cyl("Circle_Stone", st, new Vector3(0f, 0.025f, 3f), 2.65f, 0.03f, M("StoneDark"), Vector3.zero, false);
            Cyl("Circle_Inner", st, new Vector3(0f, 0.035f, 3f), 0.9f, 0.03f, M("RuneViolet"), Vector3.zero, false);
            Cyl("Circle_Core", st, new Vector3(0f, 0.045f, 3f), 0.75f, 0.03f, M("StoneDark"), Vector3.zero, false);
            PointL(st, "Circle_Glow", new Vector3(0f, 1.5f, 3f), new Color(0.7f, 0.35f, 1f), 1.6f, 7f);

            // Three sigil stones: ruined pillars with violet crystals at their feet
            Vector3[] sigils = { new Vector3(0f, 0f, 7f), new Vector3(-4.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f) };
            string[] pillars = { "Pillar_ruined_1", "Pillar_ruined_2", "Pillar_ruined_1" };
            for (int i = 0; i < 3; i++)
            {
                Transform s = Anchor(st, "Sigil_" + (i + 1), sigils[i]);
                P(PF(pillars[i]), s, Vector3.zero, i * 70f, i == 1 ? 1.5f : 1.1f, Col.None, M("StoneDark"));
                P(PF("Crystal_" + (1 + i)), s, new Vector3(0.75f, 0f, -0.45f), i * 50f, 0.55f, Col.None, M("CrystalViolet"));
                Cyl("Sigil_Disc", s, new Vector3(0f, 0.02f, 0f), 1.15f, 0.03f, M("RuneViolet"), Vector3.zero, false);
                Blocker(s, "Sigil_Collider", new Vector3(0f, 1.6f, 0f), new Vector3(1.6f, 3.2f, 1.6f));
                PointL(s, "Sigil_Glow", new Vector3(0f, 1.8f, -0.8f), new Color(0.68f, 0.35f, 1f), 1.4f, 5f);
            }

            // The hollow's rock walls, cauldron, crystals, mushrooms
            Transform hollow = Group("Hollow", st);
            Vector3[] rocks = { new Vector3(-10.4f, 0f, -7f), new Vector3(-10.8f, 0f, -1f), new Vector3(-10.4f, 0f, 5.5f), new Vector3(-8f, 0f, 11.2f), new Vector3(-1.5f, 0f, 12.6f),
                                new Vector3(5f, 0f, 12f), new Vector3(10.4f, 0f, 9f), new Vector3(10.8f, 0f, 2f), new Vector3(10.4f, 0f, -5f), new Vector3(9.6f, 0f, -10.2f), new Vector3(-9.8f, 0f, -10.6f) };
            string[] rk = { "Rock_2", "Rock_3", "Rock_4" };
            for (int i = 0; i < rocks.Length; i++) RockAt(hollow, rk[i % 3], rocks[i], 0.9f + (float)rng.NextDouble() * 0.35f, M("RockDark"));
            P(PF("Cauldron"), hollow, new Vector3(5.8f, 0f, -5.2f), 20f, 0.9f, Col.Keep);
            Cyl("Brew", hollow, new Vector3(5.8f, 1.28f, -5.2f), 0.72f, 0.04f, M("BrewGreen"), Vector3.zero, false);
            PointL(hollow, "Brew_Glow", new Vector3(5.8f, 2.2f, -5.2f), new Color(0.4f, 1f, 0.4f), 1.4f, 5f);
            Vector3[] crystals = { new Vector3(-8.2f, 0f, 4f), new Vector3(8.4f, 0f, 6.4f), new Vector3(-7.2f, 0f, -4.4f), new Vector3(7.8f, 0f, -0.8f), new Vector3(-2.6f, 0f, 10.6f), new Vector3(3.2f, 0f, 10.2f) };
            for (int i = 0; i < crystals.Length; i++)
            {
                P(PF("Crystal_" + (1 + i % 5)), hollow, crystals[i], rng.Next(360), 0.7f + (float)rng.NextDouble() * 0.4f, Col.Keep, M("CrystalViolet"));
                P(PF("Crystal_" + (1 + (i + 2) % 5)), hollow, crystals[i] + new Vector3(0.7f, 0f, 0.4f), rng.Next(360), 0.45f, Col.Decor, M("CrystalViolet"));
                if (i % 2 == 0) PointL(hollow, "Crystal_Glow", crystals[i] + Vector3.up * 1.6f, new Color(0.62f, 0.3f, 1f), 1.2f, 5f);
            }
            for (int k = 0; k < 12; k++)
            {
                Vector3 at = new Vector3((float)(rng.NextDouble() - 0.5) * 17f, 0f, -9f + (float)rng.NextDouble() * 19f);
                if (Mathf.Abs(at.x) < 2.5f && at.z < 0f) at.x += 4f * Mathf.Sign(at.x + 0.01f);
                if ((at - new Vector3(0f, 0f, 3f)).magnitude < 3.2f) continue;
                P(PF("Mushroom_" + (1 + rng.Next(4))), hollow, at, rng.Next(360), 0.5f + (float)rng.NextDouble() * 0.3f, Col.Decor);
            }
            GY("GY_DeadTree_B", hollow, new Vector3(-7.6f, 0f, 8.4f), 120f, 0.9f);
            GY("GY_DeadTree_A", hollow, new Vector3(8f, 0f, -8.4f), 300f, 0.8f);
            PointL(st, "Hollow_Dark_Fill", new Vector3(0f, 7f, 2f), new Color(0.45f, 0.35f, 0.75f), 1.0f, 18f);
        }

        // ---------------------------------------------------------------- Pirate
        private static void Pirate(Transform st)
        {
            // Sand round a lake (x 0..12, z -4..8); the cove strip at the back
            Slab("Ground_Sand_West", st, new Vector3(-6f, 0f, 0.5f), new Vector2(12f, 23.5f), 0f, 0.4f, M("Sand"), true);
            Slab("Ground_Sand_Front", st, new Vector3(6f, 0f, -7.625f), new Vector2(12f, 7.25f), 0f, 0.4f, M("Sand"), true);
            Slab("Ground_Sand_Back", st, new Vector3(6f, 0f, 10.125f), new Vector2(12f, 4.25f), 0f, 0.4f, M("Sand"), true);
            GameObject water = Slab("Lake_Water", st, new Vector3(6.8f, 0f, 2f), new Vector2(13.6f, 12.2f), -0.07f, 0.05f, M("Water"), false);
            water.layer = 2;
            Anchor(st, "ChestSpot", new Vector3(8f, 0f, 11f));
            Giver(st, CharacterClassType.Pirate, "Assets/PREFABS/NPCs/NPC_Barnaby_3dmodel.prefab", "Innkeeper Barnaby", new Vector3(-1.4f, 0f, -7.9f), 1f, false);

            // Pebbles and tufts along the shore so the lake's edge is not a ruler line
            Transform edge = Group("Shore_Edge", st);
            for (float x = 0.8f; x < 12f; x += 1.7f)
            {
                P(PF("Rock_1"), edge, new Vector3(x + (float)rng.NextDouble() * 0.6f, -0.1f, -4.1f + (float)rng.NextDouble() * 0.3f), rng.Next(360), 0.18f + (float)rng.NextDouble() * 0.12f, Col.Decor, M("RockSea"));
                P(PF("Rock_1"), edge, new Vector3(x + (float)rng.NextDouble() * 0.6f, -0.1f, 8.0f + (float)rng.NextDouble() * 0.3f), rng.Next(360), 0.16f + (float)rng.NextDouble() * 0.12f, Col.Decor, M("RockSea"));
                if (rng.NextDouble() < 0.6) P(PF("Grass_" + (1 + rng.Next(3))), edge, new Vector3(x + 0.8f, 0f, -4.7f), rng.Next(360), 0.8f, Col.Decor);
            }
            for (float z = -3.4f; z < 8f; z += 1.6f)
            {
                P(PF("Rock_1"), edge, new Vector3(0.05f + (float)rng.NextDouble() * 0.3f, -0.1f, z), rng.Next(360), 0.16f + (float)rng.NextDouble() * 0.12f, Col.Decor, M("RockSea"));
            }

            // The chart board
            Transform chart = Anchor(st, "Chart", new Vector3(-3f, 0f, -6f), -20f);
            Cube("Post_L", chart, new Vector3(-0.8f, 0.9f, 0.05f), new Vector3(0.14f, 1.8f, 0.14f), M("WoodDark"), false);
            Cube("Post_R", chart, new Vector3(0.8f, 0.9f, 0.05f), new Vector3(0.14f, 1.8f, 0.14f), M("WoodDark"), false);
            Cube("Board", chart, new Vector3(0f, 1.3f, 0.05f), new Vector3(1.8f, 1.1f, 0.1f), M("Wood"), false, new Vector3(-10f, 0f, 0f));
            GameObject map = Cube("Chart_Parchment", chart, new Vector3(0f, 1.32f, -0.02f), new Vector3(1.5f, 0.9f, 0.02f), M("Parchment"), false, new Vector3(-10f, 0f, 0f));
            Material dunMap = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/NewZones/M_Dun_Map.mat");
            if (dunMap != null) map.GetComponent<Renderer>().sharedMaterial = dunMap;
            Cube("Chart_X", chart, new Vector3(0.3f, 1.25f, -0.06f), new Vector3(0.16f, 0.03f, 0.01f), M("ClothRed"), false, new Vector3(-10f, 0f, 45f));
            Cube("Chart_X2", chart, new Vector3(0.3f, 1.25f, -0.06f), new Vector3(0.16f, 0.03f, 0.01f), M("ClothRed"), false, new Vector3(-10f, 0f, -45f));
            Blocker(chart, "Chart_Collider", new Vector3(0f, 1f, 0f), new Vector3(1.9f, 2f, 0.4f));

            // The bluff (top 1.5 m) with a plank ramp up its front
            Cube("Bluff", st, new Vector3(-7.9f, 0.6f, -1f), new Vector3(8.2f, 1.8f, 8f), M("Rock"), true);
            float rise = 1.5f, run = 4f, ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            Vector3 n = Quaternion.Euler(-ang, 0f, 0f) * Vector3.up;
            Cube("Bluff_Ramp", st, new Vector3(-6.2f, rise * 0.5f, -5f - run * 0.5f) - n * 0.15f, new Vector3(2.6f, 0.3f, Mathf.Sqrt(rise * rise + run * run) + 0.2f), M("Wood"), true, new Vector3(-ang, 0f, 0f));
            Transform bluffRocks = Group("Bluff_Rocks", st);
            foreach (Vector3 r in new[] { new Vector3(-11.4f, 0f, -4.4f), new Vector3(-3.8f, 0f, 2.6f), new Vector3(-11.6f, 0f, 2.4f), new Vector3(-3.6f, 0f, -4.2f) })
                P(PF("Rock_4"), bluffRocks, r, rng.Next(360), 0.55f, Col.Decor, M("Rock"));
            // Broken stones along the bluff's lake-side and front faces, so it reads as a rock shelf, not a box
            for (float z = -4.2f; z < 3f; z += 1.5f)
                P(PF("Rock_1"), bluffRocks, new Vector3(-3.7f + (float)rng.NextDouble() * 0.3f, 0f, z), rng.Next(360), 0.45f + (float)rng.NextDouble() * 0.2f, Col.Decor, M("Rock"));
            for (float x = -11.5f; x < -7.4f; x += 1.4f)
                P(PF("Rock_1"), bluffRocks, new Vector3(x, 0f, -5.1f + (float)rng.NextDouble() * 0.3f), rng.Next(360), 0.42f + (float)rng.NextDouble() * 0.2f, Col.Decor, M("Rock"));
            P(PF("Grass_2"), bluffRocks, new Vector3(-10f, 1.5f, 1.5f), 0f, 0.9f, Col.Decor);
            P(PF("Grass_1"), bluffRocks, new Vector3(-5f, 1.5f, 2.2f), 0f, 0.9f, Col.Decor);

            // The cannon: Cannon / Pivot (yaw) / Barrel (pitch, +Z at rest) / Muzzle
            Transform cannon = Anchor(st, "Cannon", new Vector3(-6f, 1.5f, -1f));
            GameObject body = P(PF("Barrel"), cannon, new Vector3(0f, 0.62f, -0.1f), 0f, 0.7f, Col.None, M("WoodDark"));
            body.name = "Body";
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * body.transform.localRotation;
            body.transform.localPosition = new Vector3(0f, 0.62f, 0.4f);
            for (int s = -1; s <= 1; s += 2)
            {
                Cyl(s < 0 ? "Wheel_L" : "Wheel_R", cannon, new Vector3(s * 0.62f, 0.45f, 0f), 0.45f, 0.16f, M("Wood"), new Vector3(0f, 0f, 90f), false);
                Cyl(s < 0 ? "Hub_L" : "Hub_R", cannon, new Vector3(s * 0.72f, 0.45f, 0f), 0.12f, 0.1f, M("Iron"), new Vector3(0f, 0f, 90f), false);
            }
            Cyl("Axle", cannon, new Vector3(0f, 0.45f, 0f), 0.07f, 1.3f, M("Iron"), new Vector3(0f, 0f, 90f), false);
            Transform pivot = Anchor(cannon, "Pivot", new Vector3(0f, 1.05f, 0f));
            Transform barrel = Anchor(pivot, "Barrel", Vector3.zero);
            Cyl("Tube", barrel, new Vector3(0f, 0f, 0.55f), 0.2f, 2.2f, M("Iron"), new Vector3(90f, 0f, 0f), false);
            Cyl("Tube_Breech", barrel, new Vector3(0f, 0f, -0.55f), 0.26f, 0.3f, M("Iron"), new Vector3(90f, 0f, 0f), false);
            Cyl("Tube_Lip", barrel, new Vector3(0f, 0f, 1.6f), 0.25f, 0.14f, M("Iron"), new Vector3(90f, 0f, 0f), false);
            Anchor(barrel, "Muzzle", new Vector3(0f, 0f, 1.68f));
            var cbox = cannon.gameObject.AddComponent<BoxCollider>();
            cbox.center = new Vector3(0f, 0.7f, 0.3f);
            cbox.size = new Vector3(1.6f, 1.4f, 2.6f);
            Transform balls = Group("Cannonballs", st, new Vector3(-7.6f, 1.5f, -2.2f));
            Vector3[] ballAt = { new Vector3(0f, 0.18f, 0f), new Vector3(0.36f, 0.18f, 0f), new Vector3(0.18f, 0.18f, 0.32f), new Vector3(0.18f, 0.46f, 0.1f) };
            foreach (Vector3 b in ballAt) Sphere("Ball", balls, b, 0.18f, M("Iron"));
            P(PF("Barrel"), st, new Vector3(-8.6f, 1.5f, 0.6f), 30f, 0.6f, Col.Keep);

            // The sea wall closing the cove (its children are the pieces it bursts into)
            Transform wall = Anchor(st, "SeaWall", new Vector3(6f, 0f, 9f));
            GameObject w1 = P(PF("Rock_3"), wall, new Vector3(0f, 0f, 0.4f), 20f, 0.75f, Col.None, M("RockSea"));
            GameObject w2 = P(PF("Rock_4"), wall, new Vector3(0.3f, 0f, 2.6f), 95f, 0.62f, Col.None, M("RockSea"));
            GameObject w3 = P(PF("Rock_1"), wall, new Vector3(-0.5f, 0f, -1.3f), 140f, 0.75f, Col.None, M("RockSea"));
            GameObject w4 = P(PF("Rock_1"), wall, new Vector3(0.4f, 1.6f, 1.4f), 60f, 0.55f, Col.None, M("RockSea"));
            foreach (GameObject w in new[] { w1, w2, w3, w4 }) AddBoundsBox(w, 0.85f);
            Blocker(wall, "SeaWall_Blocker", new Vector3(0f, 1.6f, 1.3f), new Vector3(2.8f, 3.2f, 5.6f));

            // Cove and shore frame: rocks at the back and the east side
            Transform shore = Group("Shore_Rocks", st);
            foreach (Vector3 r in new[] { new Vector3(-4f, 0f, 13.4f), new Vector3(1.5f, 0f, 13.6f), new Vector3(7f, 0f, 13.6f), new Vector3(12.8f, 0f, 12f), new Vector3(13f, 0f, 6.5f), new Vector3(13.2f, 0f, 0f), new Vector3(13f, 0f, -6f) })
                RockAt(shore, r.z > 13f ? "Rock_2" : "Rock_3", r, 0.9f, M("RockSea"));
            Blocker(shore, "Cove_East_Blocker", new Vector3(12.4f, 1.5f, 10.1f), new Vector3(0.6f, 3f, 4.3f));
            Blocker(shore, "Cove_Back_Blocker", new Vector3(0f, 1.5f, 12.4f), new Vector3(24f, 3f, 0.6f));

            // Landmarks across the water for laying the cannon
            Transform post = Anchor(st, "Mark_LeaningPost", new Vector3(0.9f, 0f, 6.2f));
            Cube("Post", post, new Vector3(0f, 1.2f, 0f), new Vector3(0.28f, 3.4f, 0.28f), M("WoodDark"), false, new Vector3(0f, 0f, -18f));
            Cube("Post_Rag", post, new Vector3(-0.42f, 2.6f, 0f), new Vector3(0.05f, 0.6f, 0.4f), M("ClothRed"), false, new Vector3(0f, 0f, -18f));
            Transform mark = Anchor(st, "Mark_Rock", new Vector3(3.4f, 0f, 2.4f));
            P(PF("Rock_4"), mark, new Vector3(0f, -0.3f, 0f), 30f, 0.45f, Col.Decor, M("RockSea"));
            Transform nest = Anchor(st, "Mark_CrowsNest", new Vector3(10.2f, 0f, 4.6f));
            Cyl("Mast", nest, new Vector3(0f, 3.2f, 0f), 0.18f, 7f, M("WoodDark"), new Vector3(0f, 0f, 6f), false);
            Cyl("Nest", nest, new Vector3(-0.65f, 6.2f, 0f), 0.6f, 0.55f, M("Wood"), new Vector3(0f, 0f, 6f), false);
            Cube("Yard", nest, new Vector3(-0.45f, 5.0f, 0f), new Vector3(2.6f, 0.12f, 0.12f), M("WoodDark"), false, new Vector3(0f, 0f, 6f));
            Mesh hull = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/MarshEntrances/Ferry_Boat_Hull.asset");
            if (hull != null)
            {
                var wreck = new GameObject("Wreck_Hull");
                wreck.layer = 2;
                wreck.transform.SetParent(nest, false);
                wreck.transform.localPosition = new Vector3(0.2f, -0.35f, 0.4f);
                wreck.transform.localRotation = Quaternion.Euler(8f, 70f, 14f);
                wreck.AddComponent<MeshFilter>().sharedMesh = hull;
                wreck.AddComponent<MeshRenderer>().sharedMaterial = M("WoodDark");
            }
            SetLayer(nest.gameObject, 2);
            SetLayer(post.gameObject, 2);

            // The smugglers' shack, crates and kegs, a lantern
            Transform shack = Group("Smugglers_Shack", st);
            P(PF("Small_house"), shack, new Vector3(-9.2f, 0f, 8.6f), 90f, 0.9f, Col.Keep);
            P(PF("Barrel"), shack, new Vector3(-4.4f, 0f, 6.2f), 0f, 0.7f, Col.Keep);
            P(PF("Barrel"), shack, new Vector3(-4.9f, 0f, 7.3f), 40f, 0.7f, Col.Keep);
            P(PF("Box_1"), shack, new Vector3(-4.6f, 0f, 10.6f), 15f, 0.6f, Col.Keep, null, 0.14f);
            P(PF("Box_3"), shack, new Vector3(-1.8f, 0f, 11.6f), 80f, 0.6f, Col.Keep, null, 0.14f);
            GY("GY_LanternPost", shack, new Vector3(-4.2f, 0f, 4.2f), 90f, 1f);
            PointL(shack, "Shack_Lantern", new Vector3(-3.4f, 1.8f, 4.2f), new Color(1f, 0.72f, 0.42f), 1.5f, 8f);
            P(PF("Log_1"), shack, new Vector3(7.5f, 0f, -8.6f), 70f, 1f, Col.Decor, null, 0.33f);
            P(PF("Grass_2"), shack, new Vector3(-10.6f, 0f, -9.4f), 0f, 1f, Col.Decor);
            P(PF("Grass_3"), shack, new Vector3(-11.2f, 0f, 4.2f), 0f, 1f, Col.Decor);
        }

        #endregion

        #region Givers & signs

        private static void Giver(Transform st, CharacterClassType cls, string prefabPath, string npcName, Vector3 lp, float scale, bool addVillageNpc)
        {
            GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (pf == null) { Debug.LogError("[UniqueQuestsTestSceneBuilder] Missing giver prefab " + prefabPath); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, st);
            go.name = "Giver";
            go.transform.localPosition = lp;
            go.transform.localRotation = FaceRotation(lp, SpawnLocal) * pf.transform.localRotation;
            go.transform.localScale = pf.transform.localScale * scale;

            VillageNPC npc = go.GetComponent<VillageNPC>();
            if (npc == null) npc = go.AddComponent<VillageNPC>();
            var so = new SerializedObject(npc);
            so.FindProperty("npcName").stringValue = npcName;
            so.FindProperty("isBlacksmith").boolValue = false;
            so.FindProperty("openShopDirectlyOnInteract").boolValue = false;
            so.FindProperty("offerFightOption").boolValue = false;
            so.FindProperty("questId").stringValue = UniqueQuestGiver.NoQuestId;
            so.FindProperty("startingDialogueNode").objectReferenceValue = null;
            so.FindProperty("promptMessage").stringValue = "Talk to " + npcName;
            so.FindProperty("interactionRadius").floatValue = 3f;
            so.ApplyModifiedPropertiesWithoutUndo();

            UniqueQuestGiver giver = go.AddComponent<UniqueQuestGiver>();
            giver.QuestClass = cls;
            if (go.GetComponentInChildren<Collider>() == null)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 1.5f / scale, 0f);
                cap.height = 3f / scale;
                cap.radius = 0.6f / scale;
            }
            SetLayer(go, 8);
            EditorUtility.SetDirty(go);
        }

        /// <summary>A two-post signpost; its writing faces local -Z.</summary>
        private static void Signpost(Transform parent, string name, Vector3 lp, float yaw, string line1, string line2)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = lp;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Cube("Post_L", root.transform, new Vector3(-1.55f, 1.3f, 0.06f), new Vector3(0.22f, 2.6f, 0.22f), M("WoodDark"), true);
            Cube("Post_R", root.transform, new Vector3(1.55f, 1.3f, 0.06f), new Vector3(0.22f, 2.6f, 0.22f), M("WoodDark"), true);
            Cube("Board_Trim", root.transform, new Vector3(0f, 2.05f, 0.04f), new Vector3(3.5f, 1.22f, 0.1f), M("WoodDark"), false);
            Cube("Board", root.transform, new Vector3(0f, 2.05f, 0f), new Vector3(3.3f, 1.05f, 0.12f), M("Wood"), false);
            Label(root.transform, "Line1", new Vector3(0f, 2.28f, -0.075f), line1, 2.6f, new Vector2(3.1f, 0.5f), UITheme.GoldAccent, true);
            Label(root.transform, "Line2", new Vector3(0f, 1.82f, -0.075f), line2, 2.1f, new Vector2(3.1f, 0.45f), UITheme.CreamText, false);
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Post")) t.gameObject.layer = 2;
            }
        }

        private static TextMeshPro Label(Transform parent, string name, Vector3 lp, string text, float maxSize, Vector2 box, Color color, bool bold, bool billboardBothSides = false)
        {
            var go = new GameObject(name);
            go.layer = 2;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.6f;
            tmp.fontSizeMax = maxSize;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.outlineColor = new Color32(20, 10, 4, 255);
            tmp.outlineWidth = 0.2f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = box;
            tmp.ForceMeshUpdate();
            if (billboardBothSides)
            {
                // A second copy facing the other way, so the altar's title reads from both sides
                var back = Object.Instantiate(go, parent);
                back.name = name + "_Back";
                back.transform.localPosition = lp;
                back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            return tmp;
        }

        #endregion

        #region Building helpers

        private enum Col { Keep, Decor, None }

        private static string PF(string n) => "Assets/PREFABS/" + n + ".prefab";

        private static GameObject P(string path, Transform parent, Vector3 lp, float yaw = 0f, float scale = 1f, Col col = Col.Keep, Material mat = null, float lift = 0f)
        {
            GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (pf == null)
            {
                Debug.LogWarning("[UniqueQuestsTestSceneBuilder] Missing prefab " + path);
                var missing = new GameObject(Path.GetFileNameWithoutExtension(path) + "_Missing");
                missing.transform.SetParent(parent, false);
                return missing;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.localPosition = lp + Vector3.up * lift * scale;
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

        /// <summary>A Graveyard kit model (their fronts face +Z, so they are turned round like CourtyardGraveyardBuild does).</summary>
        private static GameObject GY(string model, Transform parent, Vector3 lp, float yaw, float scale)
        {
            return P("Assets/Models/Graveyard/" + model + ".fbx", parent, lp, yaw + 180f, scale, Col.None);
        }

        private static void RockAt(Transform parent, string kind, Vector3 lp, float scale, Material mat = null)
        {
            P(PF(kind), parent, lp, rng.Next(360), scale, Col.Keep, mat ?? M("Rock"));
        }

        private static Transform Group(string name, Transform parent, Vector3 lp = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            return go.transform;
        }

        /// <summary>A flat box whose top sits at <paramref name="topY"/>.</summary>
        private static GameObject Slab(string name, Transform parent, Vector3 centre, Vector2 sizeXZ, float topY, float thickness, Material mat, bool collider)
        {
            GameObject go = Cube(name, parent, new Vector3(centre.x, topY - thickness * 0.5f, centre.z), new Vector3(sizeXZ.x, thickness, sizeXZ.y), mat, collider);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 lp, Vector3 size, Material mat, bool collider, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>A cylinder of <paramref name="radius"/> and <paramref name="height"/> (no collider unless asked).</summary>
        private static GameObject Cyl(string name, Transform parent, Vector3 lp, float radius, float height, Material mat, Vector3 euler, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Sphere(string name, Transform parent, Vector3 lp, float radius, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = Vector3.one * radius * 2f;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>An invisible solid box (NavMesh obstacle / click target), local to <paramref name="parent"/>.</summary>
        private static GameObject Blocker(Transform parent, string name, Vector3 lp, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        private static void AddBoundsBox(GameObject go, float shrink)
        {
            Transform t = go.transform;
            bool has = false;
            Bounds local = new Bounds();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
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

        /// <summary>Rotation (about Y) that turns local +Z from <paramref name="from"/> towards <paramref name="to"/>.</summary>
        private static Quaternion FaceRotation(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude < 0.0001f ? Quaternion.identity : Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        #endregion

        #region Screenshots

        private static readonly List<string> written = new List<string>();

        /// <summary>Review shots of the saved scene with a temporary camera (nothing is saved).</summary>
        public static void CaptureShots(string folder)
        {
            Directory.CreateDirectory(folder);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            written.Clear();
            GameObject hero = GameObject.Find("PlayerHero");
            if (hero != null) hero.SetActive(false);
            Transform root = GameObject.Find(UniqueQuestsTestBootstrap.RootName).transform;

            Shot(folder, "00_overview_top", Vector3.zero, 89f, 0f, 125f, 50f);
            Shot(folder, "01_overview_south", new Vector3(0f, 0f, 4f), 48f, 0f, 100f, 50f);
            Shot(folder, "02_overview_north", new Vector3(0f, 0f, -4f), 48f, 180f, 100f, 50f);
            Shot(folder, "03_hub", Vector3.zero, 50f, 0f, 24f, 50f);
            Shot(folder, "04_hub_from_north", Vector3.zero, 50f, 180f, 24f, 50f);
            Shot(folder, "05_hub_board_reset", new Vector3(0f, 1f, -3.2f), 30f, 0f, 11f, 50f);
            Shot(folder, "06_hub_signposts", Vector3.zero, 35f, 200f, 15f, 55f);

            for (int i = 0; i < StationOrder.Length; i++)
            {
                CharacterClassType cls = StationOrder[i];
                Transform st = root.Find(UniqueQuestsWiring.StationName(cls));
                float yaw = StationYaw(i);
                string p = $"s{i + 1}_{cls}_";
                if (cls == CharacterClassType.Druid) SetActive(st, "Regrowth", false);
                Shot(folder, p + "a_front", st.TransformPoint(new Vector3(0f, 0f, 1.5f)), 50f, yaw, 27f, 50f);
                Shot(folder, p + "b_left", st.TransformPoint(new Vector3(0f, 0f, 2.5f)), 50f, yaw - 40f, 22f, 50f);
                Shot(folder, p + "c_right", st.TransformPoint(new Vector3(0f, 0f, 2.5f)), 50f, yaw + 40f, 22f, 50f);
                Shot(folder, p + "d_close", st.TransformPoint(new Vector3(0f, 0.5f, 5.5f)), 38f, yaw, 13f, 50f);
                Shot(folder, p + "e_entrance", st.TransformPoint(new Vector3(-1.5f, 1.5f, -8.2f)), 22f, yaw + 15f, 9f, 55f);
                Shot(folder, p + "f_top", st.TransformPoint(new Vector3(0f, 0f, 0.5f)), 89f, yaw, 30f, 50f);
                if (cls == CharacterClassType.Druid)
                {
                    SetActive(st, "Regrowth", true);
                    SetActive(st, "DeadProps", false);
                    Shot(folder, p + "g_regrown", st.TransformPoint(new Vector3(0f, 0f, 1.5f)), 50f, yaw, 27f, 50f);
                    SetActive(st, "DeadProps", true);
                }
                if (cls == CharacterClassType.Pirate)
                {
                    Transform cannon = st.Find("Cannon");
                    Shot(folder, p + "g_cannon_view", cannon.position + Vector3.up * 2.4f - cannon.forward * 1.5f, 12f, yaw + 50f, 2f, 60f);
                }
            }
            Debug.Log($"[UniqueQuestsTestSceneBuilder] {written.Count} shots written to {folder}");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        private static void SetActive(Transform st, string child, bool on)
        {
            Transform t = st.Find(child);
            if (t != null) t.gameObject.SetActive(on);
        }

        private static void Shot(string folder, string name, Vector3 look, float pitch, float yaw, float distance, float fov)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = FogColor;
            cam.farClipPlane = 600f;
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(look - rot * Vector3.forward * distance, rot);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            written.Add(name);
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }

        #endregion
    }
}
