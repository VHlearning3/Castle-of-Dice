using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Captures standardized BEFORE/AFTER multi-angle & posed comparison renders and exact mesh/rig/clip metrics
    /// for all 6 Part 5 target prefabs in D:\Unity\_shots\2026-11-30_part5\{before,after}\.
    /// Does not modify any saved scene.
    /// </summary>
    public static class Part5VisualCompare
    {
        private const string BaseShotsDir = @"D:\Unity\_shots\2026-11-30_part5";

        private sealed class TargetSpec
        {
            public string Key;
            public string PrefabPath;
            public string FbxPath;
            public string Pose1State;
            public string Pose2State;
            public string Pose3State;
            public string GrinBodyRendererName;
            public string GrinMatPath;
            public string GrinPoseName;
            public bool IsQuadruped;
        }

        private static readonly TargetSpec[] Targets =
        {
            new TargetSpec
            {
                Key = "MirrorTwin",
                PrefabPath = "Assets/Characters/MirrorTwin/MirrorTwin.prefab",
                FbxPath = "Assets/Characters/MirrorTwin/MirrorTwin.fbx",
                Pose1State = "Idle",
                Pose2State = "Attack",
                Pose3State = "Laugh",
                GrinBodyRendererName = "Twin_Body",
                GrinMatPath = "Assets/Characters/MirrorTwin/Materials/M_MirrorTwin_Grin.mat",
                GrinPoseName = "Laugh",
            },
            new TargetSpec
            {
                Key = "Elf_Waitress",
                PrefabPath = "Assets/PREFABS/NPCs/NPC_Elf_Waitress.prefab",
                FbxPath = "Assets/Characters/NPC_Elf_Waitress/Elf_Waitress.fbx",
                Pose1State = "Idle",
                Pose2State = "Serve",
            },
            new TargetSpec
            {
                Key = "BlondeElf",
                PrefabPath = "Assets/Characters/BlondeElf/BlondeElf.prefab",
                FbxPath = "Assets/Characters/BlondeElf/BlondeElf.fbx",
                Pose1State = "Idle",
                Pose2State = "Smug",
                Pose3State = "Attack",
                GrinBodyRendererName = "BlondeElf_Body",
                GrinMatPath = "Assets/Characters/Materials/M_BlondeElf_Grin.mat",
                GrinPoseName = "Smug",
            },
            new TargetSpec
            {
                Key = "Golem_Stage1",
                PrefabPath = "Assets/PREFABS/Characters/Visual_Boss_Golem_Stage1.prefab",
                FbxPath = "Assets/Characters/3_Boss_1st stage_stone+golem+3d+model(1)/tripo_convert_013987b6-8a6c-453f-b599-cc964fbc38ee.fbx",
                Pose1State = "Idle",
                Pose2State = "Attack",
            },
            new TargetSpec
            {
                Key = "Golem_Stage2",
                PrefabPath = "Assets/PREFABS/Characters/Visual_Boss_Golem_Stage2.prefab",
                FbxPath = "Assets/Characters/3_Boss+2nd+stage+stone+golem+3d+model_Clone1/tripo_convert_88af72af-f931-4552-992d-56645f758afc.fbx",
                Pose1State = "Idle",
                Pose2State = "Attack",
                Pose3State = "Die",
            },
            new TargetSpec
            {
                Key = "Enemy_Rat",
                PrefabPath = "Assets/PREFABS/Characters/Visual_Enemy_Rat.prefab",
                FbxPath = "Assets/Characters/low-poly+rat+3d+model(1)/tripo_convert_7efcb97a-f610-452a-92cc-f77e43bb2a34.fbx",
                Pose1State = "Walk",
                Pose2State = "Attack",
                IsQuadruped = true,
            },
        };

        [MenuItem("CastleOfDice/Part5/Capture BEFORE Baseline")]
        public static void CaptureBefore() => RunCapture("before", "before_metrics.json");

        [MenuItem("CastleOfDice/Part5/Capture AFTER Retopo")]
        public static void CaptureAfter() => RunCapture("after", "after_metrics.json");

        private static void RunCapture(string subFolder, string metricsFileName)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            string outDir = Path.Combine(BaseShotsDir, subFolder);
            Directory.CreateDirectory(outDir);

            var lightKeyGo = new GameObject("P5KeyLight");
            var lKey = lightKeyGo.AddComponent<Light>();
            lKey.type = LightType.Directional;
            lKey.intensity = 1.65f;
            lKey.color = new Color(1f, 0.97f, 0.92f);
            lightKeyGo.transform.rotation = Quaternion.Euler(42f, 155f, 0f);

            var lightFillGo = new GameObject("P5FillLight");
            var lFill = lightFillGo.AddComponent<Light>();
            lFill.type = LightType.Directional;
            lFill.intensity = 0.75f;
            lFill.color = new Color(0.85f, 0.90f, 1f);
            lightFillGo.transform.rotation = Quaternion.Euler(30f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.52f);

            var camGo = new GameObject("P5Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.66f, 0.70f, 0.76f, 1f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;

            var report = new MetricsReport { stage = subFolder, timestamp = DateTime.Now.ToString("o") };

            try
            {
                foreach (var spec in Targets)
                {
                    var m = ProcessTarget(spec, cam, outDir);
                    report.models.Add(m);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(lightKeyGo);
                UnityEngine.Object.DestroyImmediate(lightFillGo);
            }

            string jsonPath = Path.Combine(BaseShotsDir, metricsFileName);
            File.WriteAllText(jsonPath, JsonUtility.ToJson(report, true));
            Debug.Log($"[Part5VisualCompare] Wrote {subFolder} shots to {outDir} and metrics to {jsonPath}");
        }

        private static ModelMetrics ProcessTarget(TargetSpec spec, Camera cam, string outDir)
        {
            var mm = new ModelMetrics
            {
                key = spec.Key,
                prefabPath = spec.PrefabPath,
                fbxPath = spec.FbxPath,
            };

            string fullFbx = Path.GetFullPath(spec.FbxPath);
            if (File.Exists(fullFbx))
                mm.fbxBytes = new FileInfo(fullFbx).Length;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
            if (prefab == null)
                throw new Exception("Missing prefab: " + spec.PrefabPath);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            try
            {
                var anim = inst.GetComponentInChildren<Animator>();
                mm.hasAnimator = anim != null;
                mm.avatarValid = anim != null && anim.avatar != null && anim.avatar.isValid;
                mm.avatarHuman = anim != null && anim.avatar != null && anim.avatar.isHuman;

                var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var mfs = inst.GetComponentsInChildren<MeshFilter>(true);

                foreach (var smr in smrs)
                {
                    smr.updateWhenOffscreen = true;
                    smr.forceMatrixRecalculationPerRender = true;
                    if (smr.sharedMesh == null) continue;
                    int t = smr.sharedMesh.triangles.Length / 3;
                    int v = smr.sharedMesh.vertexCount;
                    mm.totalTris += t;
                    mm.totalVerts += v;
                    mm.renderers.Add(new RendererMetrics
                    {
                        name = smr.name,
                        kind = "SkinnedMeshRenderer",
                        tris = t,
                        verts = v,
                        bones = smr.bones != null ? smr.bones.Length : 0,
                        materials = smr.sharedMaterials.Select(x => x ? x.name : "null").ToList(),
                    });
                }

                foreach (var mf in mfs)
                {
                    if (mf.sharedMesh == null) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    int t = mf.sharedMesh.triangles.Length / 3;
                    int v = mf.sharedMesh.vertexCount;
                    mm.totalTris += t;
                    mm.totalVerts += v;
                    mm.renderers.Add(new RendererMetrics
                    {
                        name = mf.name,
                        kind = "MeshRenderer",
                        tris = t,
                        verts = v,
                        bones = 0,
                        materials = mr != null ? mr.sharedMaterials.Select(x => x ? x.name : "null").ToList() : new List<string>(),
                    });
                }

                var states = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
                var ctrl = anim != null ? anim.runtimeAnimatorController as AnimatorController : null;
                if (ctrl != null)
                {
                    foreach (var st in ctrl.layers[0].stateMachine.states)
                    {
                        if (st.state.motion is AnimationClip clip)
                        {
                            states[st.state.name] = clip;
                            mm.clips.Add($"{st.state.name}:{clip.name}({clip.length:F2}s)");
                        }
                    }
                }

                AnimationMode.StartAnimationMode();
                try
                {
                    // Sample primary idle/walk pose for bounds + standard views
                    if (states.TryGetValue(spec.Pose1State, out var baseClip) && baseClip != null)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, baseClip, Mathf.Min(0.15f, baseClip.length * 0.25f));
                        AnimationMode.EndSampling();
                    }

                    Bounds b = ComputeWorldBounds(inst);
                    mm.height = b.size.y;
                    mm.boundsCenter = b.center;
                    mm.boundsSize = b.size;

                    float maxExtent = Mathf.Max(b.size.y, Mathf.Max(b.size.x, b.size.z));
                    float halfFovRad = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
                    float dist = (maxExtent * 0.5f / Mathf.Tan(halfFovRad)) * 1.45f;
                    dist = Mathf.Max(dist, 1.2f);

                    RenderView(cam, b.center, 180f, 8f, dist, Path.Combine(outDir, $"{spec.Key}_front.png"), 800, 960);
                    RenderView(cam, b.center, 145f, 10f, dist, Path.Combine(outDir, $"{spec.Key}_3q.png"), 800, 960);
                    RenderView(cam, b.center, 0f, 8f, dist, Path.Combine(outDir, $"{spec.Key}_back.png"), 800, 960);

                    // Head / snout close-up
                    Vector3 headTarget = spec.IsQuadruped
                        ? new Vector3(b.center.x, b.center.y + b.size.y * 0.12f, b.max.z - b.size.z * 0.22f)
                        : new Vector3(b.center.x, b.min.y + b.size.y * 0.84f, b.center.z);
                    float headDist = Mathf.Max(b.size.y * 0.65f, 0.75f);
                    RenderView(cam, headTarget, 162f, 6f, headDist, Path.Combine(outDir, $"{spec.Key}_head.png"), 800, 800);

                    // Pose shots (2 or 3)
                    SampleAndShot(spec, anim, ctrl, states, spec.Pose1State, 0.25f, cam, b.center, 155f, dist, Path.Combine(outDir, $"{spec.Key}_pose1_{spec.Pose1State}.png"));
                    SampleAndShot(spec, anim, ctrl, states, spec.Pose2State, 0.50f, cam, b.center, spec.IsQuadruped ? 135f : 155f, dist, Path.Combine(outDir, $"{spec.Key}_pose2_{spec.Pose2State}.png"));
                    if (!string.IsNullOrEmpty(spec.Pose3State))
                        SampleAndShot(spec, anim, ctrl, states, spec.Pose3State, 0.55f, cam, b.center, 160f, dist, Path.Combine(outDir, $"{spec.Key}_pose3_{spec.Pose3State}.png"));
                }
                finally
                {
                    AnimationMode.StopAnimationMode();
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
            }

            return mm;
        }

        private static void SampleAndShot(
            TargetSpec spec,
            Animator anim,
            AnimatorController ctrl,
            Dictionary<string, AnimationClip> states,
            string stateName,
            float frac,
            Camera cam,
            Vector3 lookAt,
            float yawDeg,
            float dist,
            string outPath)
        {
            if (anim == null || !states.TryGetValue(stateName, out var clip) || clip == null)
                return;

            Renderer swapTarget = null;
            Material savedMat = null;
            if (!string.IsNullOrEmpty(spec.GrinPoseName) && string.Equals(stateName, spec.GrinPoseName, StringComparison.OrdinalIgnoreCase))
            {
                var grinMat = AssetDatabase.LoadAssetAtPath<Material>(spec.GrinMatPath);
                swapTarget = anim.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == spec.GrinBodyRendererName);
                if (grinMat != null && swapTarget != null)
                {
                    savedMat = swapTarget.sharedMaterial;
                    swapTarget.sharedMaterial = grinMat;
                }
            }

            try
            {
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(anim.gameObject, clip, clip.length * frac);
                AnimationMode.EndSampling();
                Bounds b = ComputeWorldBounds(anim.gameObject);
                Vector3 target = string.Equals(stateName, spec.GrinPoseName, StringComparison.OrdinalIgnoreCase)
                    ? new Vector3(b.center.x, b.min.y + b.size.y * 0.84f, b.center.z)
                    : b.center;
                float useDist = string.Equals(stateName, spec.GrinPoseName, StringComparison.OrdinalIgnoreCase)
                    ? Mathf.Max(b.size.y * 0.65f, 0.85f)
                    : dist;
                RenderView(cam, target, yawDeg, 8f, useDist, outPath, 800, 960);
            }
            finally
            {
                if (swapTarget != null && savedMat != null)
                    swapTarget.sharedMaterial = savedMat;
            }
        }

        private static Bounds ComputeWorldBounds(GameObject root)
        {
            Bounds b = default;
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!any) b = new Bounds(Vector3.up, Vector3.one * 2f);
            return b;
        }

        private static void RenderView(Camera cam, Vector3 lookAt, float yawDeg, float pitchDeg, float dist, string outPath, int w, int h)
        {
            Quaternion rot = Quaternion.Euler(pitchDeg, yawDeg, 0f);
            cam.transform.SetPositionAndRotation(lookAt - rot * Vector3.forward * dist, rot);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        [Serializable]
        private class MetricsReport
        {
            public string stage;
            public string timestamp;
            public List<ModelMetrics> models = new List<ModelMetrics>();
        }

        [Serializable]
        private class ModelMetrics
        {
            public string key;
            public string prefabPath;
            public string fbxPath;
            public long fbxBytes;
            public int totalTris;
            public int totalVerts;
            public float height;
            public Vector3 boundsCenter;
            public Vector3 boundsSize;
            public bool hasAnimator;
            public bool avatarValid;
            public bool avatarHuman;
            public List<string> clips = new List<string>();
            public List<RendererMetrics> renderers = new List<RendererMetrics>();
        }

        [Serializable]
        private class RendererMetrics
        {
            public string name;
            public string kind;
            public int tris;
            public int verts;
            public int bones;
            public List<string> materials = new List<string>();
        }
    }
}
