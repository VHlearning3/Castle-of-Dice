using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Review renders for the NPC fixes of 2026-11-30 (waitress hands and trays, BlondeElf hands), drawn in a
    /// preview scene so no scene is touched. Batch: -executeMethod CastleOfTheD20.Editor.NpcFixShots.Run
    /// (output folder from NPC_SHOTS_DIR, default D:/Unity/_shots/2026-11-30_npc-fixes/after).
    /// </summary>
    public static class NpcFixShots
    {
        public static void Run()
        {
            string dir = System.Environment.GetEnvironmentVariable("NPC_SHOTS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "D:/Unity/_shots/2026-11-30_npc-fixes/after";
            Directory.CreateDirectory(dir);
            Render("Assets/PREFABS/NPCs/NPC_Elf_Waitress.prefab", "waitress", new[] { "Idle", "Walk", "Serve" }, dir);
            Render("Assets/Characters/BlondeElf/BlondeElf.prefab", "blondeelf", new string[0], dir);
            Debug.Log("[NpcFixShots] done -> " + dir);
        }

        private static void Render(string prefabPath, string label, string[] states, string dir)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var sun = new GameObject("Sun");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sun, scene);
                var light = sun.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.4f;
                sun.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
                var camGo = new GameObject("Cam");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.35f, 0.4f, 0.45f);
                cam.fieldOfView = 30f;
                var rt = new RenderTexture(900, 900, 24);
                cam.targetTexture = rt;
                var tex = new Texture2D(900, 900, TextureFormat.RGB24, false);

                foreach (var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;   // no frames pass in batch
                var trays = go.GetComponentsInChildren<TrayLeveler>(true);
                Call(trays, "Awake");
                var animator = go.GetComponentInChildren<Animator>();
                if (states.Length == 0) states = new[] { "" };
                foreach (string state in states)
                {
                    if (animator != null && state.Length > 0)
                    {
                        animator.Rebind();
                        animator.Play(state, 0, 0.35f);
                        animator.Update(0.02f);
                    }
                    Call(trays, "LateUpdate");
                    foreach (var tray in trays)
                    {
                        Transform hand = tray.transform.parent;
                        // Level close-ups of each tray on its hand, from the side and the front
                        foreach (float yaw in new[] { 90f, 0f })
                        {
                            cam.orthographic = true;
                            cam.orthographicSize = 0.32f;
                            Vector3 c = hand.position + Vector3.up * 0.05f;
                            cam.transform.position = c + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 3f;
                            cam.transform.LookAt(c);
                            cam.Render();
                            RenderTexture.active = rt;
                            tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0);
                            tex.Apply();
                            RenderTexture.active = null;
                            File.WriteAllBytes(Path.Combine(dir, $"{label}_{state}_{tray.name}_close{yaw}.png"), tex.EncodeToPNG());
                            cam.orthographic = false;
                        }
                        Debug.Log($"[Tray] {state} {tray.name}: trayMinY {tray.GetComponent<Renderer>().bounds.min.y:F3} handY {hand.position.y:F3} pos {tray.transform.position.y:F3} up {tray.transform.rotation * Vector3.forward}");
                    }
                    Bounds b = new Bounds(go.transform.position, Vector3.zero);
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                    foreach (float yaw in new[] { 0f, 60f, 300f })
                    {
                        Vector3 look = b.center + Vector3.up * b.extents.y * 0.25f;
                        cam.transform.position = look + Quaternion.Euler(12f, yaw + 180f, 0f) * Vector3.back * -(b.size.y * 2.1f);
                        cam.transform.LookAt(look);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        string name = label + (state.Length > 0 ? "_" + state : "") + "_" + yaw + ".png";
                        File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
                    }
                }
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        /// <summary>Logs how far the tray's palm point sits above the hand's skin in each pose (tunes TrayLeveler.lift).</summary>
        public static void MeasurePalms()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/NPCs/NPC_Elf_Waitress.prefab"), scene);
                var animator = go.GetComponentInChildren<Animator>();
                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
                foreach (string state in new[] { "Idle", "Serve", "Walk" })
                {
                    foreach (float t in new[] { 0.1f, 0.35f, 0.7f })
                    {
                        animator.Rebind();
                        animator.Play(state, 0, t);
                        animator.Update(0.02f);
                        // Skin by hand: each vertex follows its strongest bone (enough near the hand)
                        Mesh shared = smr.sharedMesh;
                        Vector3[] local = shared.vertices;
                        BoneWeight[] bw = shared.boneWeights;
                        Matrix4x4[] bind = shared.bindposes;
                        var verts = new Vector3[local.Length];
                        for (int i = 0; i < local.Length; i++)
                            verts[i] = (smr.bones[bw[i].boneIndex0].localToWorldMatrix * bind[bw[i].boneIndex0]).MultiplyPoint3x4(local[i]);
                        Matrix4x4 toWorld = Matrix4x4.identity;
                        var mesh = new Mesh();
                        foreach (string side in new[] { "l", "r" })
                        {
                            Transform hand = null, mid = null;
                            foreach (Transform tr in go.GetComponentsInChildren<Transform>())
                            {
                                if (tr.name == "hand_" + side) hand = tr;
                                if (tr.name == "middle_01_" + side) mid = tr;
                            }
                            Vector3 palm = Vector3.Lerp(hand.position, mid.position, 0.6f);
                            float top = float.MinValue;
                            int n = 0;
                            foreach (Vector3 v in verts)
                            {
                                Vector3 w = toWorld.MultiplyPoint3x4(v);
                                Vector3 d = w - palm;
                                d.y = 0f;
                                if (d.magnitude < 0.06f && Mathf.Abs(w.y - palm.y) < 0.2f) { top = Mathf.Max(top, w.y); n++; }
                            }
                            Debug.Log($"[Palm] {state} t{t} {side}: palmY {palm.y:F3} skinTop {top:F3} gap {(palm.y - top):F3} n {n} handY {hand.position.y:F3} midY {mid.position.y:F3}");
                        }
                        Object.DestroyImmediate(mesh);
                    }
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Call(Component[] components, string method)
        {
            foreach (var c in components)
            {
                MethodInfo m = c.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (m != null) m.Invoke(c, null);
            }
        }
    }
}
