using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Read-only survey for the Blackfen Marsh exits and the Vargrave Manor arrival (2026-11-30): dumps the scenes' root
    /// objects with bounds and renders review shots. Batch only:
    /// <c>-executeMethod CastleOfTheD20.Editor.MarshEntrancesSurvey.BatchSurvey -shots &lt;folder&gt;</c>. Saves nothing.
    /// </summary>
    public static class MarshEntrancesSurvey
    {
        public static string Arg(string flag, string fallback)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, flag);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        public static void BatchSurvey()
        {
            bool ok = true;
            try { Survey(Arg("-shots", "D:/Unity/_shots/2026-11-30_marsh-entrances/survey")); }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void Survey(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            var sb = new StringBuilder();

            EditorSceneManager.OpenScene("Assets/Scenes/Zone_8_BlackfenMarsh.unity", OpenSceneMode.Single);
            Dump(sb, "Zone_8");
            Bounds all = SceneBounds();
            sb.AppendLine("SCENE BOUNDS " + all);
            Shot(folder, "marsh_top", all.center, 89f, 0f, Mathf.Max(all.size.x, all.size.z) * 0.95f, 60f);
            foreach (string n in new[] { "Door_Marsh_Tower", "Door_Marsh_Ferry", "Door_Marsh_Forest", "Door_Marsh_SkullGate" })
            {
                GameObject d = GameObject.Find(n);
                if (d == null) continue;
                Vector3 p = d.transform.position;
                Shot(folder, n + "_top", p, 89f, 0f, 30f, 60f);
                for (int k = 0; k < 4; k++) Shot(folder, n + "_y" + (k * 90), p + Vector3.up, 30f, k * 90f, 16f, 55f);
            }

            EditorSceneManager.OpenScene("Assets/Scenes/Zone_9_VargraveManor.unity", OpenSceneMode.Single);
            Dump(sb, "Zone_9");
            all = SceneBounds();
            sb.AppendLine("SCENE BOUNDS " + all);
            Shot(folder, "manor_top", all.center, 89f, 0f, Mathf.Max(all.size.x, all.size.z) * 0.95f, 60f);
            for (int k = 0; k < 4; k++) Shot(folder, "manor_out_y" + (k * 90), all.center, 35f, k * 90f, Mathf.Max(all.size.x, all.size.z) * 1.1f, 55f);
            foreach (string n in new[] { "Spawn_Manor_From_Marsh", "Door_Manor_Marsh" })
            {
                GameObject d = GameObject.Find(n);
                if (d == null) continue;
                for (int k = 0; k < 4; k++) Shot(folder, n + "_y" + (k * 90), d.transform.position + Vector3.up, 30f, k * 90f, 12f, 55f);
            }

            System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "survey.txt"), sb.ToString());
            Debug.Log("[MarshEntrancesSurvey] written to " + folder);
        }

        public static void BatchSurvey2()
        {
            bool ok = true;
            try
            {
                var sb = new StringBuilder();
                EditorSceneManager.OpenScene("Assets/Scenes/Zone_8_BlackfenMarsh.unity", OpenSceneMode.Single);
                Children(sb, "Swamp_Model");
                sb.AppendLine("==== HEIGHTS (x,z -> y hit)");
                Physics.SyncTransforms();
                for (int z = 42; z >= -44; z -= 2)
                {
                    sb.Append(z.ToString().PadLeft(4)).Append(':');
                    for (int x = -42; x <= 42; x += 2)
                    {
                        string h = " ----";
                        RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 60f, z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore);
                        float best = -99f;
                        foreach (var hit in hits) if (hit.point.y > best && !hit.collider.name.StartsWith("Bound") && !hit.collider.name.StartsWith("Palisade")) best = hit.point.y;
                        if (best > -99f) h = best.ToString("F1").PadLeft(5);
                        sb.Append(h);
                    }
                    sb.AppendLine();
                }
                // renderer-based: which swamp parts sit at sample points (water vs ground) along the stream
                sb.AppendLine("==== SURFACE (renderer under point) row z=-14..-4, x 0..42");
                for (int z = -4; z >= -16; z -= 1)
                {
                    sb.Append(z.ToString().PadLeft(4)).Append(':');
                    for (int x = 0; x <= 42; x += 2)
                    {
                        string tag = ".";
                        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        {
                            Bounds b = r.bounds;
                            if (b.size.x > 150f) continue;
                            if (x >= b.min.x && x <= b.max.x && z >= b.min.z && z <= b.max.z && r.name.ToLower().Contains("water")) { tag = "W"; break; }
                        }
                        sb.Append(' ').Append(tag);
                    }
                    sb.AppendLine();
                }
                EditorSceneManager.OpenScene("Assets/Scenes/Zone_9_VargraveManor.unity", OpenSceneMode.Single);
                Children(sb, "Manor_Model");
                System.IO.File.WriteAllText("D:/Unity/_shots/2026-11-30_marsh-entrances/survey/survey2.txt", sb.ToString());
            }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void Children(StringBuilder sb, string rootName)
        {
            sb.AppendLine("==== " + rootName);
            GameObject root = GameObject.Find(rootName);
            foreach (Transform c in root.transform)
            {
                Bounds b = Bounds(c.gameObject);
                var mr = c.GetComponent<Renderer>();
                var mf = c.GetComponent<MeshFilter>();
                string mats = "";
                if (mr != null) foreach (var m in mr.sharedMaterials) mats += (m != null ? m.name + "|" + (m.shader != null ? m.shader.name : "") : "null") + ";";
                sb.Append(c.name).Append(" c=").Append(b.center.ToString("F1")).Append(" s=").Append(b.size.ToString("F1"))
                  .Append(" mesh=").Append(mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-")
                  .Append(" col=").Append(c.GetComponent<Collider>() != null).Append(" mats=").Append(mats)
                  .Append(" kids=").Append(c.childCount).AppendLine();
            }
        }

        private static void Dump(StringBuilder sb, string label)
        {
            sb.AppendLine("==== " + label);
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                DumpNode(sb, root.transform, 0, 2);
        }

        private static void DumpNode(StringBuilder sb, Transform t, int depth, int maxDepth)
        {
            Bounds b = Bounds(t.gameObject);
            string comps = "";
            foreach (Component c in t.GetComponents<Component>())
                if (c != null && !(c is Transform) && !(c is MeshFilter)) comps += c.GetType().Name + ",";
            sb.Append(new string(' ', depth * 2)).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)")
              .Append("  pos=").Append(t.position.ToString("F1")).Append(" rot=").Append(t.eulerAngles.y.ToString("F0"))
              .Append(" scl=").Append(t.lossyScale.ToString("F2"))
              .Append(" bounds c=").Append(b.center.ToString("F1")).Append(" s=").Append(b.size.ToString("F1"))
              .Append(" [").Append(comps).Append("] children=").Append(t.childCount).AppendLine();
            if (depth >= maxDepth || t.childCount > 40) return;
            for (int i = 0; i < t.childCount; i++) DumpNode(sb, t.GetChild(i), depth + 1, maxDepth);
        }

        public static Bounds Bounds(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private static Bounds SceneBounds()
        {
            Bounds b = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.bounds.size.magnitude > 2000f) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        public static void Shot(string folder, string name, Vector3 look, float pitch, float yaw, float distance, float fov)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 1000f;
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
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
        }
    }
}
