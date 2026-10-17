using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // Batch-mode before/after shots for the village-style pass.
    // SHOTS_OUT = folder, SHOTS_TAG = file prefix, SHOTS_LIST = file with lines "scenePath|objectPath|yaw|pitch|distMul|name".
    public static class VillageStyleShots
    {
        public static void Run()
        {
            string outDir = System.Environment.GetEnvironmentVariable("SHOTS_OUT");
            string tag = System.Environment.GetEnvironmentVariable("SHOTS_TAG") ?? "shot";
            string list = System.Environment.GetEnvironmentVariable("SHOTS_LIST");
            Directory.CreateDirectory(outDir);
            string openScene = null;
            foreach (var raw in File.ReadAllLines(list))
            {
                if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith("#")) continue;
                var f = raw.Split('|');
                if (openScene != f[0]) { EditorSceneManager.OpenScene(f[0], OpenSceneMode.Single); openScene = f[0]; }
                var go = Find(f[1]);
                if (!go) { Debug.LogWarning("SHOT missing " + f[1]); continue; }
                var b = new Bounds(go.transform.position, Vector3.zero);
                bool any = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (r is ParticleSystemRenderer) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                float yaw = float.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture);
                float pitch = float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture);
                float mul = float.Parse(f[4], System.Globalization.CultureInfo.InvariantCulture);
                Shoot(b, yaw, pitch, mul, Path.Combine(outDir, tag + "_" + f[5] + ".png"));
            }
        }

        static GameObject Find(string path)
        {
            var parts = path.Split('/');
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name != parts[0]) continue;
                Transform t = root.transform;
                for (int i = 1; i < parts.Length && t; i++) t = t.Find(parts[i]);
                if (t) return t.gameObject;
            }
            return null;
        }

        static void Shoot(Bounds b, float yaw, float pitch, float mul, string file)
        {
            var camGo = new GameObject("ShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            float dist = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * mul;
            camGo.transform.SetPositionAndRotation(b.center - rot * Vector3.forward * dist, rot);
            const int w = 1600, h = 1000;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camGo);
        }
    }
}
