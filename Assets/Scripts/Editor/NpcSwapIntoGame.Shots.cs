using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    public static partial class NpcSwapIntoGame
    {
        static readonly (string scene, string[] owners)[] ShotTargets =
        {
            ("Zone_2_ForestPath", new[] { "Forest_Curse_Cultist" }),
            ("Zone_4_Library", new[] { "Library_Cultist_A", "Boss_ShadowMageMalakor" }),
            ("Zone_5_CastleHall", new[] { "Pip_The_Peddler", "Ghost_Of_Sir_Aldric" }),
            ("Zone_8_BlackfenMarsh", new[] { "Marsh_Reaper_A", "Marsh_Gourdling", "NPC_Lord_Casimir_Vargrave" }),
            ("Zone_10_ElowensTower", new[] { "Tower_Acolyte" }),
            ("Zone_11_VargraveUndercroft", new[] { "Kitchen_PumpkinBrute", "Hall_MotherHollow", "Barracks_Acolyte" }),
            ("Skull_Cave_Entrance_area", new[] { "Skull_Aldous", "Skull_Reaper_A" }),
        };

        /// <summary>In-scene review shots of the swapped characters (needs graphics). Scenes are not saved.</summary>
        public static void SceneShots()
        {
            string dir = @"D:\Unity\_shots\2026-11-30_npc\ingame"; Directory.CreateDirectory(dir);
            foreach (var (sceneName, owners) in ShotTargets)
            {
                var sp = ScenePath("Assets/Scenes/" + sceneName + ".unity"); if (sp == null) continue;
                var scene = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
                var camGo = new GameObject("ShotCam"); var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 35f;
                var lightGo = new GameObject("ShotLight"); var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 0.8f;
                lightGo.transform.rotation = Quaternion.Euler(45f, 150f, 0f);
                foreach (var name in owners)
                {
                    var t = all.FirstOrDefault(x => x != null && x.name == name); if (t == null) { Debug.LogWarning("[NpcSwap] shot target missing " + name); continue; }
                    bool wasActive = t.gameObject.activeSelf; t.gameObject.SetActive(true);
                    foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.SetActive(true);
                    var vis = t.Find("Visuals") ?? t;
                    Bounds b = RendBounds(vis.gameObject);
                    Vector3 fwd = vis.forward; fwd.y = 0; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                    float dist = Mathf.Max(2.5f, b.size.y * 1.9f);
                    foreach (var (yaw, tag) in new[] { (0f, "front"), (40f, "34") })
                    {
                        Vector3 dir2 = Quaternion.Euler(0, yaw, 0) * fwd;
                        cam.transform.position = b.center + dir2 * dist + Vector3.up * b.size.y * 0.25f;
                        cam.transform.LookAt(b.center);
                        var rt = new RenderTexture(640, 720, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
                        RenderTexture.active = rt; var tex = new Texture2D(640, 720, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, 640, 720), 0, 0); tex.Apply();
                        File.WriteAllBytes(Path.Combine(dir, $"{sceneName}_{name}_{tag}.png"), tex.EncodeToPNG());
                        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                    }
                    Debug.Log($"[NpcSwap] shot {sceneName}/{name} height {b.size.y:F2}");
                }
            }
        }
    }
}
