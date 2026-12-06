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
    /// Sets up Captain Bram "Powderbeard" Vance (pirate hero): Humanoid avatar, URP material, UAL animator
    /// and the player-ready prefab with his blunderbuss in the right hand. Reuses HeroImportSetup's helpers
    /// (same conventions as the other UBC heroes) without editing that file.
    /// </summary>
    public static class PirateImportSetup
    {
        public const string Dir = "Assets/Characters/Heroes/Pirate_Bram";
        public const string Fbx = Dir + "/Pirate_Bram.fbx";
        public const string Tex = Dir + "/Bram_Atlas_2k.png";
        public const string Mat = Dir + "/M_Pirate_Bram.mat";
        public const string GunFbx = Dir + "/Pirate_Blunderbuss.fbx";
        public const string GunTex = Dir + "/Pirate_Blunderbuss_512.png";
        public const string GunMat = Dir + "/M_Pirate_Blunderbuss.mat";
        public const string GunPrefab = Dir + "/Pirate_Blunderbuss.prefab";
        public const string Ctrl = "Assets/Characters/Animators/Hero_Pirate_Bram_Animator.controller";
        public const string Prefab = "Assets/PREFABS/Players/Hero_Pirate_Bram.prefab";
        private const string Ual1 = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
        private const string Ual2 = "Assets/Characters/Animations/UAL/UAL2_Standard.fbx";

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
            Call("ConfigureTexture", GunTex);
            var mat = (Material)Call("CreateOrUpdateHeroMaterial", Mat, "M_Pirate_Bram", Tex);
            var gunMat = (Material)Call("CreateOrUpdateHeroMaterial", GunMat, "M_Pirate_Blunderbuss", GunTex);
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Pirate_Bram", mat);
            Call("ConfigurePropPrefab", GunFbx, "M_Pirate_Blunderbuss", gunMat, GunPrefab, "Pirate_Blunderbuss");
            AssetDatabase.SaveAssets();

            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            Call("CollectClips", Ual1, clips);
            Call("CollectClips", Ual2, clips);
            AnimationClip F(params string[] n) => (AnimationClip)Call("FindClip", clips, n);
            var ctrl = (AnimatorController)Call("BuildHeroController", Ctrl,
                F("Idle_Loop"), F("Walk_Loop"), F("Jog_Fwd_Loop"),
                F("Pistol_Shoot"), F("Melee_Hook", "Punch_Cross"),
                F(TakeHitClip, "Hit_Chest"), F("Death01"), F(VictoryClip, "Interact"), F("Consume", "Potion_Drink", "PickUp_Table"));

            // Build the prefab without a weapon, then mount the blunderbuss grip-first in the right hand.
            Call("BuildHeroPrefab", Prefab, "Hero_Pirate_Bram", Fbx, avatar, ctrl, "", "hand_r",
                Vector3.zero, Quaternion.identity, Vector3.one, 180f);
            MountGun();
            AssetDatabase.SaveAssets();
            Debug.Log("[PirateImportSetup] Hero_Pirate_Bram ready.");
        }

        // Bench review 2026-12-06 (new web model): Hit_Chest moved the hands 3 % of body height (invisible in a fight),
        // Interact is a small pointing gesture. The flinch and the thumbs-up (free left hand) read from the game camera;
        // Idle_Rail_Call hunches over the gun and Pistol_Aim_Up buries the head in the raised arms.
        public const string TakeHitClip = "Idle_Shield_Break";
        public const string VictoryClip = "Yes";
        /// <summary>Gun rotation in hand_r space that puts the barrel level and straight ahead at the Pistol_Shoot aim
        /// (measured in play mode on the animation bench; "barrel along the hand" pointed 35 degrees up and 22 to the side).</summary>
        public static readonly Quaternion GunLocalRotation = new Quaternion(0.40935f, -0.45631f, -0.31819f, 0.72317f);
        private const string PlayerHeroPrefab = "Assets/PREFABS/Players/PlayerHero.prefab";

        /// <summary>In-place update after the model swap (batch: -executeMethod CastleOfTheD20.Editor.PirateImportSetup.ApplyWebModel).
        /// Touches only the pirate: the gun's rotation in both prefabs and two states of his controller. Safe to rerun.</summary>
        public static void ApplyWebModel()
        {
            foreach (string path in new[] { Prefab, PlayerHeroPrefab })
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int n = 0;
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name != "Pirate_Blunderbuss" || t.parent == null || t.parent.name != "hand_r") continue;
                        t.localRotation = GunLocalRotation;
                        n++;
                    }
                    if (n != 1) throw new Exception(path + ": expected one Pirate_Blunderbuss under hand_r, found " + n);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            Call("CollectClips", Ual1, clips);
            Call("CollectClips", Ual2, clips);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Ctrl);
            if (ctrl == null) throw new Exception("Missing " + Ctrl);
            foreach (var cs in ctrl.layers[0].stateMachine.states)
            {
                string want = cs.state.name == "TakeHit" ? TakeHitClip : cs.state.name == "Victory" ? VictoryClip : null;
                if (want == null) continue;
                if (!clips.TryGetValue(want, out var clip)) throw new Exception("Missing clip " + want);
                cs.state.motion = clip;
            }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PirateImportSetup] ApplyWebModel done.");
        }

        private static void MountGun()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                Transform hand = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "hand_r");
                if (hand == null) throw new Exception("hand_r not found");
                var gunAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GunPrefab);
                var gun = (GameObject)PrefabUtility.InstantiatePrefab(gunAsset, hand);
                gun.name = "Pirate_Blunderbuss";
                // Barrel direction / lock-up direction in the prop's own space, from its mesh.
                var mf = gun.GetComponentInChildren<MeshFilter>();
                Bounds b = mf.sharedMesh.bounds;
                Vector3 barrelLocal = mf.transform.localRotation * (new Vector3(b.center.x, 0, 0)).normalized;
                Vector3 upLocal = mf.transform.localRotation * Vector3.up;
                // Barrel along the hand (wrist -> middle knuckle), lock on the thumb side, grip in the palm.
                Transform knuckle = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "middle_01_r");
                Transform thumb = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "thumb_01_r");
                Vector3 along = (knuckle.position - hand.position).normalized;
                Vector3 thumbSide = Vector3.ProjectOnPlane(thumb.position - hand.position, along).normalized;
                Quaternion want = Quaternion.LookRotation(along, thumbSide) * Quaternion.Inverse(Quaternion.LookRotation(barrelLocal, upLocal));
                gun.transform.rotation = want;
                gun.transform.localRotation = GunLocalRotation;   // measured: levels the barrel at the shot
                gun.transform.position = hand.position + along * 0.07f - thumbSide * 0.01f;
                Vector3 bs = hand.lossyScale;
                gun.transform.localScale = new Vector3(1f / bs.x, 1f / bs.y, 1f / bs.z);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
