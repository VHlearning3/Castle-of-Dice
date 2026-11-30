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
        public enum Grip { Blade, Staff }
        private const string Lib = "Assets/PREFABS/AssetLibrary/";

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
            public Grip Grip = Grip.Blade;      // same world-space T-pose grips as the UBC heroes (Maren's mace, Wren's staff)
            public float PropScale = 1f;
            public string Dir => Root + "/" + Name;
            public string Fbx => Dir + "/" + Name + ".fbx";
            public string Tex => Dir + "/" + Name + "_Atlas.png";
            public string Emit => Dir + "/" + Name + "_Emit.png";
            public string Mat => Dir + "/M_NPC_" + Name + ".mat";
            public string Ctrl => AnimatorsDir + "/NPC_" + Name + "_Animator.controller";
            public string Prefab => Dir + "/NPC_" + Name + ".prefab";
        }

        /// <summary>One line per NPC. Claude: kit + 13 characters. Gemini: its 16 characters.</summary>
        public static readonly List<Entry> Entries = new List<Entry>
        {
            new Entry { Name = "Cultist", Prop = Lib + "Daggers/Dagger_09_Kukri.prefab" },
            new Entry { Name = "HollowReaper", Prop = Lib + "Spears/Spear_02_CurvedBlade.prefab", Grip = Grip.Staff },
            new Entry { Name = "LanternAcolyte", Idle = new[] { "Idle_Lantern_Loop", "Idle_Loop" }, Prop = Lib + "Staves/Staff_03_HookedSapphire.prefab", Grip = Grip.Staff },
            new Entry { Name = "ForestHermit", Attack = new[] { "Melee_Hook", "Punch_Cross" }, Prop = Lib + "Staves/Staff_01_GnarledCrook.prefab", Grip = Grip.Staff },
            new Entry { Name = "MotherHollow", Prop = Lib + "Staves/Staff_02_ThornSpiral.prefab", Grip = Grip.Staff },
            new Entry { Name = "ShadowWitch", Look = Look.Shadow },
            new Entry { Name = "Pip", Look = Look.Ghost, GhostTint = new Color(0.66f, 0.95f, 0.70f, 0.5f) },
            new Entry { Name = "SirAldric", Look = Look.Ghost, GhostTint = new Color(0.62f, 0.80f, 1.00f, 0.5f), Prop = Lib + "Swords/Sword_01_Longsword.prefab" },
            new Entry { Name = "Gourdling", Prop = Lib + "Staves/Staff_03_HookedSapphire.prefab", Grip = Grip.Staff, PropScale = 0.8f },
            new Entry { Name = "PumpkinBrute", Attack = new[] { "Sword_Heavy_Combo", "Sword_Attack", "Melee_Hook" }, Prop = Lib + "Spears/Spear_09_DoubleSpike.prefab", Grip = Grip.Staff },
            new Entry { Name = "Casimir" },
            new Entry { Name = "Aldous", Idle = new[] { "Zombie_Idle_Loop", "Idle_Loop" }, Walk = new[] { "Zombie_Walk_Fwd_Loop", "Walk_Loop" },
                        Run = new[] { "Zombie_Walk_Fwd_Loop", "Walk_Loop" }, Attack = new[] { "Zombie_Scratch", "Punch_Cross" },
                        Prop = Lib + "Staves/Staff_08_GoldenCross.prefab", Grip = Grip.Staff },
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

        /// <summary>Review shots of every built NPC prefab (bind pose) in an unsaved scene. Needs graphics (no -nographics).
        /// -executeMethod CastleOfTheD20.Editor.NpcImportSetup.CaptureShots [-shots D:\Unity\_shots\...]</summary>
        public static void CaptureShots()
        {
            var a = Environment.GetCommandLineArgs(); int si = Array.IndexOf(a, "-shots");
            string dir = si >= 0 && si + 1 < a.Length ? a[si + 1] : @"D:\Unity\_shots\2026-11-30_npc\unity";
            Directory.CreateDirectory(dir);
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var key = new GameObject("Key").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.5f;
            key.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.6f;
            fill.transform.rotation = Quaternion.Euler(25f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f);
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.30f, 0.32f, 0.36f); cam.fieldOfView = 28f;
            // every NPC prefab under Root, also the ones Gemini's setup builds
            var built = Directory.GetFiles(Root, "NPC_*.prefab", SearchOption.AllDirectories).Select(p => p.Replace(Path.DirectorySeparatorChar, '/')).OrderBy(p => p)
                .Select(p => new Entry { Name = Path.GetFileNameWithoutExtension(p).Substring(4) }).Where(e => File.Exists(e.Prefab)).ToList();
            var insts = new List<GameObject>();
            for (int i = 0; i < built.Count; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(built[i].Prefab));
                go.transform.position = new Vector3(i * 1.6f, 0f, 0f); insts.Add(go);
            }
            void Shot(Vector3 look, float yaw, float dist, string file, int w, int h)
            {
                Quaternion r = Quaternion.Euler(8f, yaw, 0f);
                cam.transform.SetPositionAndRotation(look - r * Vector3.forward * dist, r);
                var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
                RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false);
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); File.WriteAllBytes(Path.Combine(dir, file), t.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(t);
            }
            for (int i = 0; i < built.Count; i++)
            {
                foreach (var o in insts) o.SetActive(o == insts[i]);
                Vector3 c = insts[i].transform.position + Vector3.up * 1.0f;
                Shot(c, 180f, 6.2f, built[i].Name + "_front.png", 520, 760);
                Shot(c, 135f, 6.2f, built[i].Name + "_34.png", 520, 760);
                Shot(insts[i].transform.position + Vector3.up * 1.68f, 180f, 1.6f, built[i].Name + "_face.png", 400, 400);
            }
            Debug.Log($"[NpcImportSetup] {built.Count} NPC review shots in {dir}");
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
            else if (File.Exists(e.Emit))
            {
                // Glowing details (carved pumpkin faces, eyes, lantern) painted into <Name>_Emit.png, black elsewhere
                Call("ConfigureTexture", e.Emit);
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(e.Emit));
                mat.SetColor("_EmissionColor", Color.white * 1.6f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", null);
                mat.SetColor("_EmissionColor", Color.black);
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
                model.transform.localEulerAngles = Vector3.zero;   // kit rigs face Blender -Y, which the FBX export already turns to Unity +Z
                var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                anim.avatar = avatar; anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (!string.IsNullOrEmpty(e.Prop))
                {
                    var propAsset = AssetDatabase.LoadAssetAtPath<GameObject>(e.Prop);
                    var bone = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "hand_r");
                    if (propAsset != null && bone != null)
                    {
                        var p = (GameObject)PrefabUtility.InstantiatePrefab(propAsset, bone);
                        p.name = Path.GetFileNameWithoutExtension(e.Prop);
                        if (e.Grip == Grip.Blade)
                        {   // Maren's mace grip, right hand
                            p.transform.position = bone.position + new Vector3(0.055f, -0.025f, 0f);
                            p.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.95f, 0.30f).normalized, new Vector3(0.55f, 0.30f, 0.78f).normalized);
                        }
                        else
                        {   // Wren's staff grip mirrored to the right hand
                            p.transform.position = bone.position + new Vector3(-0.055f, -0.045f, 0.025f);
                            p.transform.rotation = Quaternion.LookRotation(new Vector3(-0.30f, 0.82f, -0.48f).normalized, new Vector3(0.62f, 0.62f, -0.48f).normalized);
                        }
                        Vector3 bs = bone.lossyScale;
                        p.transform.localScale = new Vector3(e.PropScale / bs.x, e.PropScale / bs.y, e.PropScale / bs.z);
                    }
                    else Debug.LogWarning($"[NpcImportSetup] {e.Name}: prop or hand_r missing ({e.Prop})");
                }
                PrefabUtility.SaveAsPrefabAsset(root, e.Prefab);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
