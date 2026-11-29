using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Survey helper for placing the asset library props: lists the objects of a scene whose names match a pattern
    /// (world position, rotation, renderer bounds) and renders review shots. Opens scenes read-only, saves nothing.
    /// Batch: -executeMethod CastleOfTheD20.Editor.AssetLibraryDecor.Survey  (-surveyScenes A,B -surveyPattern regex -surveyOut dir)
    /// </summary>
    public static class AssetLibraryDecor
    {
        public static void Survey()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string scenes = Arg(args, "-surveyScenes", "Zone_3_CastleCourtyard");
            string pattern = Arg(args, "-surveyPattern", "Rack|Shelf|Table|Chest|Fireplace|Altar|Desk|Counter");
            string outDir = Arg(args, "-surveyOut", "Logs/AssetLibrarySurvey");
            Directory.CreateDirectory(outDir);
            var rx = new Regex(pattern, RegexOptions.IgnoreCase);
            foreach (string scene in scenes.Split(','))
            {
                EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity", OpenSceneMode.Single);
                var sb = new StringBuilder();
                Bounds all = new Bounds();
                bool any = false;
                foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!any) { all = r.bounds; any = true; } else all.Encapsulate(r.bounds);
                }
                sb.AppendLine($"SCENE {scene} bounds c={all.center} s={all.size}");
                foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!rx.IsMatch(t.name)) continue;
                    Bounds b = new Bounds(t.position, Vector3.zero);
                    bool has = false;
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                    {
                        if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
                    }
                    sb.AppendLine($"{Path(t)} | pos={t.position:F2} rotY={t.eulerAngles.y:F0} | bc={b.center:F2} bs={b.size:F2}");
                }
                File.WriteAllText(System.IO.Path.Combine(outDir, scene + ".txt"), sb.ToString());
                if (any) Shot(outDir, scene + "_top", all.center, 90f, 0f, Mathf.Max(all.size.x, all.size.z) * 1.1f, 50f);
            }
            Debug.Log("[AssetLibraryDecor] Survey written to " + outDir);
        }

        /// <summary>Every library prefab in a row per category on a grey floor, rendered to review shots.</summary>
        public static void Lineup()
        {
            string outDir = Arg(System.Environment.GetCommandLineArgs(), "-surveyOut", "Logs/AssetLibrarySurvey");
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            RenderSettings.fogColor = new Color(0.55f, 0.6f, 0.65f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 10f;
            string[] cats = Directory.GetDirectories(AssetLibraryImport.PrefabRoot);
            float z = 0f;
            foreach (string dir in cats)
            {
                float x = 0f;
                foreach (string p in Directory.GetFiles(dir, "*.prefab"))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace('\\', '/'));
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    go.transform.position = new Vector3(x, 0.02f, z);
                    x += 0.6f;
                }
                float mid = (x - 0.6f) * 0.5f;
                Shot(outDir, "Lineup_" + System.IO.Path.GetFileName(dir), new Vector3(mid, 0.5f, z), 15f, 0f, mid * 2.2f + 2f, 40f);
                z -= 3f;
            }
            Debug.Log("[AssetLibraryDecor] Lineup shots in " + outDir);
        }

        public static void SurveyAndLineup() { Lineup(); Survey(); }

        public static void ImportAndReview() { AssetLibraryImport.Run(); SurveyAndLineup(); }

        public static void PlaceAll() { AssetLibraryPlacement.Run(); AssetLibraryHeroItems.Run(); HeroCheck(); Shots(); }

        /// <summary>
        /// Review shots: -shots "Scene;name;x,y,z;pitch;yaw;distance|..." (one scene opened per entry group, nothing saved).
        /// </summary>
        public static void Shots()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string outDir = Arg(args, "-surveyOut", "Logs/AssetLibrarySurvey");
            Directory.CreateDirectory(outDir);
            string open = null;
            foreach (string entry in Arg(args, "-shots", "").Split('|'))
            {
                string[] f = entry.Split(';');
                if (f.Length < 6) continue;
                if (f[0] != open)
                {
                    EditorSceneManager.OpenScene("Assets/Scenes/" + f[0] + ".unity", OpenSceneMode.Single);
                    open = f[0];
                }
                string[] v = f[2].Split(',');
                var look = new Vector3(F(v[0]), F(v[1]), F(v[2]));
                Shot(outDir, f[1], look, F(f[3]), F(f[4]), F(f[5]), f.Length > 6 ? F(f[6]) : 45f);
            }
            Debug.Log("[AssetLibraryDecor] Shots written to " + outDir);
        }

        private static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The hero weapon prefabs and the potion pickup next to the old item models, for a before/after look.</summary>
        public static void HeroCheck()
        {
            string outDir = Arg(System.Environment.GetCommandLineArgs(), "-surveyOut", "Logs/AssetLibrarySurvey");
            Directory.CreateDirectory(outDir);
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            RenderSettings.fogColor = new Color(0.55f, 0.6f, 0.65f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 3f;
            string[] paths = { "Assets/PREFABS/Items/Weapon_MageStaff.prefab", "Assets/PREFABS/Items/Weapon_RogueDagger_R.prefab",
                               "Assets/PREFABS/Items/Weapon_RogueDagger_L.prefab", "Assets/PREFABS/Pickups/Pickup_HealthPotion.prefab",
                               "Assets/Models/Items/Mage_Staff.fbx", "Assets/Models/Items/Rogue_Daggers.fbx" };
            float x = -2.5f;
            foreach (string p in paths)
            {
                var a = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (a == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(a);
                go.transform.position = new Vector3(x, 1.2f, 0f);
                x += 1.0f;
            }
            Shot(outDir, "Hero_Weapons", new Vector3(0f, 1.2f, 0f), 5f, 0f, 6f, 45f);
            Shot(outDir, "Hero_Weapons_Side", new Vector3(0f, 1.2f, 0f), 5f, 90f, 6f, 45f);
        }

        internal static string Path(Transform t)
        {
            string p = t.name;
            while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }

        internal static string Arg(string[] args, string name, string fallback)
        {
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return fallback;
        }

        /// <summary>Renders the scene from a point looking at <paramref name="look"/> (yaw/pitch in degrees).</summary>
        internal static void Shot(string folder, string name, Vector3 look, float pitch, float yaw, float distance, float fov = 45f)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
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
            File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }
    }
}
