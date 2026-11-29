using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Brings in the weapons and items of the Blender asset library
    /// (D:\Unity\Blender_Scenes\AssetLibrary\CastleOfDice_Assets.blend, exported by BlenderSources/AssetLibrary_export.py
    /// to Assets/Models/AssetLibrary/&lt;Category&gt;/&lt;Name&gt;.fbx). Each Blender material becomes a
    /// "CastleOfDice/Village Triplanar" material tinted with its colour (same colours share one material), and each
    /// model gets a prefab in Assets/PREFABS/AssetLibrary/&lt;Category&gt;. Weapons pivot on the grip, items on their base;
    /// the long axis points up (+Y). Only touches its own folders: no scene is opened or saved.
    /// Batch: -executeMethod CastleOfTheD20.Editor.AssetLibraryImport.Run
    /// </summary>
    public static class AssetLibraryImport
    {
        public const string ModelRoot = "Assets/Models/AssetLibrary";
        public const string MaterialRoot = "Assets/Materials/AssetLibrary";
        public const string PrefabRoot = "Assets/PREFABS/AssetLibrary";
        private const string MaterialsJson = ModelRoot + "/AssetLibrary_materials.json";

        [System.Serializable] private class MatData { public string name; public float[] color; public float[] emission; public float alpha; }
        [System.Serializable] private class MatList { public MatData[] materials; }

        private enum Kind { Wood, Iron, Plaster }

        public static void Run()
        {
            AssetDatabase.Refresh();
            Directory.CreateDirectory(MaterialRoot);
            Directory.CreateDirectory(PrefabRoot);

            Dictionary<string, Material> byName = BuildMaterials();
            int count = 0;
            foreach (string fbx in Directory.GetFiles(ModelRoot, "*.fbx", SearchOption.AllDirectories))
            {
                string path = fbx.Replace('\\', '/');
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;

                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importBlendShapes = false;
                importer.addCollider = false;
                importer.isReadable = false;
                importer.importNormals = ModelImporterNormals.Import;
                foreach (var kv in byName)
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                importer.SaveAndReimport();

                string category = Path.GetFileName(Path.GetDirectoryName(path));
                string name = Path.GetFileNameWithoutExtension(path);
                string folder = PrefabRoot + "/" + category;
                Directory.CreateDirectory(folder);

                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var root = new GameObject(name);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                inst.transform.SetParent(root.transform, false);
                inst.name = "Model";
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                PrefabUtility.SaveAsPrefabAsset(root, folder + "/" + name + ".prefab");
                Object.DestroyImmediate(root);
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[AssetLibraryImport] {count} models, {new HashSet<Material>(byName.Values).Count} materials.");
        }

        private static Dictionary<string, Material> BuildMaterials()
        {
            var result = new Dictionary<string, Material>();
            var shared = new Dictionary<string, Material>();
            var list = JsonUtility.FromJson<MatList>(File.ReadAllText(MaterialsJson));
            foreach (MatData m in list.materials)
            {
                Color c = new Color(m.color[0], m.color[1], m.color[2]).gamma;
                Color e = new Color(m.emission[0], m.emission[1], m.emission[2]);
                bool glows = e.maxColorComponent > 0.001f;
                Kind kind = KindOf(m.name);
                bool shiny = IsShiny(m.name);

                // Same look = same material
                string key = string.Format(CultureInfo.InvariantCulture, "{0}_{1:X2}{2:X2}{3:X2}{4}{5}", kind,
                    Mathf.RoundToInt(c.r * 20f), Mathf.RoundToInt(c.g * 20f), Mathf.RoundToInt(c.b * 20f), glows ? "_Glow" : "", shiny ? "_Shiny" : "");
                if (!shared.TryGetValue(key, out Material mat))
                {
                    string path = MaterialRoot + "/M_AL_" + key + ".mat";
                    mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    var template = Resources.Load<Material>("VillageStyle/VS_Template_" + kind);
                    if (mat == null)
                    {
                        mat = new Material(template);
                        AssetDatabase.CreateAsset(mat, path);
                    }
                    else mat.CopyPropertiesFromMaterial(template);
                    mat.SetColor("_BaseColor", c);
                    // Small props: finer detail than buildings
                    mat.SetFloat("_TileSize", kind == Kind.Iron ? 0.25f : 0.3f);
                    if (shiny) { mat.SetFloat("_Smoothness", 0.55f); mat.SetFloat("_Shine", 1f); mat.SetFloat("_Contrast", 0.3f); }
                    if (glows)
                    {
                        mat.SetFloat("_Glow", 0.6f);
                        mat.SetColor("_EmissionColor", e.gamma * 0.5f);
                        mat.EnableKeyword("_EMISSION");
                    }
                    EditorUtility.SetDirty(mat);
                    shared[key] = mat;
                }
                result[m.name] = mat;
            }
            return result;
        }

        private static Kind KindOf(string n)
        {
            string s = n.ToLowerInvariant();
            if (s.Contains("wood") || s.Contains("haft") || s.Contains("shaft") || s.Contains("mahogany") || s.Contains("mallet") || s.Contains("cork"))
                return Kind.Wood;
            if (s.Contains("steel") || s.Contains("iron") || s.Contains("gold") || s.Contains("copper") || s.Contains("brass") ||
                s.Contains("rim") || s.Contains("edge") || s.Contains("buckle") || s.Contains("rust") || s.Contains("metal") || s.Contains("band"))
                return Kind.Iron;
            return Kind.Plaster;
        }

        private static bool IsShiny(string n)
        {
            string s = n.ToLowerInvariant();
            return s.Contains("gem") || s.Contains("glass") || s.Contains("crystal") || s.Contains("amethyst") || s.Contains("glint") ||
                   s.Contains("sapphire") || s.Contains("emerald") || s.Contains("ruby");
        }
    }
}
