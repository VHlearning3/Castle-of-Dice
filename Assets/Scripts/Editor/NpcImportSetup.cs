using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Imports the UBC-based NPC and enemy models (Blender kit: Blender_Scenes/BaseCharacters/NPC_UBC).
    /// Each NPC lives in Assets/Characters/NPC_UBC/&lt;Name&gt;/ as &lt;Name&gt;.fbx + &lt;Name&gt;_Atlas.png (1K) and gets
    /// a Humanoid avatar, a material (opaque, ghost or shadow), a UAL animator with the same parameters as the
    /// heroes and enemies (IsMoving, IsWalking, Attack, CastSpell, TakeHit, Die, Victory) and a visual prefab
    /// NPC_&lt;Name&gt;.prefab. Swapping a model into an existing Visual_* prefab is done per character.
    /// Batch: -executeMethod CastleOfTheD20.Editor.NpcImportSetup.SetupAll (only entries whose FBX exists).
    /// Shared by Claude and Gemini: add a line to Entries for each new NPC.
    /// </summary>
    public static class NpcImportSetup
    {
        public const string Root = "Assets/Characters/NPC_UBC";
        public const string AnimatorsDir = "Assets/Characters/Animators/NPC_UBC";
        private const string Ual1 = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
        private const string Ual2 = "Assets/Characters/Animations/UAL/UAL2_Standard.fbx";

        public enum Look { Opaque, Ghost, Shadow }

        public class Entry
        {
            public string Name;                 // folder + file stem, e.g. "Cultist"
            public Look Look = Look.Opaque;
            public Color GhostTint = new Color(0.62f, 0.88f, 0.86f, 0.5f);
            public string[] Idle = { "Idle_Loop" };
            public string[] Walk = { "Walk_Loop" };
            public string[] Run = { "Jog_Fwd_Loop", "Walk_Loop" };
            public string[] Attack = { "Sword_Attack", "Melee_Hook", "Punch_Cross" };
            public string[] Cast = { "Spell_Simple_Shoot", "Spell_Simple_Idle_Loop" };
            public string[] Hit = { "Hit_Chest", "Hit_Head" };
            public string[] Die = { "Death01" };
            public string[] Victory = { "Idle_Talking_Loop", "Interact" };
            public string Prop;                 // AssetLibrary prefab path, optional
            public string PropBone = "hand_r";
            public Vector3 PropLocalPos;
            public Vector3 PropLocalEuler;
            public float PropScale = 1f;
            public string Dir => Root + "/" + Name;
            public string Fbx => Dir + "/" + Name + ".fbx";
            public string Tex => Dir + "/" + Name + "_Atlas.png";
            public string Mat => Dir + "/M_NPC_" + Name + ".mat";
            public string Ctrl => AnimatorsDir + "/NPC_" + Name + "_Animator.controller";
            public string Prefab => Dir + "/NPC_" + Name + ".prefab";
        }

        /// <summary>One line per NPC. Claude: kit + 13 characters. Gemini: its 16 characters.</summary>
        public static readonly List<Entry> Entries = new List<Entry>
        {
            new Entry { Name = "Cultist", Prop = "Assets/PREFABS/AssetLibrary/Daggers/Dagger_09_Kukri.prefab" },
            new Entry { Name = "HollowReaper" },
            new Entry { Name = "LanternAcolyte", Idle = new[] { "Idle_Lantern_Loop", "Idle_Loop" } },
            new Entry { Name = "ForestHermit", Attack = new[] { "Melee_Hook", "Punch_Cross" } },
            new Entry { Name = "MotherHollow" },
            new Entry { Name = "ShadowWitch", Look = Look.Shadow },
            new Entry { Name = "Pip", Look = Look.Ghost, GhostTint = new Color(0.66f, 0.95f, 0.70f, 0.5f) },
            new Entry { Name = "SirAldric", Look = Look.Ghost, GhostTint = new Color(0.62f, 0.80f, 1.00f, 0.5f) },
            new Entry { Name = "Gourdling" },
            new Entry { Name = "PumpkinBrute", Attack = new[] { "Sword_Heavy_Combo", "Sword_Attack", "Melee_Hook" } },
            new Entry { Name = "Casimir" },
            new Entry { Name = "Aldous", Idle = new[] { "Zombie_Idle_Loop", "Idle_Loop" }, Walk = new[] { "Zombie_Walk_Fwd_Loop", "Walk_Loop" },
                        Run = new[] { "Zombie_Walk_Fwd_Loop", "Walk_Loop" }, Attack = new[] { "Zombie_Scratch", "Punch_Cross" } },
        };

        private static object Call(string name, params object[] args)
        {
            var m = typeof(HeroImportSetup).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
            if (m == null) throw new MissingMethodException("HeroImportSetup." + name);
            return m.Invoke(null, args);
        }

        public static void SetupAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            int done = 0;
            foreach (var e in Entries)
            {
                if (!File.Exists(e.Fbx)) continue;
                Setup(e); done++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[NpcImportSetup] {done} NPC(s) set up.");
        }

        public static void SetupOne(string name)
        {
            var e = Entries.FirstOrDefault(x => x.Name == name) ?? throw new ArgumentException("No NPC entry " + name);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Setup(e); AssetDatabase.SaveAssets();
        }

        /// <summary>Batch helper: -executeMethod ...SetupFromArgs -npc Cultist</summary>
        public static void SetupFromArgs()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-npc");
            if (i < 0 || i + 1 >= a.Length) throw new ArgumentException("-npc <Name> missing");
            SetupOne(a[i + 1]);
        }

        private static void Setup(Entry e)
        {
            if (!AssetDatabase.IsValidFolder(AnimatorsDir))
                AssetDatabase.CreateFolder("Assets/Characters/Animators", "NPC_UBC");
            Call("ConfigureTexture", e.Tex);
            Material mat = CreateMaterial(e);
            var avatar = (Avatar)Call("ConfigureHeroModel", e.Fbx, "M_NPC_" + e.Name, mat);
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            Call("CollectClips", Ual1, clips);
            Call("CollectClips", Ual2, clips);
            AnimationClip F(string[] n) => (AnimationClip)Call("FindClip", clips, n);
            var ctrl = (AnimatorController)Call("BuildHeroController", e.Ctrl,
                F(e.Idle), F(e.Walk), F(e.Run), F(e.Attack), F(e.Cast), F(e.Hit), F(e.Die), F(e.Victory), F(e.Victory));
            BuildPrefab(e, avatar, ctrl);
            Debug.Log($"[NpcImportSetup] {e.Name}: {e.Prefab}");
        }

        private static Material CreateMaterial(Entry e)
        {
            var mat = (Material)Call("CreateOrUpdateHeroMaterial", e.Mat, "M_NPC_" + e.Name, e.Tex);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(e.Tex);
            if (e.Look == Look.Ghost)
            {
                // URP Lit transparent, like the old M_Ghost_Body: tinted atlas + soft self glow
                mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetColor("_BaseColor", e.GhostTint);
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", new Color(e.GhostTint.r, e.GhostTint.g, e.GhostTint.b) * 0.55f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else if (e.Look == Look.Shadow)
            {
                // Opaque near-black body; the atlas carries the violet rim and eyes, emission makes them glow
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", new Color(1.1f, 0.6f, 1.6f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildPrefab(Entry e, Avatar avatar, AnimatorController ctrl)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(e.Fbx);
            var root = new GameObject("NPC_" + e.Name);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
                model.name = e.Name;
                model.transform.localEulerAngles = new Vector3(0f, 180f, 0f);   // Blender -Y forward -> Unity +Z
                var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                anim.avatar = avatar; anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (!string.IsNullOrEmpty(e.Prop))
                {
                    var propAsset = AssetDatabase.LoadAssetAtPath<GameObject>(e.Prop);
                    var bone = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == e.PropBone);
                    if (propAsset != null && bone != null)
                    {
                        var p = (GameObject)PrefabUtility.InstantiatePrefab(propAsset, bone);
                        p.name = Path.GetFileNameWithoutExtension(e.Prop);
                        p.transform.localPosition = e.PropLocalPos;
                        p.transform.localEulerAngles = e.PropLocalEuler;
                        Vector3 bs = bone.lossyScale;
                        p.transform.localScale = new Vector3(e.PropScale / bs.x, e.PropScale / bs.y, e.PropScale / bs.z);
                    }
                    else Debug.LogWarning($"[NpcImportSetup] {e.Name}: prop or bone missing ({e.Prop}, {e.PropBone})");
                }
                PrefabUtility.SaveAsPrefabAsset(root, e.Prefab);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
