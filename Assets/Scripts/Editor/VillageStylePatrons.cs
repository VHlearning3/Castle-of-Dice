using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // Village-style pass, tavern guests (test on Patron_Lass): the blocky guest gets a detailed Tripo body like the
    // village NPCs. A Humanoid copy of the farm girl's model (her own file and village animations stay as they are),
    // its texture with baked painted light (BlenderSources/VillageStyle_PaintCharacter.py, source in
    // ArtSources/VillageStyle/Characters) and the dress recoloured red, the guest's own animator, and a mug in the hand.
    // The old blocky model stays in the prefab, switched off.
    public static partial class VillageStyleBuild
    {
        const string DetailedDir = "Assets/Characters/Tavern_Patrons/Detailed/";
        const string LassPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Lass.prefab";
        const float VillageNpcScale = 3.064f;

        // The refined guests (BlenderSources/Tavern_Patrons_build.py, 2026-10-18) carry a painted atlas each
        // (Patron_X_Painted.png) and an FBX material "M_Patron_X"; map it to a URP material with that texture.
        static void ApplyPaintedPatrons(System.Text.StringBuilder log)
        {
            const string dir = "Assets/Characters/Tavern_Patrons/";
            foreach (var name in new[] { "Patron_Farmer", "Patron_Elder", "Patron_Lass", "Patron_Sellsword" })
            {
                string png = dir + name + "_Painted.png";
                if (!(AssetImporter.GetAtPath(png) is TextureImporter ti)) continue;
                if (ti.maxTextureSize != 1024 || !ti.mipmapEnabled)
                {
                    ti.maxTextureSize = 1024;
                    ti.mipmapEnabled = true;
                    ti.SaveAndReimport();
                }
                string matPath = dir + "M_" + name + "_Painted.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0.1f);
                mat.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(mat);

                var mi = (ModelImporter)AssetImporter.GetAtPath(dir + name + ".fbx");
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_" + name);
                if (!mi.GetExternalObjectMap().TryGetValue(id, out var cur) || cur != mat)
                {
                    mi.AddRemap(id, mat);
                    mi.SaveAndReimport();
                }
                log.AppendLine(name + ": painted material");
            }
        }

        static void BuildDetailedLass(System.Text.StringBuilder log)
        {
            string srcFbx = "Assets/Characters/NPC_Mirabel_3dmodelFIXED/NPC_Mirabel_3dmodel.fbx";
            string fbx = DetailedDir + "Patron_Lass_Detailed.fbx";
            string painted = "ArtSources/VillageStyle/Characters/Mirabel_Painted.png";
            if (!File.Exists(painted)) { Debug.LogError("VillageStyle: missing " + painted); return; }
            Directory.CreateDirectory(DetailedDir);
            if (!File.Exists(fbx))
            {
                File.Copy(srcFbx, fbx);
                AssetDatabase.ImportAsset(fbx);
            }
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            if (imp.animationType != ModelImporterAnimationType.Human || imp.importAnimation || imp.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
            }
            Avatar avatar = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbx)) if (o is Avatar a) avatar = a;
            if (avatar == null || !avatar.isValid || !avatar.isHuman) { Debug.LogError("VillageStyle: no valid humanoid avatar for " + fbx); return; }

            // red dress: blue-to-violet cloth turns crimson, skin, hair and leather keep their colours
            var px = LoadPixels(painted, out int w, out int h);
            for (int i = 0; i < px.Length; i++)
            {
                Color.RGBToHSV(px[i], out float hu, out float s, out float v);
                if (hu > 0.52f && hu < 0.74f && s > 0.12f)
                {
                    float k = Mathf.Clamp01((s - 0.12f) / 0.1f);
                    var red = Color.HSVToRGB(0.985f, Mathf.Clamp01(s * 1.6f + 0.25f), v * 0.82f);
                    px[i] = Color.Lerp(px[i], red, k);
                }
            }
            var tex = SaveTo(DetailedDir + "Patron_Lass_Detailed.png", px, w, h);

            string matPath = DetailedDir + "M_Patron_Lass_Detailed.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.12f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);

            var root = PrefabUtility.LoadPrefabContents(LassPrefab);
            try
            {
                var old = root.transform.Find("Model");
                // built once; a rerun leaves the prefab alone (set VILLAGESTYLE_REBUILD_LASS=1 to rebuild it)
                var stale = root.transform.Find("Model_Detailed");
                if (stale && System.Environment.GetEnvironmentVariable("VILLAGESTYLE_REBUILD_LASS") != "1") return;
                if (stale) Object.DestroyImmediate(stale.gameObject);
                var oldAnim = old.GetComponent<Animator>();
                // match the blocky guest's real standing height (its renderers, not the nominal scale)
                bool wasActive = old.gameObject.activeSelf;
                old.gameObject.SetActive(true);
                float oldHeight = 0f;
                foreach (var r in old.GetComponentsInChildren<Renderer>(true)) oldHeight = Mathf.Max(oldHeight, r.bounds.max.y - root.transform.position.y);
                old.gameObject.SetActive(wasActive);

                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx), root.transform);
                model.name = "Model_Detailed";
                model.transform.localPosition = old.localPosition;
                model.transform.localRotation = old.localRotation;
                model.transform.localScale = Vector3.one;
                float raw = 0f;
                // skinned bounds are unreliable in edit mode: measure the baked bind-pose vertices
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var baked = new Mesh();
                    r.BakeMesh(baked, false);
                    foreach (var v in baked.vertices)
                    {
                        float y = r.transform.TransformPoint(v).y;
                        lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                    }
                    Object.DestroyImmediate(baked);
                    r.sharedMaterial = mat;
                }
                raw = hi - lo;
                // same body, same size as in the village: NPC_Mirabel's model scale in Zone 1 (bounds of a skinned Tripo
                // mesh in edit mode do not give its standing height)
                model.transform.localScale = Vector3.one * VillageNpcScale;
                var anim = model.GetComponent<Animator>();
                if (anim == null) anim = model.AddComponent<Animator>();
                anim.runtimeAnimatorController = oldAnim.runtimeAnimatorController;
                anim.avatar = avatar;
                anim.applyRootMotion = false;
                anim.cullingMode = oldAnim.cullingMode;
                old.gameObject.SetActive(false);

                AttachMug(model.transform, anim, 2.8f);
                PrefabUtility.SaveAsPrefabAsset(root, LassPrefab);
                log.AppendLine("Patron_Lass: detailed model, height " + oldHeight + ", raw " + raw.ToString("F3"));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // a wooden tankard with a metal band and foam, in the right hand
        static void AttachMug(Transform model, Animator anim, float height)
        {
            Transform hand = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("RightHand")) { hand = t; break; }
            if (hand == null) { Debug.LogWarning("VillageStyle: no right hand on " + model.name); return; }
            var mug = new GameObject("Patron_Mug").transform;
            mug.SetParent(hand, false);
            float u = height / 1.75f; // world units per metre of a 1.75 m person
            Vector3 world = Vector3.one * u;
            Vector3 ls = hand.lossyScale;
            mug.localScale = new Vector3(world.x / ls.x, world.y / ls.y, world.z / ls.z);
            mug.localPosition = new Vector3(0f, 0.07f * u / ls.y, 0.05f * u / ls.z);
            mug.localRotation = Quaternion.identity;
            var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Village/M_Village_Wood.mat");
            var metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Village/M_Village_Metal.mat");
            var foam = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Village/M_Village_StripeWhite.mat");
            MugPart(mug, PrimitiveType.Cylinder, "Body", new Vector3(0f, 0f, 0f), new Vector3(0.09f, 0.075f, 0.09f), wood);
            MugPart(mug, PrimitiveType.Cylinder, "Band", new Vector3(0f, 0.03f, 0f), new Vector3(0.095f, 0.008f, 0.095f), metal);
            MugPart(mug, PrimitiveType.Cylinder, "Band2", new Vector3(0f, -0.045f, 0f), new Vector3(0.095f, 0.008f, 0.095f), metal);
            MugPart(mug, PrimitiveType.Cylinder, "Foam", new Vector3(0f, 0.078f, 0f), new Vector3(0.085f, 0.012f, 0.085f), foam);
            MugPart(mug, PrimitiveType.Cube, "Handle", new Vector3(0.06f, 0f, 0f), new Vector3(0.02f, 0.09f, 0.025f), wood);
        }

        static void MugPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static Texture2D SaveTo(string path, Color[] px, int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.maxTextureSize = 2048;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
