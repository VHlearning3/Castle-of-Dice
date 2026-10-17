using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // One-off inventory: which renderers in each zone use non-pack materials.
    public static class VillageStyleInventory
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            string[] scenes = Directory.GetFiles("Assets/Scenes", "*.unity");
            foreach (var sp in scenes)
            {
                var scene = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                sb.AppendLine("### " + sp);
                var byMat = new Dictionary<string, List<string>>();
                foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                    foreach (var m in r.sharedMaterials)
                    {
                        string mp = m ? AssetDatabase.GetAssetPath(m) : "<null>";
                        if (mp.Contains("LowPolyVillageAll")) continue;
                        string tex = "";
                        if (m && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap")) tex = " tex=" + AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap"));
                        else if (m && m.HasProperty("_MainTex") && m.GetTexture("_MainTex")) tex = " tex=" + AssetDatabase.GetAssetPath(m.GetTexture("_MainTex"));
                        string key = (m ? m.name : "null") + " | " + mp + " | " + (m ? m.shader.name : "") + tex;
                        var mf = r.GetComponent<MeshFilter>();
                        string mesh = mf && mf.sharedMesh ? mf.sharedMesh.name : (r is SkinnedMeshRenderer s && s.sharedMesh ? s.sharedMesh.name : "?");
                        if (!byMat.TryGetValue(key, out var list)) byMat[key] = list = new List<string>();
                        list.Add(Path(r.transform) + " [" + mesh + "]" + (r.gameObject.isStatic ? " S" : ""));
                    }
                }
                foreach (var kv in byMat)
                {
                    sb.AppendLine("  MAT " + kv.Key + "  x" + kv.Value.Count);
                    for (int i = 0; i < kv.Value.Count && i < 6; i++) sb.AppendLine("     " + kv.Value[i]);
                }
            }
            File.WriteAllText(System.Environment.GetEnvironmentVariable("INV_OUT") ?? "inventory.txt", sb.ToString());
        }

        // DUMP_SCENE + DUMP_PATH (root/child/...) -> world bounds and local transforms of every renderer below it
        public static void Dump()
        {
            EditorSceneManager.OpenScene(System.Environment.GetEnvironmentVariable("DUMP_SCENE"), OpenSceneMode.Single);
            var sb = new StringBuilder();
            foreach (var p in System.Environment.GetEnvironmentVariable("DUMP_PATH").Split(';'))
            {
                var parts = p.Split('/');
                Transform t = null;
                foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (r.name == parts[0]) t = r.transform;
                for (int i = 1; i < parts.Length && t; i++) t = t.Find(parts[i]);
                if (!t) { sb.AppendLine("missing " + p); continue; }
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    var tr = r.transform;
                    sb.AppendLine(string.Format("{0} lp={1} lr={2} ls={3} min={4} max={5} mat={6}", Path(tr), tr.localPosition.ToString("F3"),
                        tr.localEulerAngles.ToString("F1"), tr.localScale.ToString("F3"), r.bounds.min.ToString("F3"), r.bounds.max.ToString("F3"),
                        r.sharedMaterial ? r.sharedMaterial.name : "null"));
                }
            }
            File.WriteAllText(System.Environment.GetEnvironmentVariable("INV_OUT"), sb.ToString());
        }

        static string Path(Transform t)
        {
            string p = t.name;
            while (t.parent) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }
}
