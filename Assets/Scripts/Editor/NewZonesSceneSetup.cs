using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Builds the four new zone scenes of "A Rose for Vargrave" (Vili 2026-10-27) from his Blender scenes, exported by
    /// BlenderSources/NewZones_export.py to Assets/Models/NewZones: Blackfen Marsh, Vargrave Manor, Elowen's Tower and
    /// Vargrave Undercroft. Each scene gets the game framework (copied from the Great Hall like the tavern and the Skull
    /// Gate), colliders, the Blender lights, fog, spawn points and doors; NewZonesContent adds the people, fights and
    /// story objects. The Blender materials become "CastleOfDice/Village Triplanar" materials (village pack detail
    /// swatches, evenly tiled in metres) coloured from the exported JSON.
    /// Only these scenes and their own assets are written. Batch only:
    /// -executeMethod CastleOfTheD20.Editor.NewZonesSceneSetup.BatchBuild
    /// </summary>
    public static partial class NewZonesSceneSetup
    {
        public const string ModelFolder = "Assets/Models/NewZones";
        public const string MaterialFolder = "Assets/Materials/NewZones";
        private const string FrameworkScenePath = "Assets/Scenes/Zone_5_CastleHall.unity";
        private const string DetailFolder = "Assets/Materials/VillageStyle/Textures/";
        private const string ShaderName = "CastleOfDice/Village Triplanar";
        public const string ShotFolder = @"D:\Unity\newzones-shots";

        private static readonly string[] FrameworkRoots = { "Main Camera", "EventSystem", "Managers", "PlayerHero" };

        /// <summary>
        /// Vili's Blender scenes are built for ~1.8 m people; the game's heroes stand ~2.5 m (village scale), so the zones
        /// are scaled up by half again to keep doors, rooms and paths in proportion.
        /// </summary>
        public const float ZoneScale = 1.5f;

        /// <summary>One Blender scene and how it becomes a zone.</summary>
        private sealed class ZoneSpec
        {
            public string Key;            // FBX / JSON name in Assets/Models/NewZones
            public string Scene;          // scene name
            public bool Outdoor;          // moonlit sky and fog, or a dark interior
            public Color Ambient;
            public Color Fog;
            public float FogDensity;
            public float MoonIntensity;
            public string[] NoCollider;   // name prefixes that get no collider (decor, flames, ceilings)
            public string[] Hidden;       // name prefixes whose renderers only cast shadows (ceilings the camera looks through)
            public string OuterGround;    // outdoor zones: material of a wide ground plane past the Blender terrain's edge
            public string ScenePath => "Assets/Scenes/" + Scene + ".unity";
        }

        private static readonly ZoneSpec[] Zones =
        {
            new ZoneSpec
            {
                Key = "Swamp", Scene = VargraveZones.SwampScene, Outdoor = true, OuterGround = "M_Swamp_Ground",
                Ambient = new Color(0.27f, 0.33f, 0.36f), Fog = new Color(0.09f, 0.14f, 0.15f), FogDensity = 0.015f, MoonIntensity = 0.85f,
                NoCollider = new[] { "Grass", "Ferns", "Fireflies", "Lily_", "Cattails", "Leaf_Plants", "Glow_Shrooms", "Torch_", "Tree_Back", "Path_Planks" }, // the pond keeps a collider: its bed has holes (Vili fell through, 2026-10-27)
                Hidden = new string[0],
            },
            new ZoneSpec
            {
                Key = "Manor", Scene = VargraveZones.ManorScene, Outdoor = false,
                Ambient = new Color(0.16f, 0.12f, 0.1f), Fog = new Color(0.03f, 0.03f, 0.05f), FogDensity = 0.01f, MoonIntensity = 0.25f,
                NoCollider = new[] { "Lantern_", "Books_", "Quill_", "Pots_", "Rug_", "Runner_", "Plant_" },
                Hidden = new string[0],
            },
            new ZoneSpec
            {
                Key = "AlchemistTower", Scene = VargraveZones.TowerScene, Outdoor = true, OuterGround = "M_Tower_Ground",
                Ambient = new Color(0.22f, 0.22f, 0.28f), Fog = new Color(0.06f, 0.07f, 0.1f), FogDensity = 0.014f, MoonIntensity = 0.65f,
                NoCollider = new[] { "Lantern_", "Candles_", "Books_", "Rug_", "Runner_", "Roof_", "Ceiling_", "Plant_", "Shelf_Potions" },
                Hidden = new[] { "Roof_" },
            },
            new ZoneSpec
            {
                Key = "Dungeon", Scene = VargraveZones.UndercroftScene, Outdoor = false,
                Ambient = new Color(0.2f, 0.17f, 0.15f), Fog = new Color(0.02f, 0.02f, 0.025f), FogDensity = 0.008f, MoonIntensity = 0f,
                NoCollider = new[] { "Hall_FloorCandles", "Hall_StepCandles", "Corridor_Candles", "_Candles", "_Ceiling", "Hall_Chandelier",
                    "_Chandelier", "Hall_Carpet", "_Rug", "Hall_FloorInlay", "_Torch", "Prison_CeilingChains", "Hall_Banner", "_Banner", "Hall_StainedGlass", "Dining_Food" },
                Hidden = new[] { "_Ceiling", "Corridor_Beams", "Hall_Chandelier", "Prison_CeilingChains", "_Chandelier" },
            },
        };

        public static void BatchBuild()
        {
            BuildAll();
            NewZonesContent.BuildAll();
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            NewZonesShots.Capture(ShotFolder);
        }

        /// <summary>Scenes only (no story content, no shots), then the model bounds for placing content.</summary>
        public static void BatchScenesAndProbe()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            if (Environment.GetCommandLineArgs().Length > 0 && Array.IndexOf(Environment.GetCommandLineArgs(), "-probeOnly") < 0) BuildAll();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Probe();
        }

        public static void BuildAll()
        {
            Directory.CreateDirectory(MaterialFolder);
            AssetDatabase.Refresh();
            foreach (ZoneSpec z in Zones) BuildZone(z);
            AssetDatabase.SaveAssets();
        }

        private static void BuildZone(ZoneSpec z)
        {
            ZoneData data = LoadData(z.Key);
            Dictionary<string, Material> mats = SetupMaterials(data);
            string modelPath = ModelFolder + "/" + z.Key + ".fbx";
            ConfigureModel(modelPath, mats);
            Scene scene = OpenFrameworkScene(z.ScenePath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath), scene);
            model.name = z.Key + "_Model";
            model.transform.position = Vector3.zero;
            model.transform.localScale = Vector3.one * ZoneScale;
            SetupColliders(model.transform, z);
            AddSafetyFloor(scene, model.transform);
            if (!string.IsNullOrEmpty(z.OuterGround)) AddOuterGround(scene, z.OuterGround);
            PlaceLights(scene, z, data);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, z.ScenePath);
            Debug.Log("[NewZonesSceneSetup] Built " + z.ScenePath);
        }

        #region Data

        [Serializable] public class MatData { public string name; public float[] color; public float[] emission; public float alpha = 1f; public float metallic; public float roughness = 0.6f; }
        [Serializable] public class LightData { public string name; public string type; public float energy; public float[] color; public float[] pos; }
        [Serializable] public class ZoneData { public MatData[] materials; public LightData[] lights; }

        public static ZoneData LoadData(string key)
        {
            string path = Path.Combine(ModelFolder, key + "_materials.json");
            return JsonUtility.FromJson<ZoneData>(File.ReadAllText(path));
        }

        #endregion

        #region Materials

        private enum Detail { Wood, Iron, Plaster, Brick, Floor, Ground, Crystal, Water, Glass }

        private static readonly Dictionary<Detail, string> DetailFile = new Dictionary<Detail, string>
        {
            { Detail.Wood, "VS_Detail_Wood" }, { Detail.Iron, "VS_Detail_Iron" }, { Detail.Plaster, "VS_Detail_Plaster" },
            { Detail.Brick, "VS_Detail_Brick" }, { Detail.Floor, "VS_Detail_Floor" }, { Detail.Ground, "VS_Detail_Ground" },
            { Detail.Crystal, "VS_Detail_Crystal" }, { Detail.Water, "VS_Detail_Water" }, { Detail.Glass, "VS_Detail_Glass" },
        };

        // Colours the JSON cannot carry (vertex-coloured grass, procedural carpet patterns)
        private static readonly Dictionary<string, Color> ColorOverride = new Dictionary<string, Color>
        {
            { "M_Swamp_Grass", new Color(0.19f, 0.3f, 0.09f) },
            { "M_Dun_Carpet", new Color(0.36f, 0.06f, 0.05f) },
            { "M_Dun_HallFloor", new Color(0.36f, 0.35f, 0.34f) },
            { "M_Swamp_Water", new Color(0.05f, 0.12f, 0.09f) },
        };

        private static bool Has(string n, params string[] keys)
        {
            foreach (string k in keys) if (n.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Picks the village swatch, tile size (metres per repeat), grain and contrast from the material's name.</summary>
        private static (Detail d, float tile, bool grain, float contrast, float smooth) Classify(string n)
        {
            if (Has(n, "Water")) return (Detail.Water, 3f, false, 1f, 0.75f);
            if (Has(n, "Glass", "Window")) return (Detail.Glass, 1.5f, false, 0.9f, 0.5f);
            if (Has(n, "Crystal")) return (Detail.Crystal, 0.35f, false, 1.2f, 0.6f);
            if (Has(n, "Iron", "Steel", "Brass", "Gold", "Metal", "Cauldron", "Pipe")) return (Detail.Iron, 0.6f, false, 1.2f, 0.4f);
            if (Has(n, "Shingles")) return (Detail.Floor, 1.6f, false, 0.9f, 0.1f);
            if (Has(n, "FloorTile", "HallFloor", "Swamp_Path")) return (Detail.Floor, 2.4f, false, 1f, 0.1f);
            if (Has(n, "Ground", "Terrain")) return (Detail.Ground, 2.5f, false, 1.1f, 0.03f);
            if (Has(n, "Wood", "Timber", "Plank", "Bark", "Parquet", "Stump", "Cork", "Straw", "Sack", "DarkWood", "Frame", "Cattail", "Reed"))
                return (Detail.Wood, Has(n, "Parquet") ? 1.8f : 0.9f, true, Has(n, "Parquet") ? 0.8f : 1.1f, 0.08f);
            if (Has(n, "StoneBase", "StoneWall", "HallWall", "StoneTrim", "Hearth", "Pillar")) return (Detail.Brick, 3.2f, false, 1f, 0.1f);
            if (Has(n, "Rock", "Statue")) return (Detail.Plaster, 1.6f, false, 1.2f, 0.12f);
            if (Has(n, "Plaster")) return (Detail.Plaster, 1.4f, false, 0.6f, 0.05f);
            if (Has(n, "Book", "Paper", "Apple", "Bread", "Cheese", "Tomato", "Meat", "Roast", "Soup", "Wax", "Quill", "Label", "Bottle", "Pumpkin", "Leaf", "Lily", "Fern", "Moss", "Shroom", "Fungus"))
                return (Detail.Plaster, 0.4f, false, 0.6f, 0.12f);
            return (Detail.Plaster, 1.2f, false, 0.6f, 0.05f);
        }

        public static Dictionary<string, Material> SetupMaterials(ZoneData data)
        {
            var result = new Dictionary<string, Material>();
            Shader shader = Shader.Find(ShaderName);
            foreach (MatData m in data.materials)
            {
                string path = MaterialFolder + "/" + m.name + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = shader;
                var (d, tile, grain, contrast, smooth) = Classify(m.name);
                Color c = ColorOverride.TryGetValue(m.name, out Color oc) ? oc : new Color(m.color[0], m.color[1], m.color[2], 1f);
                // Blender's linear colours are the material colour; the triplanar shader multiplies by a grey detail of mean 0.5 (x2)
                Color baseColor = c.gamma;
                Color emission = new Color(m.emission[0], m.emission[1], m.emission[2], 1f);
                float glow = emission.maxColorComponent > 0.01f ? Mathf.Clamp(emission.maxColorComponent / Mathf.Max(c.maxColorComponent, 0.05f), 0.6f, 4f) : 0f;
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DetailFolder + DetailFile[d] + ".png"));
                mat.SetColor("_BaseColor", baseColor);
                mat.SetColor("_EmissionColor", Color.black);
                mat.SetFloat("_Glow", glow);
                mat.SetFloat("_TileSize", tile);
                mat.SetFloat("_GrainFollowsLength", grain ? 1f : 0f);
                mat.SetFloat("_Contrast", glow > 0f ? 0.6f : contrast);
                mat.SetFloat("_Smoothness", smooth);
                mat.SetColor("_TopColor", Has(m.name, "Flame", "Fire") ? new Color(1f, 0.72f, 0.45f) : Color.white);
                mat.SetFloat("_GradientFromUV", 0f);
                mat.SetVector("_ScrollSpeed", Has(m.name, "Water") ? new Vector4(0.03f, 0.015f, 0f, 0f) : Vector4.zero);
                if (Has(m.name, "Potion", "Crystal", "Glass"))
                {
                    mat.SetFloat("_Shine", 1f);
                    mat.SetColor("_RimColor", (baseColor * 0.5f + Color.white * 0.25f) * 0.6f);
                }
                // single-sided planes (some exported facing down, like the tower's ground) show from both sides
                if (Has(m.name, "Grass", "Fern", "Leaf", "Reed", "Lily", "Moss", "Firefly", "Ground", "Terrain", "Rug", "Carpet"))
                {
                    mat.SetFloat("_Cull", (float)CullMode.Off); // single-sided blades and leaves show from both sides
                    mat.doubleSidedGI = true;
                }
                EditorUtility.SetDirty(mat);
                result[m.name] = mat;
            }
            return result;
        }

        public static void ConfigureModel(string modelPath, Dictionary<string, Material> mats)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer))
            {
                Debug.LogError("[NewZonesSceneSetup] Model missing: " + modelPath + " (run BlenderSources/NewZones_export.py)");
                return;
            }
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            // the click-to-move NavMesh is built at runtime from these colliders: player builds need readable meshes
            importer.isReadable = true;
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

        private static Scene OpenFrameworkScene(string scenePath)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                AssetDatabase.CopyAsset(FrameworkScenePath, scenePath);
                AssetDatabase.Refresh();
            }
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (Array.IndexOf(FrameworkRoots, root.name) < 0) UnityEngine.Object.DestroyImmediate(root);
            }
            return scene;
        }

        private static bool StartsOrContains(string n, string[] keys)
        {
            foreach (string k in keys)
            {
                if (k.StartsWith("_") ? n.Contains(k) : n.StartsWith(k, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static void SetupColliders(Transform model, ZoneSpec z)
        {
            foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.name;
                bool hidden = StartsOrContains(n, z.Hidden);
                bool noCollider = hidden || StartsOrContains(n, z.NoCollider);
                if (!noCollider && IsMarshTree(n))
                {
                    // a marsh tree blocks with its trunk only: a mesh collider of the whole tree (spread roots, hanging
                    // moss) let the hero walk into it and drop through the ground beneath (Vili 2026-10-27)
                    Bounds b = mr.bounds;
                    var cap = new GameObject("Trunk_Collider");
                    cap.transform.SetParent(mr.transform, false);
                    cap.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                    var cc = cap.AddComponent<CapsuleCollider>();
                    float s = mr.transform.lossyScale.y;
                    cc.radius = 0.55f * ZoneScale / s;
                    cc.height = 6f / s;
                    cc.center = new Vector3(0f, 3f / s, 0f);
                }
                else if (!noCollider)
                {
                    var mc = mr.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mr.GetComponent<MeshFilter>().sharedMesh;
                }
                bool glow = false;
                foreach (Material m in mr.sharedMaterials) if (m != null && m.HasProperty("_Glow") && m.GetFloat("_Glow") > 0f) glow = true;
                mr.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly
                    : glow || n.StartsWith("Grass") || n.StartsWith("Fireflies") || n.StartsWith("Terrain") || n.Contains("Floor") || n.StartsWith("Rug") || n.Contains("Carpet")
                        ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
        }

        private static bool IsMarshTree(string n) => n.StartsWith("Tree_", StringComparison.Ordinal) && !n.StartsWith("Tree_Back", StringComparison.Ordinal);

        /// <summary>
        /// An invisible floor under the whole zone, just below its lowest ground: whatever gap the hero finds in the
        /// Blender geometry, they land on it instead of falling into the void.
        /// </summary>
        private static void AddSafetyFloor(Scene scene, Transform model)
        {
            Bounds b = new Bounds(model.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            var floor = new GameObject("Safety_Floor");
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(b.center.x, b.min.y - 0.6f, b.center.z);
            floor.AddComponent<BoxCollider>().size = new Vector3(b.size.x + 20f, 1f, b.size.z + 20f);
        }

        /// <summary>
        /// Ground running on past the edge of the Blender terrain (no collider: the zone's invisible walls keep the hero in),
        /// so the camera never looks out over an empty void at the border (Vili 2026-10-27).
        /// </summary>
        private static void AddOuterGround(Scene scene, string materialName)
        {
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Outer_Ground";
            SceneManager.MoveGameObjectToScene(plane, scene);
            UnityEngine.Object.DestroyImmediate(plane.GetComponent<Collider>());
            plane.transform.position = new Vector3(0f, -0.35f, 0f);
            plane.transform.localScale = new Vector3(40f, 1f, 40f); // 400 m square
            plane.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + materialName + ".mat");
            plane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void PlaceLights(Scene scene, ZoneSpec z, ZoneData data)
        {
            var root = new GameObject(z.Key + "_Lights");
            SceneManager.MoveGameObjectToScene(root, scene);

            Light moon = null;
            if (z.MoonIntensity > 0f)
            {
                var moonGo = new GameObject("Moonlight");
                moonGo.transform.SetParent(root.transform, false);
                moonGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
                moon = moonGo.AddComponent<Light>();
                moon.type = LightType.Directional;
                moon.color = new Color(0.62f, 0.72f, 1f);
                moon.intensity = z.MoonIntensity;
                moon.shadows = LightShadows.Soft;
                moon.shadowStrength = 0.8f;
            }

            int shadowed = 0;
            foreach (LightData l in data.lights)
            {
                if (l.type == "SUN" || l.name == "Light_Fill" || l.name == "Light_Moon") continue;
                var go = new GameObject(l.name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(l.pos[0], l.pos[1], l.pos[2]) * ZoneScale;
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(l.color[0], l.color[1], l.color[2]).gamma;
                bool fill = l.name.Contains("Fill") || l.name.Contains("Window");
                // Blender watts -> Unity intensity and reach, tuned by eye against the Blender renders
                float w = Mathf.Max(1f, l.energy);
                light.range = Mathf.Clamp(Mathf.Sqrt(w) * 1.6f, 3f, fill ? 26f : 14f) * ZoneScale;
                light.intensity = Mathf.Clamp(Mathf.Log(w, 2f) * 0.55f, 0.4f, fill ? 2.4f : 3.2f);
                bool flicker = l.name.Contains("Torch") || l.name.Contains("Fire") || l.name.Contains("Candle") || l.name.Contains("Lantern");
                if (flicker) go.AddComponent<LightFlicker>().Amount = l.name.Contains("Fire") ? 0.2f : 0.1f;
                // a few big lights cast shadows; WebGL keeps the rest cheap
                light.shadows = (l.name.Contains("Fireplace") || l.name.Contains("Chandelier")) && shadowed++ < 4 ? LightShadows.Soft : LightShadows.None;
            }

            RenderSettings.sun = moon;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = z.Ambient;
            RenderSettings.ambientEquatorColor = z.Ambient * 0.7f;
            RenderSettings.ambientGroundColor = z.Ambient * 0.35f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = z.Fog;
            RenderSettings.fogDensity = z.FogDensity;

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name != "Main Camera") continue;
                Camera cam = r.GetComponent<Camera>();
                if (cam == null) continue;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = z.Fog;
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, 250f);
            }
        }

        /// <summary>Adds the new zones to the build list (after the existing scenes).</summary>
        private static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string path in new[]
            {
                "Assets/Scenes/" + VargraveZones.SwampScene + ".unity", "Assets/Scenes/" + VargraveZones.ManorScene + ".unity",
                "Assets/Scenes/" + VargraveZones.TowerScene + ".unity", "Assets/Scenes/" + VargraveZones.SkullScene + ".unity",
                "Assets/Scenes/" + VargraveZones.UndercroftScene + ".unity",
            })
            {
                if (list.Exists(s => s.path == path)) continue;
                list.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        #endregion

        /// <summary>World bounds of every top-level model part (used to place the story content; logged by Probe).</summary>
        public static void Probe()
        {
            var sb = new StringBuilder();
            foreach (ZoneSpec z in Zones)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + z.Key + ".fbx");
                if (asset == null) continue;
                var model = (GameObject)UnityEngine.Object.Instantiate(asset);
                sb.AppendLine("== " + z.Key);
                foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Bounds b = mr.bounds;
                    sb.AppendLine($"{mr.name} c=({b.center.x:F1},{b.center.y:F1},{b.center.z:F1}) min=({b.min.x:F1},{b.min.y:F1},{b.min.z:F1}) max=({b.max.x:F1},{b.max.y:F1},{b.max.z:F1})");
                }
                UnityEngine.Object.DestroyImmediate(model);
            }
            File.WriteAllText(@"D:\Unity\newzones-bounds.txt", sb.ToString());
        }
    }
}
