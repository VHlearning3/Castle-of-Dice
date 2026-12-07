using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Wren's own Attack and Victory clips. Both library clips (UAL1_Standard.fbx, shared with other heroes) stretch the
    /// left arm forward palm down, and the staff in her fist then lay sideways across the arm with the antlers pointing
    /// to the side. The copies turn the left forearm about its own axis (humanoid muscle "Left Forearm Twist In-Out")
    /// so the antler end stands up in front of her. Only her controller points at the copies; the library clips are
    /// untouched. Not a menu builder: batch <c>-executeMethod CastleOfTheD20.Editor.DruidStaffClips.Build</c>. Safe to rerun.
    /// Optional env DRUID_TWIST = offset in muscle units (1 = the muscle's full range to one side).
    /// </summary>
    public static class DruidStaffClips
    {
        public const string Controller = "Assets/Characters/Animators/Hero_Druid_Wren_Animator.controller";
        public const string Library = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
        public const string Dir = "Assets/Characters/Heroes/Druid_Wren/Clips";
        public const string Muscle = "Left Forearm Twist In-Out";
        public const float DefaultTwist = 1.0f;     // +1 = antlers up; -1 turned the staff upside down
        public const float Ramp = 0.15f;
        private static readonly string[] States = { "Attack", "Victory" };

        public static void Build()
        {
            float twist = DefaultTwist;
            string env = Environment.GetEnvironmentVariable("DRUID_TWIST");
            if (!string.IsNullOrEmpty(env)) twist = float.Parse(env, CultureInfo.InvariantCulture);

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (ctrl == null) throw new Exception("Missing controller: " + Controller);
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            var library = AssetDatabase.LoadAllAssetsAtPath(Library).OfType<AnimationClip>().ToArray();

            foreach (ChildAnimatorState cs in ctrl.layers[0].stateMachine.states)
            {
                AnimatorState st = cs.state;
                if (Array.IndexOf(States, st.name) < 0) continue;
                var cur = st.motion as AnimationClip;
                if (cur == null) throw new Exception(st.name + " has no clip.");
                string srcName = cur.name.StartsWith("Wren_") ? cur.name.Substring(5) : cur.name;
                AnimationClip src = library.FirstOrDefault(c => c.name == srcName);
                if (src == null) throw new Exception("Library clip not found: " + srcName);

                string path = Dir + "/Wren_" + srcName + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null)
                {
                    clip = new AnimationClip();
                    AssetDatabase.CreateAsset(clip, path);
                }
                EditorUtility.CopySerialized(src, clip);
                clip.name = "Wren_" + srcName;

                bool found = false;
                foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
                {
                    if (b.propertyName != Muscle) continue;
                    AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b);
                    // resampled at 30 fps with the offset eased in and out (first and last 15 % of the clip), so the
                    // clip still starts and ends in the library pose and blends with Idle without a wrist pop
                    int n = Mathf.Max(8, Mathf.CeilToInt(clip.length * 30f));
                    var keys = new Keyframe[n + 1];
                    for (int i = 0; i <= n; i++)
                    {
                        float u = (float)i / n;
                        // Attack is a held pose from its first frame to its last (arm already forward): no easing there
                        float e = st.name == "Attack" ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / Ramp)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / Ramp));
                        keys[i] = new Keyframe(u * clip.length, c.Evaluate(u * clip.length) + twist * e);
                    }
                    var nc = new AnimationCurve(keys);
                    for (int i = 0; i <= n; i++) nc.SmoothTangents(i, 0f);
                    AnimationUtility.SetEditorCurve(clip, b, nc);
                    found = true;
                }
                if (!found)
                {
                    var b = EditorCurveBinding.FloatCurve("", typeof(Animator), Muscle);
                    AnimationUtility.SetEditorCurve(clip, b, AnimationCurve.Constant(0f, clip.length, twist));
                }
                EditorUtility.SetDirty(clip);
                st.motion = clip;
                EditorUtility.SetDirty(st);
                Debug.Log($"[DruidStaffClips] {st.name}: {srcName} -> {path} twist {twist.ToString("0.00", CultureInfo.InvariantCulture)} (curve existed: {found})");
            }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }
    }
}
