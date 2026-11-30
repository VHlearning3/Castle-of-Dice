using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Puts the new UBC hermit (Assets/Characters/NPC_UBC/ForestHermit) into NPC_Forest_Hermit.prefab, which the
    /// Whispering Woods scene uses. Only the "Model" child changes: root, collider, ForestHermit and the seated
    /// Sit_Idle / Sit_Speak animator stay (the clips are Humanoid, so they retarget to the new avatar).
    /// After the swap the Model was hand-tuned in the prefab (scale 1.4, lifted 0.12) so the shorter UBC legs still
    /// put his hips on the log top (ForestHermitPlayTests); Swap() leaves an already swapped prefab alone.
    /// Batch: -executeMethod CastleOfTheD20.Editor.NpcHermitSwap.Swap | .Shots
    /// </summary>
    public static class NpcHermitSwap
    {
        const string NewModel = "Assets/Characters/NPC_UBC/ForestHermit/NPC_ForestHermit.prefab";
        const string Controller = "Assets/Characters/Animators/NPC_Forest_Hermit_Animator.controller";
        const string ShotDir = @"D:\Unity\_shots\2026-11-30_npc-oldmodels";

        /// <summary>Before shots, swap, after shots in one batch run.</summary>
        public static void All()
        {
            Shots(); Swap(); Shots();
        }

        public static void Swap()
        {
            AssetDatabase.Refresh();
            var root = PrefabUtility.LoadPrefabContents(ForestHermitSetup.PrefabPath);
            try
            {
                Transform old = root.transform.Find("Model");
                if (old == null) { Debug.LogError("[HermitSwap] no Model child"); return; }
                var oldSrc = PrefabUtility.GetCorrespondingObjectFromOriginalSource(old.gameObject);
                if (oldSrc && AssetDatabase.GetAssetPath(oldSrc) == NewModel) { Debug.Log("[HermitSwap] already swapped"); return; }

                float oh = BoneHeight(old.gameObject);
                int idx = old.GetSiblingIndex();
                Quaternion rot = old.localRotation;
                Object.DestroyImmediate(old.gameObject);

                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(NewModel), root.transform);
                go.name = "Model";
                go.transform.SetSiblingIndex(idx);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = rot;
                go.transform.localScale = Vector3.one;
                float nh = BoneHeight(go);
                float s = nh > 0.01f ? oh / nh : 1f;
                go.transform.localScale = Vector3.one * s;

                Animator anim = go.GetComponentInChildren<Animator>();
                if (anim == null) anim = go.AddComponent<Animator>();
                anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Bounds b = smr.localBounds; b.Expand(b.size.magnitude * 0.4f); smr.localBounds = b;
                }
                PrefabUtility.SaveAsPrefabAsset(root, ForestHermitSetup.PrefabPath);
                Debug.Log($"[HermitSwap] old head height {oh:F2}, new unscaled {nh:F2}, scale {s:F3}, avatar {(anim.avatar ? anim.avatar.name : "-")}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Head bone above the lower foot bone, in the prefab's default (standing) pose, world units.</summary>
        static float BoneHeight(GameObject go)
        {
            var a = go.GetComponentInChildren<Animator>();
            if (a == null || a.avatar == null || !a.avatar.isHuman) { Debug.LogWarning("[HermitSwap] no humanoid on " + go.name); return 0f; }
            Transform head = a.GetBoneTransform(HumanBodyBones.Head), lf = a.GetBoneTransform(HumanBodyBones.LeftFoot), rf = a.GetBoneTransform(HumanBodyBones.RightFoot);
            return head.position.y - Mathf.Min(lf.position.y, rf.position.y);
        }

        /// <summary>Bind-pose bounds from the baked skinned meshes (props from the AssetLibrary left out).</summary>
        static Bounds BindBounds(GameObject go)
        {
            bool any = false; var b = new Bounds(go.transform.position, Vector3.zero); var tmp = new Mesh();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(r.gameObject);
                if (src && AssetDatabase.GetAssetPath(src).Contains("/AssetLibrary/")) continue;
                Vector3[] vs; Matrix4x4 m;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh)
                { smr.BakeMesh(tmp, true); vs = tmp.vertices; m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one); }
                else
                { var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue; vs = mf.sharedMesh.vertices; m = r.transform.localToWorldMatrix; }
                foreach (var v in vs) { var w = m.MultiplyPoint3x4(v); if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w); }
            }
            Object.DestroyImmediate(tmp);
            return b;
        }

        /// <summary>The hermit on his log in Zone_2, seated pose sampled, from four angles (needs graphics). Not saved.</summary>
        public static void Shots()
        {
            string tag = File.Exists(Path.Combine(ShotDir, "hermit_before_front.png")) ? "after" : "before";
            Directory.CreateDirectory(ShotDir);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Zone_2_ForestPath.unity", OpenSceneMode.Single);
            var hermit = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ForestHermit>(true)).FirstOrDefault();
            if (hermit == null) { Debug.LogError("[HermitSwap] no hermit in Zone_2"); return; }
            var anim = hermit.GetComponentInChildren<Animator>();
            if (anim && anim.runtimeAnimatorController)
            {
                anim.Rebind(); anim.Play(ForestHermit.IdleState, 0, 0.3f); anim.Update(0f); anim.Update(0.02f);
            }
            var b = new Bounds(hermit.transform.position + Vector3.up * 1.3f, new Vector3(1.5f, 2.6f, 1.5f));
            var cam = new GameObject("ShotCam").AddComponent<Camera>(); cam.fieldOfView = 35f;
            Vector3 fwd = hermit.transform.forward; fwd.y = 0; fwd.Normalize();
            foreach (var (yaw, name, far) in new[] { (0f, "front", 2.2f), (45f, "34", 2.2f), (-60f, "side", 2.2f), (25f, "wide", 5.5f) })
            {
                Vector3 d = Quaternion.Euler(0, yaw, 0) * fwd;
                cam.transform.position = b.center + d * Mathf.Max(2.5f, b.size.y * far) + Vector3.up * b.size.y * 0.45f;
                cam.transform.LookAt(b.center);
                var rt = new RenderTexture(800, 800, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(800, 800, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 800, 800), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(ShotDir, $"hermit_{tag}_{name}.png"), tex.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            }
            Debug.Log($"[HermitSwap] shots ({tag}) bounds {b.size}");
        }
    }
}
