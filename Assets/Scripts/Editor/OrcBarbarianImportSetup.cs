using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Orc Barbarian (new model 2026-12-06, built in Blender on the UBC Superhero_Male skeleton): Humanoid avatar,
    /// URP Lit material with the baked albedo + normal map, a controller of UAL library clips and the display prefab
    /// <c>Visual_Orc_Barbarian</c> with the axe in the right hand. Not a menu builder and not placed in any scene:
    /// batch <c>-executeMethod CastleOfTheD20.Editor.OrcBarbarianImportSetup.Setup</c>. Safe to rerun (asset GUIDs stay).
    /// Source: D:\Claude blender work\Standard templates 3d\claude ork model (scripts/p9_unity_export.py).
    /// </summary>
    public static class OrcBarbarianImportSetup
    {
        public const string Dir = "Assets/Characters/Orc_Barbarian";
        public const string Fbx = Dir + "/Orc_Barbarian.fbx";
        public const string Tex = Dir + "/Orc_Barbarian_Albedo_2k.png";
        public const string Nrm = Dir + "/Orc_Barbarian_Normal_2k.png";
        public const string Mat = Dir + "/M_Orc_Barbarian.mat";
        public const string AxeFbx = Dir + "/Orc_Axe.fbx";
        public const string AxePrefab = Dir + "/Orc_Axe.prefab";
        public const string SpearFbx = Dir + "/Orc_Spear.fbx";
        public const string SpearPrefab = Dir + "/Orc_Spear.prefab";
        public const string Ctrl = "Assets/Characters/Animators/Enemy_Orc_Barbarian_Animator.controller";
        public const string Prefab = "Assets/PREFABS/Characters/Visual_Orc_Barbarian.prefab";
        private const string Ual1 = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
        private const string Ual2 = "Assets/Characters/Animations/UAL/UAL2_Standard.fbx";

        /// <summary>The model is 1.83 m; heroes stand about 3.2 units tall in the game, the orc a little taller.</summary>
        public const float ModelScale = 1.85f;

        /// <summary>State name -> UAL clip candidates (first one found wins). Reviewed on the animation bench.</summary>
        public static readonly (string state, string[] clips)[] StateClips =
        {
            ("Idle", new[] { "Idle_Loop" }),
            ("Walk", new[] { "Walk_Loop" }),
            ("Run", new[] { "Jog_Fwd_Loop" }),
            ("Attack", new[] { "Sword_Heavy_Combo", "Sword_Attack" }),
            ("CastSpell", new[] { "Idle_Rail_Call" }),      // roar / war cry
            ("TakeHit", new[] { "Idle_Shield_Break", "Hit_Chest" }),
            ("Die", new[] { "Death01" }),
            ("Victory", new[] { "Yes", "Interact" }),
            ("DrinkPotion", new[] { "Consume" }),
        };

        private static object Call(string name, params object[] args)
        {
            var m = typeof(HeroImportSetup).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
            if (m == null) throw new MissingMethodException("HeroImportSetup." + name);
            return m.Invoke(null, args);
        }

        public static void Setup()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            Call("ConfigureTexture", Tex);
            ConfigureNormal(Nrm, 2048);
            var mat = MakeMaterial(Mat, "M_Orc_Barbarian", Tex, Nrm);
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Orc_Barbarian", mat);

            foreach (var (fbx, prefab, name) in new[] { (AxeFbx, AxePrefab, "Orc_Axe"), (SpearFbx, SpearPrefab, "Orc_Spear") })
            {
                string albedo = Dir + "/" + name + "_Albedo.png", normal = Dir + "/" + name + "_Normal.png";
                Call("ConfigureTexture", albedo);
                ConfigureNormal(normal, 512);
                var pm = MakeMaterial(Dir + "/M_" + name + ".mat", "M_" + name, albedo, normal);
                Call("ConfigurePropPrefab", fbx, "M_" + name, pm, prefab, name);
            }
            AssetDatabase.SaveAssets();

            var ctrl = EnsureController();
            BuildPrefab(avatar, ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[OrcBarbarianImportSetup] Visual_Orc_Barbarian ready.");
        }

        private static void ConfigureNormal(string path, int size)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new Exception("Missing texture: " + path);
            ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = size;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        private static Material MakeMaterial(string matPath, string matName, string albedo, string normal)
        {
            var mat = (Material)Call("CreateOrUpdateHeroMaterial", matPath, matName, albedo);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
            if (n == null) throw new Exception("Failed to load normal map: " + normal);
            mat.SetTexture("_BumpMap", n);
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Creates the controller once (HeroImportSetup's hero layout: Idle/Walk/Run + six triggers);
        /// afterwards only swaps the clips of its states, so the asset and everything pointing at it stay.</summary>
        private static AnimatorController EnsureController()
        {
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            Call("CollectClips", Ual1, clips);
            Call("CollectClips", Ual2, clips);
            AnimationClip F(string state)
            {
                foreach (var (s, names) in StateClips)
                {
                    if (s != state) continue;
                    foreach (string n in names)
                        if (clips.TryGetValue(n, out var c)) return c;
                }
                throw new Exception("No clip for state " + state);
            }

            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Ctrl);
            if (ctrl == null)
            {
                ctrl = (AnimatorController)Call("BuildHeroController", Ctrl,
                    F("Idle"), F("Walk"), F("Run"), F("Attack"), F("CastSpell"), F("TakeHit"), F("Die"), F("Victory"), F("DrinkPotion"));
            }
            else
            {
                foreach (var cs in ctrl.layers[0].stateMachine.states)
                    cs.state.motion = F(cs.state.name);
                EditorUtility.SetDirty(ctrl);
            }
            return ctrl;
        }

        private static void BuildPrefab(Avatar avatar, AnimatorController ctrl)
        {
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            if (fbxAsset == null) throw new Exception("Missing " + Fbx);
            var root = new GameObject("Visual_Orc_Barbarian");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
                model.name = "Model";
                model.transform.localEulerAngles = new Vector3(0f, 180f, 0f);   // the FBX faces -Z, the game +Z
                model.transform.localScale = Vector3.one * ModelScale;
                var anim = model.GetComponent<Animator>();
                if (anim == null) anim = model.AddComponent<Animator>();
                anim.avatar = avatar;
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    smr.updateWhenOffscreen = true;   // the braids and the mantle swing outside the bind-pose bounds

                MountAxe(root.transform, model.transform);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // Hand mount, tuned on the bench (see OrcBarbarianBenchTests): where the shaft sits in the fist.
        public const float GripAlong = 0.80f;   // share of wrist -> middle knuckle
        public const float GripPalm = 0.030f;   // metres (model space) from the bone line into the palm
        public const float AxeTilt = 20f;       // degrees the head leans toward the knuckles (keeps the blade off his face in the jog)

        private static void MountAxe(Transform root, Transform model)
        {
            Transform Find(string n) => model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n)
                                        ?? throw new Exception(n + " not found");
            Transform hand = Find("hand_r"), knuckle = Find("middle_01_r");
            var axeAsset = AssetDatabase.LoadAssetAtPath<GameObject>(AxePrefab);
            var axe = (GameObject)PrefabUtility.InstantiatePrefab(axeAsset, hand);
            axe.name = "Orc_Axe";

            // Hammer grip from the hand's own anatomy: the shaft runs from the little-finger side of the fist to the index
            // side, the blade faces the way the knuckles do. (Not from "the way he faces": the FBX bind pose faces the
            // opposite way to the UAL clips, which is why every UBC model sits at yaw 180 in its prefab.)
            Vector3 along = (knuckle.position - hand.position).normalized;
            Vector3 headDir = Vector3.ProjectOnPlane(Find("index_01_r").position - Find("pinky_01_r").position, along).normalized;
            Vector3 palm = Vector3.Cross(along, headDir).normalized;
            if (palm.y > 0f) palm = -palm;
            float tilt = AxeTilt * Mathf.Deg2Rad;
            headDir = (headDir * Mathf.Cos(tilt) + along * Mathf.Sin(tilt)).normalized;

            // Shaft and blade directions of the prop from its mesh bounds (grip at the origin, head at the far end).
            var mf = axe.GetComponentInChildren<MeshFilter>();
            Bounds b = mf.sharedMesh.bounds;
            Vector3 size = b.size;
            int shaftAxis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int bladeAxis = -1;
            for (int i = 0; i < 3; i++)
                if (i != shaftAxis && (bladeAxis < 0 || size[i] > size[bladeAxis])) bladeAxis = i;
            Vector3 shaftLocal = Vector3.zero, bladeLocal = Vector3.zero;
            shaftLocal[shaftAxis] = Mathf.Sign(b.center[shaftAxis]);
            bladeLocal[bladeAxis] = Mathf.Sign(b.center[bladeAxis]);
            Vector3 bs = hand.lossyScale;
            axe.transform.localScale = new Vector3(ModelScale / bs.x, ModelScale / bs.y, ModelScale / bs.z);
            // Measured in the world (TransformDirection also follows any mirrored axis of the import), then turned onto the hand.
            Vector3 shaftNow = mf.transform.TransformDirection(shaftLocal).normalized, bladeNow = mf.transform.TransformDirection(bladeLocal).normalized;
            Quaternion turn = Quaternion.LookRotation(headDir, along) * Quaternion.Inverse(Quaternion.LookRotation(shaftNow, bladeNow));
            axe.transform.rotation = turn * axe.transform.rotation;
            float d = (knuckle.position - hand.position).magnitude;
            axe.transform.position = hand.position + along * (d * GripAlong) + palm * (GripPalm * ModelScale);

            Transform idx = Find("index_01_r"), pinky = Find("pinky_01_r");
            Vector3 shaftWorld = (mf.transform.TransformPoint(b.center) - axe.transform.position).normalized;
            float hammer = Vector3.Dot(shaftWorld, (idx.position - pinky.position).normalized);
            Debug.Log($"[OrcBarbarianImportSetup] axe: shaft {shaftWorld} headDir {headDir} along {along} palm {palm} " +
                      $"knuckleLine {(idx.position - pinky.position).normalized} hammerGrip {hammer:0.00} meshRot {mf.transform.localEulerAngles} boundsC {b.center} size {b.size}");
            if (hammer < 0.6f) throw new Exception("Axe is not in a hammer grip (shaft . knuckle line = " + hammer + ")");
        }
    }
}

