using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Grey Wolf remodel (2026-11-30): the new Wolf.fbx (BlenderSources/Wolf.blend, scripts in BlenderSources/Wolf_scripts)
    /// keeps the old armature, node names and takes, so only the materials change. Run in batch:
    /// -executeMethod CastleOfTheD20.Editor.WolfModelSetup.Run  (setup + review shots, needs graphics for the shots).
    /// Not a builder: it edits only M_Wolf_Fur, the painted texture import and Visual_Enemy_Wolf's material slots.
    /// </summary>
    public static class WolfModelSetup
    {
        const string TexPath = "Assets/Characters/Wolf/Wolf_Painted.png";
        const string FurMat = "Assets/Characters/Materials/M_Wolf_Fur.mat";
        const string EyeMat = "Assets/Characters/Materials/M_Wolf_Eyes.mat";
        const string DetailTex = "Assets/Materials/VillageStyle/Textures/VS_Detail_Plaster.png";
        const string VisualPrefab = "Assets/PREFABS/Characters/Visual_Enemy_Wolf.prefab";
        const string FbxPath = "Assets/Characters/Wolf/Wolf.fbx";
        public const string ShotDir = @"D:\Unity\_shots\2026-11-30_wolf\unity";

        public static void Run()
        {
            Setup();
            Shots();
        }

        [MenuItem("Tools/Castle of Dice/Wolf/Apply new wolf materials")]
        public static void Setup()
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(TexPath);
            ti.sRGBTexture = true; ti.maxTextureSize = 1024; ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed; ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();

            var fur = AssetDatabase.LoadAssetAtPath<Material>(FurMat);
            fur.shader = Shader.Find("CastleOfDice/Village Triplanar");
            fur.SetTexture("_ColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath));
            fur.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DetailTex));
            fur.SetColor("_BaseColor", Color.white);
            fur.SetFloat("_Contrast", 0.35f);
            fur.SetFloat("_TileSize", 0.45f);
            fur.SetFloat("_GrainFollowsLength", 1f);
            fur.SetFloat("_RandomOffset", 1f);
            fur.SetFloat("_Smoothness", 0.05f);
            fur.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(fur);

            var root = PrefabUtility.LoadPrefabContents(VisualPrefab);
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            smr.sharedMaterials = new[] { fur, AssetDatabase.LoadAssetAtPath<Material>(EyeMat) };
            string info = $"submeshes {smr.sharedMesh.subMeshCount}, tris {smr.sharedMesh.triangles.Length / 3}";
            PrefabUtility.SaveAsPrefabAsset(root, VisualPrefab);
            PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[WolfModel] materials applied, " + info);
        }

        /// <summary>Studio shots in a temporary scene (rest pose; batch renders do not show sampled poses) and in-scene shots in Zone 2. Nothing is saved.</summary>
        public static void Shots()
        {
            Directory.CreateDirectory(ShotDir);
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.transform.localScale = Vector3.one * 3f;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")); gm.color = new Color(0.36f, 0.45f, 0.26f);
            ground.GetComponent<Renderer>().sharedMaterial = gm;
            var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault();
            if (sun) { sun.transform.rotation = Quaternion.Euler(45f, 140f, 0f); sun.intensity = 1.3f; }
            var wolf = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefab));
            wolf.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 180f, 0));
            var anim = wolf.GetComponentInChildren<Animator>(true);
            var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
            foreach (var kv in clips)
            {
                var binds = AnimationUtility.GetCurveBindings(kv.Value);
                int missing = binds.Count(bd => anim.transform.Find(bd.path) == null && bd.path.Length > 0);
                Debug.Log($"[WolfModel] clip {kv.Key} {kv.Value.length:F2}s curves {binds.Length} missing paths {missing}");
            }
            var cam = Camera.main; cam.fieldOfView = 35f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.6f, 0.66f, 0.74f);
            Bounds b = RendBounds(wolf);
            Debug.Log($"[WolfModel] studio bounds {b.center} {b.size}");
            float d = Mathf.Max(b.size.x, b.size.y, b.size.z) * 2.1f;
            var poses = new (string clip, float t, string tag, float yaw)[]
            {
                ("Idle", 0f, "idle_34", 35f), ("Idle", 0f, "idle_side", 90f), ("Idle", 0f, "idle_front", 5f),
            };
            foreach (var p in poses)
            {
                if (clips.TryGetValue(p.clip, out var clip))
                {
                    if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
                    AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(anim.gameObject, clip, clip.length * p.t); AnimationMode.EndSampling();
                }
                Vector3 dir = Quaternion.Euler(0, p.yaw, 0) * Vector3.back;
                Vector3 c = b.center;
                cam.transform.position = c + dir * d + Vector3.up * b.size.y * 0.35f;
                cam.transform.LookAt(c);
                Save(cam, Path.Combine(ShotDir, "studio_" + p.tag + ".png"));
            }
            // close-up of the head
            if (clips.TryGetValue("Idle", out var idle)) { AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(anim.gameObject, idle, 0f); AnimationMode.EndSampling(); }
            var head = anim.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Head");
            if (head)
            {
                cam.transform.position = head.position + (Quaternion.Euler(0, 35f, 0) * Vector3.back) * (b.size.y * 0.9f) + Vector3.up * b.size.y * 0.1f;
                cam.transform.LookAt(head.position);
                Save(cam, Path.Combine(ShotDir, "studio_head.png"));
            }

            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            // in the forest
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Zone_2_ForestPath.unity", OpenSceneMode.Single);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefab);
            var wolves = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name.StartsWith("Forest_Wolf_") && t.Find("Visuals") != null).Select(t => t.Find("Visuals")).ToList();
            Debug.Log("[WolfModel] wolves in Zone 2: " + wolves.Count);
            var camGo = new GameObject("ShotCam"); var sc = camGo.AddComponent<Camera>(); sc.fieldOfView = 40f;
            int i = 0;
            foreach (var w in wolves.Take(2))
            {
                for (var t = w; t != null; t = t.parent) t.gameObject.SetActive(true);
                var wb = RendBounds(w.gameObject);
                Vector3 fwd = w.forward; fwd.y = 0; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                Vector3 dir = Quaternion.Euler(0, 40f, 0) * fwd;
                sc.transform.position = wb.center + dir * Mathf.Max(4f, wb.size.magnitude * 1.8f) + Vector3.up * wb.size.y * 1.1f;
                sc.transform.LookAt(wb.center);
                Debug.Log($"[WolfModel] zone2 {w.parent.name} bounds {wb.center} {wb.size} cam {sc.transform.position}");
                Save(sc, Path.Combine(ShotDir, $"zone2_wolf{i++}.png"));
            }
        }

        static void Save(Camera cam, string path)
        {
            const int W = 1280, H = 900;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        }

        static Bounds RendBounds(GameObject go)
        {
            // Skinned meshes: the renderer AABB is stale outside play mode, so frame the posed bones instead.
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr && smr.bones.Length > 0)
            {
                var bb = new Bounds(smr.bones[0].position, Vector3.zero);
                foreach (var t in smr.bones) if (t) bb.Encapsulate(t.position);
                bb.Expand(bb.size.magnitude * 0.25f);
                return bb;
            }
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }
    }
}
