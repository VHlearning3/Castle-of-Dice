using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Copies single takes of the Quaternius Universal Animation Library (CC0, Humanoid) into stand-alone .anim
    /// clips for heroes whose model does not face the way the library's own mannequin does.
    /// The library clips bake their root orientation into the pose, so on Sir Roland's mixamorig model they play
    /// turned 180 degrees; the copies carry a yaw offset instead of changing the shared library import.
    /// Batch only: -executeMethod CastleOfTheD20.Editor.HeroLibraryClips.BuildKnight
    /// Needs Assets/Characters/Animations/UAL/UAL*_Standard.fbx to be present (authoring source, not used at run time).
    /// </summary>
    public static class HeroLibraryClips
    {
        private const string Ual2 = "Assets/Characters/Animations/UAL/UAL2_Standard.fbx";
        private const string KnightFolder = "Assets/Characters/Player_knight_anims/Library";

        private struct Spec
        {
            public string source, take, output;
            public float yaw;
            public Spec(string source, string take, string output, float yaw) { this.source = source; this.take = take; this.output = output; this.yaw = yaw; }
        }

        public static void BuildKnight()
        {
            Build(new[]
            {
                new Spec(Ual2, "Idle_Rail_Call", KnightFolder + "/Roland_WarCry_Call.anim", 180f),
                new Spec(Ual2, "Sword_Block", KnightFolder + "/Roland_IronWill_Brace.anim", 180f),
                new Spec(Ual2, "Idle_Shield_Break", KnightFolder + "/Roland_TakeHit_Stagger.anim", 180f),
            });
        }

        /// <summary>
        /// Authoring step for Sylvaine: yaw-corrected Humanoid copies that the bake samples on a Humanoid import of her
        /// model. Her game rig is Generic, so these are sources only and are not shipped.
        /// </summary>
        public static void BuildSylvaineSources()
        {
            const string ual1 = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
            const string tmp = "Assets/_TmpReview";
            Build(new[]
            {
                new Spec(Ual2, "Sword_Dash", tmp + "/SylvaineSrc_Sword_Dash.anim", 180f),
                new Spec(Ual2, "OverhandThrow", tmp + "/SylvaineSrc_OverhandThrow.anim", 180f),
                new Spec(ual1, "Hit_Chest", tmp + "/SylvaineSrc_Hit_Chest.anim", 180f),
            });
        }

        private static void Build(Spec[] specs)
        {
            var log = new System.Text.StringBuilder();
            foreach (Spec s in specs)
            {
                AnimationClip src = null;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(s.source))
                    if (o is AnimationClip c && c.name == s.take) src = c;
                if (src == null) { log.AppendLine("MISSING " + s.source + " :: " + s.take); continue; }

                string folder = Path.GetDirectoryName(s.output).Replace('\\', '/');
                if (!AssetDatabase.IsValidFolder(folder))
                    AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));

                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(s.output);
                AnimationClip clip = existing != null ? existing : new AnimationClip();
                EditorUtility.CopySerialized(src, clip);
                clip.name = Path.GetFileNameWithoutExtension(s.output);
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.orientationOffsetY = s.yaw;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                if (existing == null) AssetDatabase.CreateAsset(clip, s.output);
                else EditorUtility.SetDirty(clip);

                log.AppendLine(s.output + " <- " + s.take + " | len=" + clip.length.ToString("F2") + " human=" + clip.isHumanMotion
                    + " yawOffset=" + settings.orientationOffsetY + " keepOriginalOrientation=" + settings.keepOriginalOrientation
                    + " loopBlendOrientation=" + settings.loopBlendOrientation + " guid=" + AssetDatabase.AssetPathToGUID(s.output));
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/hero_library_clips.txt", log.ToString());
        }
    }
}
