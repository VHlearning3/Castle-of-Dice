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
                if (openScene != f[0])
                {
                    EditorSceneManager.OpenScene(f[0], OpenSceneMode.Single); openScene = f[0];
                    if (System.Environment.GetEnvironmentVariable("SHOTS_NOFOG") == "1") RenderSettings.fog = false;
                    if (System.Environment.GetEnvironmentVariable("SHOTS_HIDEHERO") == "1")
                        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                            if (root.name == "PlayerHero") root.SetActive(false);
                    // SHOTS_ACTIVATE=Name;Name: wake objects that only appear in combat (enemies), parents included
                    foreach (var name in (System.Environment.GetEnvironmentVariable("SHOTS_ACTIVATE") ?? "").Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries))
                        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                                if (t.name == name)
                                    for (var p = t; p != null; p = p.parent) p.gameObject.SetActive(true);
                }
                if (f[1].StartsWith("@"))
                {
                    var v = f[1].Substring(1).Split(new[] { ',' });
                    var pos = new Vector3(P(v[0]), P(v[1]), P(v[2]));
                    ShootAt(pos, P(f[2]), P(f[3]), P(f[4]), Path.Combine(outDir, tag + "_" + f[5] + ".png"));
                    continue;
                }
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

        static float P(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        static void ShootAt(Vector3 pos, float yaw, float pitch, float fov, string file)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            Render(pos, rot, fov, file);
        }

        static GameObject Find(string path)
        {
            if (path.StartsWith("*")) // "*Name": first object with that name anywhere in the scene
            {
                string name = path.Substring(1);
                foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
                return null;
            }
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
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            float dist = b.extents.magnitude / Mathf.Sin(20f * Mathf.Deg2Rad) * mul;
            Render(b.center - rot * Vector3.forward * dist, rot, 40f, file);
        }

        static void Render(Vector3 pos, Quaternion rot, float fov, string file)
        {
            var camGo = new GameObject("ShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            camGo.transform.SetPositionAndRotation(pos, rot);
            bool key = System.Environment.GetEnvironmentVariable("SHOTS_KEY") == "1"; // magenta sky, no MSAA, for painting sources
            if (key) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(1f, 0f, 1f, 1f); }
            int w = int.TryParse(System.Environment.GetEnvironmentVariable("SHOTS_W"), out var ew) ? ew : 1600;
            int h = int.TryParse(System.Environment.GetEnvironmentVariable("SHOTS_H"), out var eh) ? eh : 1000;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = key ? 1 : 4 };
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
