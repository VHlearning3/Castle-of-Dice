using System.Collections.Generic;
using System.IO;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Sir Roland's close helm (2026-12-01), modelled after his painted portrait in
    /// BlenderSources/Roland_Helmet_build.py. The helm is a plain mesh that rides on the knight's exposed
    /// head bone in PlayerHero.prefab and swallows the old hood-shaped head.
    /// Batch: -executeMethod CastleOfTheD20.Editor.KnightHelmetSetup.Run   (setup + review shots)
    /// Not a builder: it writes the helm's own mesh and material and adds one child under the head bone.
    /// </summary>
    public static class KnightHelmetSetup
    {
        public const string KnightModelPath = "Assets/Characters/PlayerKnightModel_UBC.fbx";
        public const string Folder = "Assets/Characters/Player_knight_helmet";
        public const string FbxPath = Folder + "/Knight_Helmet.fbx";
        public const string TexturePath = Folder + "/Knight_Helmet_Painted.png";
        public const string MeshPath = Folder + "/Knight_Helmet.asset";
        // The first, rounder cut (Vili 2026-12-01: too chubby next to the portrait). Kept as an alternative mesh; swap the MeshFilter to use it.
        public const string WideFbxPath = Folder + "/Knight_Helmet_Wide.fbx";
        public const string WideMeshPath = Folder + "/Knight_Helmet_Wide.asset";
        public const string MaterialPath = Folder + "/M_Knight_Helmet.mat";
        public const string DetailTexturePath = "Assets/Materials/VillageStyle/Textures/VS_Detail_Iron.png";
        public const string HeroPrefabPath = "Assets/PREFABS/Players/PlayerHero.prefab";
        public const string HelmetObjectName = "Knight_Helmet";
        public const string ShaderName = "CastleOfDice/Village Triplanar";
        public const string ShotDir = @"D:\Unity\_shots\2026-12-01_roland-helmet\unity";

        public static void Run()
        {
            if (Setup()) Shots();
        }

        public static bool Setup()
        {
            AssetDatabase.Refresh();
            foreach (string fbx in new[] { FbxPath, WideFbxPath })
            {
                ModelImporter mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
                if (mi == null) { Debug.LogError($"[Helmet] {fbx} missing: run BlenderSources/Roland_Helmet_build.py"); return false; }
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.importNormals = ModelImporterNormals.Import;
                mi.isReadable = true;
                mi.SaveAndReimport();
            }

            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            ti.sRGBTexture = true;
            ti.maxTextureSize = 512;
            ti.mipmapEnabled = true;
            ti.wrapModeU = TextureWrapMode.Repeat;   // the paint wraps round the helm
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();

            Mesh saved = SaveBaked(FbxPath, MeshPath, "Knight_Helmet");
            if (saved == null || SaveBaked(WideFbxPath, WideMeshPath, "Knight_Helmet_Wide") == null) return false;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find(ShaderName));
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.shader = Shader.Find(ShaderName);
            mat.SetTexture("_ColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(DetailTexturePath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Contrast", 0.3f);
            mat.SetFloat("_TileSize", 0.35f);
            mat.SetFloat("_GrainFollowsLength", 0f);
            mat.SetFloat("_RandomOffset", 0f);       // the offset is seeded by world position: it would crawl on a walking hero
            mat.SetFloat("_Smoothness", 0.3f);
            mat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            GameObject root = PrefabUtility.LoadPrefabContents(HeroPrefabPath);
            try
            {
                HeroClassModels models = root.GetComponent<HeroClassModels>();
                GameObject knight = models != null ? models.ModelOf(CharacterClassType.Warrior) : null;
                if (knight == null) { Debug.LogError("[Helmet] PlayerHero has no knight model"); return false; }
                Transform head = null;
                foreach (Transform t in knight.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith(":Head")) head = t;
                if (head == null) { Debug.LogError("[Helmet] the knight's head bone is not exposed"); return false; }

                Transform existing = head.Find(HelmetObjectName);
                GameObject go = existing != null ? existing.gameObject : new GameObject(HelmetObjectName);
                go.transform.SetParent(head, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                go.layer = knight.layer;
                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf == null) mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = saved;
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr == null) mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                PrefabUtility.SaveAsPrefabAsset(root, HeroPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log($"[Helmet] setup done: {saved.triangles.Length / 3} tris, {saved.vertexCount} verts");
            return true;
        }

        /// <summary>
        /// The helm's FBX is authored in the knight's model space. This carries its vertices into the head
        /// bone's own space (through the head's bind pose), so it can hang on the bone as a plain mesh.
        /// </summary>
        private static Mesh SaveBaked(string fbxPath, string meshPath, string name)
        {
            Mesh mesh = BakeToHeadSpace(fbxPath);
            if (mesh == null) return null;
            mesh.name = name;
            Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (saved == null) { AssetDatabase.CreateAsset(mesh, meshPath); return mesh; }
            EditorUtility.CopySerialized(mesh, saved);
            saved.name = name;
            return saved;
        }

        private static Mesh BakeToHeadSpace(string fbxPath)
        {
            GameObject knight = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(KnightModelPath));
            GameObject helm = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath));
            try
            {
                // (the helm's root keeps its import rotation: a one-mesh FBX carries the axis change there)
                AnimatorUtility.DeoptimizeTransformHierarchy(knight);
                SkinnedMeshRenderer smr = knight.GetComponentInChildren<SkinnedMeshRenderer>(true);
                int head = -1;
                for (int i = 0; i < smr.bones.Length; i++)
                    if (smr.bones[i] != null && smr.bones[i].name.EndsWith(":Head")) head = i;
                if (head < 0) { Debug.LogError("[Helmet] no head bone in the knight's skin"); return null; }

                Matrix4x4 bodyToWorld = smr.transform.localToWorldMatrix;
                Matrix4x4 headBind = bodyToWorld * smr.sharedMesh.bindposes[head].inverse;
                Bounds body = new Bounds(bodyToWorld.MultiplyPoint3x4(smr.sharedMesh.vertices[0]), Vector3.zero);
                foreach (Vector3 v in smr.sharedMesh.vertices) body.Encapsulate(bodyToWorld.MultiplyPoint3x4(v));

                MeshFilter mf = helm.GetComponentInChildren<MeshFilter>(true);
                Mesh src = mf.sharedMesh;
                Matrix4x4 helmToWorld = mf.transform.localToWorldMatrix;
                Vector3[] sv = src.vertices;
                Bounds hb = new Bounds(helmToWorld.MultiplyPoint3x4(sv[0]), Vector3.zero);
                foreach (Vector3 v in sv) hb.Encapsulate(helmToWorld.MultiplyPoint3x4(v));
                Vector3 headPos = headBind.MultiplyPoint3x4(Vector3.zero);
                Debug.Log($"[Helmet] body bounds {body.min:F3}..{body.max:F3}, head joint {headPos:F3}, helm bounds {hb.min:F3}..{hb.max:F3}");
                // Both files must share one model space: the helm sits on the head joint and tops the old head
                Vector3 probe = headPos + Vector3.up * (body.max.y - headPos.y) * 0.5f;
                if (!hb.Contains(probe) || hb.max.y < body.max.y)
                {
                    Debug.LogError("[Helmet] the helm is not around the knight's head: the two FBX files disagree on model space");
                    return null;
                }

                Matrix4x4 m = headBind.inverse * helmToWorld;
                Vector3[] nv = src.normals;
                Vector3[] outV = new Vector3[sv.Length];
                Vector3[] outN = new Vector3[sv.Length];
                Matrix4x4 nm = m.inverse.transpose;
                for (int i = 0; i < sv.Length; i++)
                {
                    outV[i] = m.MultiplyPoint3x4(sv[i]);
                    outN[i] = nm.MultiplyVector(nv[i]).normalized;
                }
                int[] tris = src.triangles;
                if (m.determinant < 0f)
                    for (int i = 0; i < tris.Length; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }

                Mesh mesh = new Mesh { name = "Knight_Helmet" };
                mesh.SetVertices(outV);
                mesh.SetNormals(outN);
                mesh.SetUVs(0, new List<Vector2>(src.uv));
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
            finally
            {
                Object.DestroyImmediate(knight);
                Object.DestroyImmediate(helm);
            }
        }

        /// <summary>Studio shots of the hero prefab in its idle pose, with and without the helm. Nothing is saved.</summary>
        public static void Shots()
        {
            Directory.CreateDirectory(ShotDir);
            foreach (string tag in new[] { "new", "wide", "old" })
            {
                bool withHelm = tag != "old";
                EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.48f);
                Light sun = Object.FindFirstObjectByType<Light>();
                sun.transform.rotation = Quaternion.LookRotation(new Vector3(-0.55f, -0.6f, -0.6f));
                sun.intensity = 1.25f;
                sun.color = new Color(1f, 0.96f, 0.9f);

                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefabPath));
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                HeroClassModels models = go.GetComponent<HeroClassModels>();
                models.Apply(CharacterClassType.Warrior);
                GameObject model = models.ModelOf(CharacterClassType.Warrior);
                Animator animator = model.GetComponentInChildren<Animator>(true);
                AnimationClip clip = null;
                foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
                    if (c != null && clip == null && c.name.ToLowerInvariant().Contains("idle")) clip = c;
                PlayableGraph graph = default;
                if (clip != null)
                {
                    AnimationClipPlayable playable = AnimationPlayableUtilities.PlayClip(animator, clip, out graph);
                    playable.SetTime(clip.length * 0.5f);
                    graph.Evaluate();
                }

                Transform head = null;
                foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name.EndsWith(":Head")) head = t;
                Transform helm = head.Find(HelmetObjectName);
                if (helm != null) helm.gameObject.SetActive(withHelm);
                if (helm != null && tag == "wide") helm.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(WideMeshPath);

                // Batch renders do not skin: freeze each skinned mesh in its pose
                foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    Mesh baked = new Mesh();
                    smr.BakeMesh(baked, false);
                    GameObject frozen = new GameObject(smr.name + "_frozen");
                    frozen.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    frozen.AddComponent<MeshFilter>().sharedMesh = baked;
                    frozen.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    smr.enabled = false;
                }

                float h = head.position.y / 0.857f;            // the knight's height in world units
                Vector3 headC = head.position + Vector3.up * 0.065f * h;
                Vector3 bust = head.position - Vector3.up * 0.02f * h;
                Debug.Log($"[Helmet] shots (helm {withHelm}): clip {(clip != null ? clip.name : "rest")}, head {head.position:F2}, height {h:F2}");

                // the idle stance turns the body: aim the shots by the head, not by the prefab
                // (most of the helm's vertices are in the visor, so their mean leans to the front)
                Mesh helmMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
                Vector3 mean = Vector3.zero;
                foreach (Vector3 v in helmMesh.vertices) mean += v;
                mean /= helmMesh.vertexCount;
                Vector3 face = Vector3.ProjectOnPlane(head.TransformDirection(mean - helmMesh.bounds.center), Vector3.up).normalized;
                s_Facing = Quaternion.LookRotation(face, Vector3.up);
                Camera cam = Camera.main;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.33f, 0.07f, 0.06f);
                cam.fieldOfView = 24f;
                cam.nearClipPlane = 0.05f;
                Shot(cam, bust, 28f, 4f, 1.55f * h, $"{tag}_portrait_angle");
                Shot(cam, bust, -28f, 4f, 1.55f * h, $"{tag}_portrait_angle_b");
                Shot(cam, headC, 0f, 0f, 0.95f * h, $"{tag}_front");
                if (tag == "new")
                {
                    Shot(cam, headC, 40f, 8f, 0.95f * h, "new_34_left");
                    Shot(cam, headC, 90f, 0f, 0.95f * h, "new_side");
                    Shot(cam, headC, 150f, 10f, 0.95f * h, "new_back");
                }
                Shot(cam, Vector3.up * 0.55f * h, 25f, 50f, 4.2f * h, $"{tag}_game_camera");
                if (graph.IsValid()) graph.Destroy();
            }
        }

        private static Quaternion s_Facing = Quaternion.identity;

        // yaw 0 = straight in front of the hero, positive towards his right; pitch lifts the camera
        private static void Shot(Camera cam, Vector3 target, float yawDeg, float pitchDeg, float dist, string name)
        {
            float yaw = yawDeg * Mathf.Deg2Rad, pitch = pitchDeg * Mathf.Deg2Rad;
            Vector3 d = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
            cam.transform.position = target + s_Facing * d * dist;
            cam.transform.LookAt(target);

            const int size = 900;
            RenderTexture rt = new RenderTexture(size, size, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
