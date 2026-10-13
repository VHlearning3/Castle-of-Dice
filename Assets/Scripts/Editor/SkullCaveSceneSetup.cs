using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Builds Skull_Cave_Entrance_area (Vili, 2026-10-13): the night-time skull cave from his Blender scene
    /// (D:\Unity\Blender_Scenes\SkullCave\Skull_Cave.blend, exported by BlenderSources/SkullCave_export.py to
    /// Assets/Models/SkullCave/SkullCave_Entrance.fbx). A rock-walled hollow: the hero comes out of a plain cave in
    /// the south wall and follows the path to the huge stone skull whose jaw is the cave entrance.
    /// Adds the game framework (copied from the Great Hall like the tavern), colliders, moonlight, torches, fog and
    /// the arrival spawn. Only this scene and its own assets are written; it is not in the build list or zone flow.
    /// Batch only: -executeMethod CastleOfTheD20.Editor.SkullCaveSceneSetup.BatchBuild
    /// </summary>
    public static class SkullCaveSceneSetup
    {
        public const string ScenePath = "Assets/Scenes/Skull_Cave_Entrance_area.unity";
        private const string FrameworkScenePath = "Assets/Scenes/Zone_5_CastleHall.unity";
        private const string ModelPath = "Assets/Models/SkullCave/SkullCave_Entrance.fbx";
        private const string TextureFolder = "Assets/Textures/SkullCave";
        private const string MaterialFolder = "Assets/Materials/SkullCave";
        private const string PlankTexture = "Assets/Materials/Cellar/Cellar_WoodPlanks.png";
        public const string SpawnName = "Spawn_SkullCave_Arrival";

        private static readonly string[] FrameworkRoots = { "Main Camera", "EventSystem", "Managers", "PlayerHero" };
        private static readonly string[] NoColliderPrefixes = { "Frost_Grass", "Torch_", "Skull_EyeGlow" };

        // Blender sun "Light_Moon" (rotation 55, 0, 35 degrees): the direction its light travels, in Unity axes
        private static readonly Vector3 MoonDirection = new Vector3(-0.47f, -0.574f, 0.671f);
        private static readonly Color MoonColor = new Color(0.62f, 0.72f, 1f);
        private static readonly Color TorchColor = new Color(1f, 0.5f, 0.17f);
        private static readonly Color FogColor = new Color(0.07f, 0.085f, 0.13f);

        public static void BatchBuild()
        {
            Build();
            CaptureShots(@"D:\Unity\Blender_Scenes\SkullCave\unity_shots"); // review shots stay outside the project
        }

        public static void Build()
        {
            Dictionary<string, Material> mats = SetupMaterials();
            ConfigureModel(mats);
            Scene scene = OpenScene();
            GameObject cave = BuildContents(scene);
            SetupFramework(cave.transform, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[SkullCaveSceneSetup] Built " + ScenePath);
        }

        #region Materials & model

        private static Dictionary<string, Material> SetupMaterials()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "SkullCave");
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
            {
                if (!(AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is TextureImporter ti)) continue;
                ti.wrapMode = TextureWrapMode.Repeat; // seamless bakes, laid on world-scale box UVs
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }

            string rock = TextureFolder + "/T_SkullCave_Rock.png";
            string skull = TextureFolder + "/T_SkullCave_SkullStone.png";
            var mats = new Dictionary<string, Material>
            {
                ["M_SkullCave_Rock"] = Lit("M_SkullCave_Rock", rock, Color.white, 0.12f),
                ["M_SkullCave_SkullStone"] = Lit("M_SkullCave_SkullStone", skull, Color.white, 0.12f),
                ["M_SkullCave_Teeth"] = Lit("M_SkullCave_Teeth", skull, new Color(1.45f, 1.4f, 1.3f), 0.2f),
                ["M_SkullCave_Steps"] = Lit("M_SkullCave_Steps", rock, new Color(0.95f, 1f, 1.05f), 0.1f),
                ["M_SkullCave_FrostGround"] = Lit("M_SkullCave_FrostGround", TextureFolder + "/T_SkullCave_Ground.png", Color.white, 0.05f),
                ["M_SkullCave_DirtPath"] = Lit("M_SkullCave_DirtPath", TextureFolder + "/T_SkullCave_Path.png", Color.white, 0.05f),
                ["M_SkullCave_RedWood"] = Lit("M_SkullCave_RedWood", PlankTexture, new Color(0.5f, 0.13f, 0.09f), 0.1f),
                ["M_SkullCave_CaveInterior"] = Lit("M_SkullCave_CaveInterior", null, new Color(0.012f, 0.01f, 0.01f), 0f),
                ["M_SkullCave_DarkHole"] = Lit("M_SkullCave_DarkHole", null, new Color(0.004f, 0.003f, 0.004f), 0f),
                ["M_SkullCave_Iron"] = Lit("M_SkullCave_Iron", null, new Color(0.05f, 0.05f, 0.055f), 0.45f, 0.8f),
                ["M_SkullCave_DeadTree"] = Lit("M_SkullCave_DeadTree", null, new Color(0.11f, 0.075f, 0.065f), 0.05f),
                ["M_SkullCave_FrostGrass"] = Lit("M_SkullCave_FrostGrass", null, new Color(0.3f, 0.32f, 0.36f), 0.1f),
                ["M_SkullCave_Flame"] = Glow("M_SkullCave_Flame", new Color(1f, 0.55f, 0.15f), new Color(1f, 0.45f, 0.08f) * 4f),
                ["M_SkullCave_EyeGlow"] = Glow("M_SkullCave_EyeGlow", new Color(0.4f, 0f, 0f), new Color(1f, 0.04f, 0.02f) * 2.5f),
            };
            // single-triangle grass blades must show from both sides
            Material grass = mats["M_SkullCave_FrostGrass"];
            grass.SetFloat("_Cull", (float)CullMode.Off);
            grass.doubleSidedGI = true;
            EditorUtility.SetDirty(grass);
            return mats;
        }

        private static Material Lit(string name, string texturePath, Color tint, float smoothness, float metallic = 0f)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            Texture2D tex = texturePath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath) : null;
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Glow(string name, Color baseColor, Color emission)
        {
            Material mat = Lit(name, null, baseColor, 0.3f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureModel(Dictionary<string, Material> mats)
        {
            if (!(AssetImporter.GetAtPath(ModelPath) is ModelImporter importer))
            {
                Debug.LogError("[SkullCaveSceneSetup] Model missing: " + ModelPath + " (run BlenderSources/SkullCave_export.py)");
                return;
            }
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.indexFormat = ModelImporterIndexFormat.Auto;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (KeyValuePair<string, Material> kv in mats)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            }
            importer.SaveAndReimport();
        }

        #endregion

        #region Scene

        private static Scene OpenScene()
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

        private static GameObject BuildContents(Scene scene)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var cave = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            cave.name = "SkullCave_Entrance";
            cave.transform.position = Vector3.zero;

            foreach (MeshRenderer mr in cave.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.name;
                bool decor = StartsWithAny(n, NoColliderPrefixes);
                if (!decor)
                {
                    var mc = mr.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mr.GetComponent<MeshFilter>().sharedMesh;
                }
                mr.shadowCastingMode = n.StartsWith("Frost_Grass") || n.StartsWith("Torch_") || n.StartsWith("Skull_EyeGlow")
                    || n == "Ground" || n == "Ground_South" || n == "Dirt_Path"
                    ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }

            PlaceLights(cave.transform, scene);
            PlaceSpawn(cave.transform, scene);
            return cave;
        }

        private static bool StartsWithAny(string n, string[] prefixes)
        {
            foreach (string p in prefixes) if (n.StartsWith(p)) return true;
            return false;
        }

        private static void PlaceLights(Transform cave, Scene scene)
        {
            var root = new GameObject("SkullCave_Lights");
            SceneManager.MoveGameObjectToScene(root, scene);

            var moonGo = new GameObject("Moonlight");
            moonGo.transform.SetParent(root.transform, false);
            moonGo.transform.rotation = Quaternion.LookRotation(MoonDirection.normalized, Vector3.up);
            Light moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = MoonColor;
            moon.intensity = 0.55f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.85f;

            foreach (Transform mark in cave.GetComponentsInChildren<Transform>(true))
            {
                string n = mark.name;
                if (!n.StartsWith("Light_") || n == "Light_Moon" || n == "Light_Fill") continue;
                var go = new GameObject(n);
                go.transform.SetParent(root.transform, false);
                go.transform.position = mark.position;
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                if (n.StartsWith("Light_Torch"))
                {
                    l.color = TorchColor; l.range = 10f; l.intensity = 3.2f;
                    go.AddComponent<LightFlicker>().Amount = 0.15f;
                }
                else if (n.StartsWith("Light_Eye"))
                {
                    l.color = new Color(1f, 0.05f, 0.03f); l.range = 1.6f; l.intensity = 0.7f;
                }
                else // Light_South_Fill: cold bounce light on the shadowed inside of the south wall
                {
                    l.color = new Color(0.5f, 0.6f, 1f); l.range = 32f; l.intensity = 2.6f;
                }
            }

            RenderSettings.sun = moon;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.13f, 0.2f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.08f, 0.12f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.045f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = 0.016f;
        }

        private static void PlaceSpawn(Transform cave, Scene scene)
        {
            Transform arrival = Find(cave, "Spot_Arrival");
            var spawn = new GameObject(SpawnName);
            SceneManager.MoveGameObjectToScene(spawn, scene);
            // face the way out of the tunnel, towards the skull
            Transform skull = Find(cave, "Spot_SkullMouth");
            Vector3 look = skull.position - arrival.position; look.y = 0f;
            spawn.transform.SetPositionAndRotation(arrival.position + Vector3.up * 0.5f, Quaternion.LookRotation(look));
            spawn.AddComponent<StartSpawnPoint>();
            var sc = spawn.AddComponent<BoxCollider>();
            sc.isTrigger = true;
            sc.size = new Vector3(2f, 2f, 2f);
        }

        private static void SetupFramework(Transform cave, Scene scene)
        {
            Transform arrival = Find(cave, "Spot_Arrival");
            Transform skull = Find(cave, "Spot_SkullMouth");
            Vector3 look = skull.position - arrival.position; look.y = 0f;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "PlayerHero")
                {
                    root.transform.SetPositionAndRotation(arrival.position, Quaternion.LookRotation(look));
                }
                else if (root.name == "Main Camera")
                {
                    Camera cam = root.GetComponent<Camera>();
                    if (cam != null)
                    {
                        cam.clearFlags = CameraClearFlags.SolidColor;
                        cam.backgroundColor = FogColor;
                        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 250f);
                    }
                    root.transform.position = arrival.position + new Vector3(-6f, 8f, -8f);
                    root.transform.LookAt(arrival.position + Vector3.up);
                }
            }
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        #endregion

        #region Screenshots

        /// <summary>Renders review shots of the saved scene with temporary cameras (nothing is saved).</summary>
        private static void CaptureShots(string folder)
        {
            Directory.CreateDirectory(folder);
            Transform cave = GameObject.Find("SkullCave_Entrance").transform;
            Vector3 mouth = Find(cave, "Spot_SkullMouth").position;
            Vector3 arrival = Find(cave, "Spot_Arrival").position;
            var shots = new (string name, Vector3 pos, Vector3 target, float fov)[]
            {
                ("Unity_Front", mouth + new Vector3(0.6f, 1.1f, -26f), mouth + new Vector3(0f, 6f, 0f), 50f),
                ("Unity_GameCam", mouth + new Vector3(-9f, 14f, -20f), mouth + new Vector3(0f, 2f, -6f), 45f),
                ("Unity_Mouth", mouth + new Vector3(0.3f, 0.9f, -9.5f), mouth + new Vector3(0f, 2.5f, 0.5f), 55f),
                ("Unity_TunnelOut", arrival + new Vector3(-0.3f, 1.7f, 2.2f), arrival + new Vector3(-0.9f, 2.5f, 30f), 55f),
                ("Unity_ArrivalMouth", arrival + new Vector3(1.1f, 2.1f, 22.5f), arrival + new Vector3(-0.9f, 3f, 5.5f), 50f),
                ("Unity_Overview", mouth + new Vector3(0f, 26f, -66f), mouth + new Vector3(0f, 2f, -12f), 50f),
            };
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = FogColor;
            cam.farClipPlane = 300f;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            foreach (var s in shots)
            {
                go.transform.position = s.pos;
                go.transform.LookAt(s.target);
                cam.fieldOfView = s.fov;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(folder, s.name + ".png"), tex.EncodeToPNG());
            }
            RenderTexture.active = null;
            Object.DestroyImmediate(go);
            Debug.Log("[SkullCaveSceneSetup] Shots written to " + folder);
        }

        #endregion
    }
}
