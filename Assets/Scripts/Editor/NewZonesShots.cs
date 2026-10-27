using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Review shots of the new zones from the game camera's angle (batch: Camera.Render into a texture, nothing saved).
    /// Each shot looks at a named object of the scene (an NPC, a fight, a door) from the given yaw, pitch and distance.
    /// The in-game screenshots with the HUD come from the PlayMode test VargraveZonesPlayTests.
    /// </summary>
    public static class NewZonesShots
    {
        private struct Shot
        {
            public string Name, Target; public float Yaw, Pitch, Distance, Fov;
            public Shot(string name, string target, float yaw, float pitch, float distance, float fov = 45f)
            { Name = name; Target = target; Yaw = yaw; Pitch = pitch; Distance = distance; Fov = fov; }
        }

        private static readonly Dictionary<string, Shot[]> Shots = new Dictionary<string, Shot[]>
        {
            [VargraveZones.SwampScene] = new[]
            {
                new Shot("Marsh_Overview", "Fight_MarshPumpkinField", 20f, 38f, 46f, 50f),
                new Shot("Marsh_PumpkinField", "Fight_MarshPumpkinField", 0f, 45f, 18f),
                new Shot("Marsh_Granny", "NPC_Granny_Bramble", 200f, 30f, 11f),
                new Shot("Marsh_Ferry", "Door_Marsh_Ferry", 250f, 35f, 14f),
                new Shot("Marsh_Casimir", "NPC_Lord_Casimir_Vargrave", 0f, 25f, 9f),
            },
            [VargraveZones.ManorScene] = new[]
            {
                new Shot("Manor_Overview", "NPC_Lord_Casimir_Vargrave", 0f, 60f, 34f, 55f),
                new Shot("Manor_Hall", "NPC_Lord_Casimir_Vargrave", 180f, 40f, 12f),
                new Shot("Manor_Library", "LoreNote_manor_casimir_diary", 200f, 50f, 14f),
            },
            [VargraveZones.TowerScene] = new[]
            {
                new Shot("Tower_Outside", "Fight_ElowenTowerCultists", 20f, 35f, 22f),
                new Shot("Tower_GroundFloor", "NPC_Note", 0f, 60f, 16f),
                new Shot("Tower_Elowen", "NPC_Elowen", 120f, 45f, 12f),
            },
            [VargraveZones.SkullScene] = new[]
            {
                new Shot("Skull_CultFight", "Fight_SkullGateCult", 0f, 35f, 22f),
                new Shot("Skull_Aldous", "NPC_Lord_Aldous_Vargrave", 60f, 25f, 11f),
            },
            [VargraveZones.UndercroftScene] = new[]
            {
                new Shot("Undercroft_Overview", "Fight_UndercroftMotherHollow", 0f, 70f, 70f, 55f),
                new Shot("Undercroft_GreatHall", "NPC_Mother_Hollow", 180f, 35f, 16f),
                new Shot("Undercroft_Barracks", "Fight_UndercroftBarracks", 270f, 45f, 20f),
                new Shot("Undercroft_Kitchen", "Fight_UndercroftKitchen", 270f, 50f, 16f),
                new Shot("Undercroft_Lab", "NPC_Lantern_Shelves", 30f, 45f, 12f),
                new Shot("Undercroft_Prison", "NPC_Lord_Casimir_Vargrave", 90f, 30f, 14f),
            },
        };

        public static void BatchCapture()
        {
            Capture(NewZonesSceneSetup.ShotFolder);
        }

        public static void Capture(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (KeyValuePair<string, Shot[]> kv in Shots)
            {
                EditorSceneManager.OpenScene("Assets/Scenes/" + kv.Key + ".unity", OpenSceneMode.Single);
                // the enemies stand inactive until their fight; show them for the review
                foreach (var room in Object.FindObjectsByType<DungeonRoomController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    foreach (GameObject e in room.roomEnemies) if (e != null && room.showEnemiesBeforeFight) e.SetActive(true);
                }
                foreach (Shot s in kv.Value) Render(folder, s);
            }
            Debug.Log("[NewZonesShots] Shots written to " + folder);
        }

        private static void Render(string folder, Shot s)
        {
            GameObject target = null;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name == s.Target) { target = t.gameObject; break; }
            }
            if (target == null) { Debug.LogWarning("[NewZonesShots] No " + s.Target); return; }
            Vector3 look = target.transform.position + Vector3.up * 1.2f;
            Quaternion rot = Quaternion.Euler(s.Pitch, s.Yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 400f;
            cam.fieldOfView = s.Fov;
            go.transform.SetPositionAndRotation(look - rot * Vector3.forward * s.Distance, rot);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(folder, s.Name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }
    }
}
