using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace CastleOfTheD20.Editor
{
    /// <summary>Review shots of the marsh exits and the manor grounds (MarshEntrancesSetup). Saves nothing.</summary>
    public static class MarshEntrancesShots
    {
        public static void BatchShots()
        {
            bool ok = true;
            try { Capture(MarshEntrancesSurvey.Arg("-shots", "D:/Unity/_shots/2026-11-30_marsh-entrances/build")); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void Capture(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(MarshEntrancesSetup.MarshScene, OpenSceneMode.Single);
            Hide("PlayerHero");
            S(folder, "m01_ferry_landing", new Vector3(10f, 0.5f, -13f), 40f, 200f, 15f);
            S(folder, "m02_ferry_from_path", new Vector3(9.6f, 0.8f, -12f), 30f, 120f, 13f);
            S(folder, "m03_ferry_from_water", new Vector3(10f, 0.8f, -13f), 25f, 330f, 14f);
            S(folder, "m04_ferry_top", new Vector3(10f, 0f, -13f), 88f, 0f, 22f);
            S(folder, "m05_tower_path", new Vector3(22f, 0.8f, -2.5f), 38f, 80f, 24f);
            S(folder, "m06_east_gate_inside", new Vector3(40f, 2f, -5f), 25f, 90f, 15f);
            S(folder, "m07_east_gate_wide", new Vector3(37f, 1.5f, -6f), 40f, 60f, 22f);
            S(folder, "m08_east_gate_outside", new Vector3(41f, 2f, -6f), 25f, 270f, 14f);
            S(folder, "m09_east_top", new Vector3(30f, 0f, -5f), 88f, 0f, 34f);
            S(folder, "m10_overview", new Vector3(18f, 0f, -8f), 55f, 30f, 55f);

            EditorSceneManager.OpenScene(MarshEntrancesSetup.ManorScene, OpenSceneMode.Single);
            Hide("PlayerHero");
            S(folder, "v01_dock_arrival", new Vector3(17.4f, 1f, -33f), 30f, 0f, 14f);
            S(folder, "v02_dock_side", new Vector3(17.4f, 0.5f, -34f), 30f, 300f, 16f);
            S(folder, "v03_approach_gate", new Vector3(17.4f, 1.5f, -21f), 25f, 0f, 14f);
            S(folder, "v04_forecourt", new Vector3(17.4f, 1f, -9f), 35f, 0f, 20f);
            S(folder, "v05_front_door", new Vector3(17.4f, 1.8f, -1f), 20f, 0f, 9f);
            S(folder, "v06_gate_from_inside", new Vector3(17.4f, 1.5f, -18f), 30f, 180f, 14f);
            S(folder, "v07_overview", new Vector3(19f, 0f, -14f), 50f, 20f, 50f);
            S(folder, "v08_top", new Vector3(19f, 0f, -12f), 88f, 0f, 45f);
            S(folder, "v09_hall_door_inside", new Vector3(17.4f, 1.5f, 3f), 35f, 180f, 10f);
            Debug.Log("[MarshEntrancesShots] written to " + folder);
        }

        private static void Hide(string name)
        {
            GameObject g = GameObject.Find(name);
            if (g != null) g.SetActive(false);
        }

        private static void S(string folder, string name, Vector3 look, float pitch, float yaw, float distance)
        {
            MarshEntrancesSurvey.Shot(folder, name, look, pitch, yaw, distance, 50f);
        }
    }
}
