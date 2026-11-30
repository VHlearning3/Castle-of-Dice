using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Review shots for the Bram / Kestrel model fixes (2026-11-30): Idle pose from the game camera's angles
    /// (front, high back). Writes D:\Unity\_shots\2026-11-30_herofix\unity_&lt;hero&gt;_&lt;tag&gt;_&lt;view&gt;.png.
    /// Batch: -executeMethod CastleOfTheD20.Editor.HeroModelFixShots.Capture -shotTag before|after
    /// </summary>
    public static class HeroModelFixShots
    {
        private const string Dir = @"D:\Unity\_shots\2026-11-30_herofix";

        public static void Capture()
        {
            string tag = "after";
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-shotTag");
            if (i >= 0 && i + 1 < args.Length) tag = args[i + 1];
            Directory.CreateDirectory(Dir);

            var key = new GameObject("FixKey").AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.5f; key.color = new Color(1f, 0.97f, 0.92f);
            key.transform.rotation = Quaternion.Euler(45f, 150f, 0f);
            var fill = new GameObject("FixFill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.6f;
            fill.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.52f);
            var cam = new GameObject("FixCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.30f, 0.62f, 0.25f, 1f);   // grass green, so see-through holes show
            cam.fieldOfView = 30f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 50f;
            try
            {
                Shoot(cam, tag, "Bram", "Assets/PREFABS/Players/Hero_Pirate_Bram.prefab", "Assets/Characters/Animators/Hero_Pirate_Bram_Animator.controller");
                Shoot(cam, tag, "Kestrel", "Assets/PREFABS/Players/Hero_Ranger_Kestrel.prefab", "Assets/Characters/Animators/Hero_Ranger_Kestrel_Animator.controller");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
                UnityEngine.Object.DestroyImmediate(key.gameObject);
                UnityEngine.Object.DestroyImmediate(fill.gameObject);
            }
            Debug.Log("[HeroModelFixShots] done " + tag);
        }

        private static void Shoot(Camera cam, string tag, string label, string prefabPath, string ctrlPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (prefab == null || ctrl == null) throw new Exception("Missing prefab/controller for " + label);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try
            {
                var anim = inst.GetComponentInChildren<Animator>();
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
                var idle = ctrl.layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle")?.motion as AnimationClip;
                AnimationMode.StartAnimationMode();
                try
                {
                    foreach (float t in new[] { 0.1f, 0.5f })
                    {
                        if (idle != null)
                        {
                            AnimationMode.BeginSampling();
                            AnimationMode.SampleAnimationClip(anim.gameObject, idle, idle.length * t);
                            AnimationMode.EndSampling();
                        }
                        string p = $"{label}_{tag}_t{(int)(t * 100)}";
                        var head = new Vector3(0f, 1.45f, 0f);
                        Render(cam, head, 180f, 8f, 2.2f, $"unity_{p}_front.png");
                        Render(cam, head, 160f, 15f, 2.2f, $"unity_{p}_frontL.png");
                        Render(cam, head, 200f, 15f, 2.2f, $"unity_{p}_frontR.png");
                        Render(cam, head, 0f, 35f, 2.4f, $"unity_{p}_backhigh.png");
                        Render(cam, head, 25f, 35f, 2.4f, $"unity_{p}_backL.png");
                        Render(cam, head, -25f, 35f, 2.4f, $"unity_{p}_backR.png");
                    }
                }
                finally { AnimationMode.StopAnimationMode(); }
            }
            finally { UnityEngine.Object.DestroyImmediate(inst); }
        }

        private static void Render(Camera cam, Vector3 lookAt, float yaw, float pitch, float dist, string file)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.SetPositionAndRotation(lookAt - rot * Vector3.forward * dist, rot);
            var rt = new RenderTexture(700, 700, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(700, 700, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 700, 700), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(Dir, file), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
