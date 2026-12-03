using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>Survey helpers of ZoneExtensionsSetup: scene dumps and plan views used while placing the extensions.</summary>
    public static partial class ZoneExtensionsSetup
    {

        public static void BatchSurvey()
        {
            bool ok = true;
            try
            {
                System.IO.Directory.CreateDirectory(ShotFolder + @"\survey");
                var sb = new StringBuilder();
                Survey(sb, "Assets/Scenes/Zone_3_CastleCourtyard.unity", new[] { new Vector4(0f, -85f, 80f, 60f), new Vector4(0f, -85f, 45f, 60f) });
                Survey(sb, "Assets/Scenes/Zone_8_BlackfenMarsh.unity", new[] { new Vector4(0f, 0f, 60f, 60f) });
                Survey(sb, "Assets/Scenes/Zone_9_VargraveManor.unity", null);
                Survey(sb, "Assets/Scenes/Zone_11_VargraveUndercroft.unity", null);
                System.IO.File.WriteAllText(ShotFolder + @"\survey\survey.txt", sb.ToString());
            }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BatchSurvey2()
        {
            bool ok = true;
            try
            {
                string dir = ShotFolder + @"\survey2";
                System.IO.Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                Region(sb, dir, "Assets/Scenes/Zone_3_CastleCourtyard.unity", "yardE", new Rect(0f, -138f, 22f, 36f), 60f, false);
                System.IO.File.WriteAllText(dir + @"\survey3.txt", sb.ToString());
            }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void Region(StringBuilder sb, string dir, string scenePath, string key, Rect r, float camY, bool heights)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            sb.AppendLine("==================== " + key + " " + r);
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                Renderer rr = t.GetComponent<Renderer>();
                Collider cc = t.GetComponent<Collider>();
                Light ll = t.GetComponent<Light>();
                if (rr == null && cc == null && ll == null) continue;
                Bounds b = rr != null ? rr.bounds : cc != null ? cc.bounds : new Bounds(t.position, Vector3.zero);
                if (b.max.x < r.xMin || b.min.x > r.xMax || b.max.z < r.yMin || b.min.z > r.yMax) continue;
                if (b.size.x > 150f) continue;
                string mat = rr != null && rr.sharedMaterial != null ? rr.sharedMaterial.name : "";
                sb.AppendLine($"OBJ {Path(t)} min{b.min} max{b.max} col={(cc != null ? cc.GetType().Name + (cc.isTrigger ? "(trig)" : "") : "-")} mat={mat} layer={t.gameObject.layer}{(ll != null ? " LIGHT " + ll.color + " i" + ll.intensity + " r" + ll.range : "")}");
            }
            if (heights)
            {
                sb.AppendLine("HEIGHTS (rows z from max to min, cols x from min to max, step 2)");
                for (float z = r.yMax; z >= r.yMin; z -= 2f)
                {
                    var line = new StringBuilder($"z{z,6:F0}: ");
                    for (float x = r.xMin; x <= r.xMax; x += 2f)
                    {
                        if (Physics.Raycast(new Vector3(x, camY, z), Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore)) line.Append($"{hit.point.y,6:F2}");
                        else line.Append("  none");
                    }
                    sb.AppendLine(line.ToString());
                }
            }
            sb.AppendLine($"RENDER ambient {RenderSettings.ambientMode} sky {RenderSettings.ambientSkyColor} eq {RenderSettings.ambientEquatorColor} gr {RenderSettings.ambientGroundColor} fog {RenderSettings.fog} {RenderSettings.fogColor} {RenderSettings.fogMode} {RenderSettings.fogStartDistance}-{RenderSettings.fogEndDistance} d{RenderSettings.fogDensity}");
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) sb.AppendLine($"DIRLIGHT {l.name} {l.color} {l.intensity} rot {l.transform.eulerAngles}");
            float half = Mathf.Max(r.width, r.height) * 0.5f + 1f;
            sb.AppendLine($"SHOT {key}: centre x={r.center.x} z={r.center.y} half={half}");
            Ortho(dir + @"\" + key + ".png", r.center.x, r.center.y, half, camY);
        }

        public static void Persp(string dir, string name, Vector3 look, float pitch, float yaw, float distance, float fov)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 400f;
            cam.fieldOfView = fov;
            go.transform.SetPositionAndRotation(look - rot * Vector3.forward * distance, rot);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }

        private static void Survey(StringBuilder sb, string scenePath, Vector4[] windows)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string key = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            sb.AppendLine("==================== " + key);
            Bounds all = new Bounds(); bool has = false;
            float heroY = 0f;
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                Renderer[] rs = r.GetComponentsInChildren<Renderer>(false);
                string b = "";
                if (rs.Length > 0)
                {
                    Bounds bb = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) bb.Encapsulate(rs[i].bounds);
                    b = $" bounds min{bb.min} max{bb.max}";
                    if (r.activeInHierarchy && !r.name.Contains("Safety") && !r.name.Contains("Outer_Ground"))
                    {
                        if (!has) { all = bb; has = true; } else all.Encapsulate(bb);
                    }
                }
                sb.AppendLine($"ROOT {r.name} active={r.activeSelf} pos{r.transform.position} rotY={r.transform.eulerAngles.y:F0} children={r.transform.childCount}{b}");
                if (r.name == "PlayerHero") heroY = r.transform.position.y;
                if (r.transform.childCount <= 60)
                {
                    foreach (Transform c in r.transform)
                    {
                        Renderer[] crs = c.GetComponentsInChildren<Renderer>(false);
                        string cb = "";
                        if (crs.Length > 0)
                        {
                            Bounds bb = crs[0].bounds;
                            for (int i = 1; i < crs.Length; i++) bb.Encapsulate(crs[i].bounds);
                            cb = $" bounds min{bb.min} max{bb.max}";
                        }
                        sb.AppendLine($"   - {c.name} active={c.gameObject.activeSelf} pos{c.position}{cb}");
                    }
                }
            }
            foreach (DoorTeleporter d in Object.FindObjectsByType<DoorTeleporter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Collider col = d.GetComponent<Collider>();
                sb.AppendLine($"DOOR {Path(d.transform)} active={d.gameObject.activeInHierarchy} pos{d.transform.position} -> {d.TargetSceneName}/{d.TargetSpawnPointName} zone={d.DestinationZone} flag='{d.RequiredStoryFlag}' walk={d.TriggerOnWalk} msg='{d.LockedMessage}' col={(col != null ? col.bounds.ToString() : "none")}");
            }
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name.StartsWith("Spawn") || t.name.Contains("SpawnPoint")) sb.AppendLine($"SPAWN {Path(t)} pos{t.position} rotY={t.eulerAngles.y:F0}");
            }
            foreach (DungeonRoomController c in Object.FindObjectsByType<DungeonRoomController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(c);
                SerializedProperty area = so.FindProperty("gridAreaXZ");
                SerializedProperty fit = so.FindProperty("fitGridAroundPlayer");
                sb.AppendLine($"ROOM {Path(c.transform)} pos{c.transform.position} key={c.roomKey} grid={c.gridWidth}x{c.gridHeight} area={(area != null ? area.rectValue.ToString() : "?")} fit={(fit != null ? fit.boolValue.ToString() : "?")}");
                foreach (Collider col in c.GetComponentsInChildren<Collider>(true)) sb.AppendLine($"     col {col.name} trig={col.isTrigger} {col.bounds}");
                foreach (GameObject e in c.roomEnemies) if (e != null) sb.AppendLine($"     enemy {e.name} pos{e.transform.position}");
            }
            foreach (MonoBehaviour m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (m == null) continue;
                string n = m.GetType().Name;
                if (n == "CombatGrid" || n == "GridManager" || n.Contains("Encounter") || n == "VargraveNpc" || n == "SavePoint" || n.Contains("Patrol"))
                    sb.AppendLine($"COMP {n} {Path(m.transform)} pos{m.transform.position}");
            }
            sb.AppendLine($"ALL bounds min{all.min} max{all.max} heroY={heroY}");

            var list = new List<Vector4>();
            if (windows != null) list.AddRange(windows);
            list.Add(new Vector4(all.center.x, all.center.z, Mathf.Max(all.extents.x, all.extents.z) + 2f, all.max.y + 5f));
            list.Add(new Vector4(all.center.x, all.center.z, Mathf.Max(all.extents.x, all.extents.z) + 2f, heroY + 4f));
            for (int i = 0; i < list.Count; i++)
            {
                Vector4 w = list[i];
                sb.AppendLine($"SHOT {key}_{i}: centre x={w.x} z={w.y} half={w.z} camY={w.w} (1400 px square, +Z up, +X right)");
                Ortho(ShotFolder + @"\survey\" + key + "_" + i + ".png", w.x, w.y, w.z, w.w);
            }
        }

        public static void Ortho(string file, float cx, float cz, float half, float camY, int px = 1400, bool grid = true)
        {
            var temp = new List<GameObject>();
            if (grid)
            {
                var red = new Material(Shader.Find("Universal Render Pipeline/Unlit")); red.SetColor("_BaseColor", new Color(1f, 0.2f, 0.2f));
                var yel = new Material(Shader.Find("Universal Render Pipeline/Unlit")); yel.SetColor("_BaseColor", new Color(1f, 1f, 0.2f));
                float w = half / 350f;
                for (float g = Mathf.Ceil((cx - half) / 10f) * 10f; g <= cx + half; g += 10f)
                {
                    GameObject l = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    l.transform.position = new Vector3(g, camY - 1f, cz); l.transform.localScale = new Vector3(Mathf.Abs(g) < 0.01f ? w * 2.5f : w, 0.01f, half * 2f);
                    l.GetComponent<Renderer>().sharedMaterial = Mathf.RoundToInt(g) % 50 == 0 ? yel : red; temp.Add(l);
                }
                for (float g = Mathf.Ceil((cz - half) / 10f) * 10f; g <= cz + half; g += 10f)
                {
                    GameObject l = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    l.transform.position = new Vector3(cx, camY - 1f, g); l.transform.localScale = new Vector3(half * 2f, 0.01f, Mathf.Abs(g) < 0.01f ? w * 2.5f : w);
                    l.GetComponent<Renderer>().sharedMaterial = Mathf.RoundToInt(g) % 50 == 0 ? yel : red; temp.Add(l);
                }
            }
            var go = new GameObject("ShotCamera");
            Camera cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = half;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.5f; cam.farClipPlane = 500f;
            go.transform.SetPositionAndRotation(new Vector3(cx, camY, cz), Quaternion.Euler(90f, 0f, 0f));
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            var rt = new RenderTexture(px, px, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(px, px, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, px, px), 0, 0); tex.Apply();
            System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; RenderSettings.fog = fog;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
            foreach (GameObject t in temp) Object.DestroyImmediate(t);
        }
    }
}
