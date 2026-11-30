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
    /// Standalone importer & verification setup for New_Corvo (Rogue / Sylvaine) and the 8 new
    /// AssetLibrary quest/reward props on branch gemini/corvo-and-props.
    /// Does NOT touch PlayerHero.prefab, Hero_Rogue_Corvo_Animator.controller, HeroImportSetup.cs, or any scene.
    /// </summary>
    public static class CorvoImportSetup
    {
        public const string CorvoDir = "Assets/Characters/Heroes/Rogue_Corvo";
        public const string CorvoFbx = CorvoDir + "/Rogue_Corvo.fbx";
        public const string CorvoTex = CorvoDir + "/Corvo_Atlas_2k.png";
        public const string CorvoMat = CorvoDir + "/M_Rogue_Corvo.mat";
        public const string CorvoCtrl = "Assets/Characters/Animators/Hero_Rogue_Corvo_UBC_Animator.controller";
        public const string CorvoPrefab = "Assets/PREFABS/Players/Hero_Rogue_Corvo_UBC.prefab";

        private const string DaggerPrefab = "Assets/PREFABS/AssetLibrary/Daggers/Dagger_02_ClipPoint.prefab";
        private const string Ual1Fbx = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
        private const string Ual2Fbx = "Assets/Characters/Animations/UAL/UAL2_Standard.fbx";
        private const string MirrorAnimsFbx = "Assets/Characters/MirrorTwin/MirrorTwin_Anims.fbx";
        private const string ShotsDir = @"D:\Unity\_shots\2026-11-30_heroes";

        public static readonly string[] NewPropPrefabPaths =
        {
            "Assets/PREFABS/AssetLibrary/Spears/Spear_11_BlackTrident.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Scroll_01_Embers.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Scroll_02_Warding.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Rune_01_RerollStone.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Key_01_VargraveFamily.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Charm_01_Garlic.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Brooch_01_Rose.prefab",
            "Assets/PREFABS/AssetLibrary/Items/Potion_07_DawnlightFormula.prefab",
        };

        [MenuItem("CastleOfDice/Setup Corvo UBC and New Quest Props")]
        public static void SetupCorvoAndProps()
        {
            Directory.CreateDirectory("Assets/Characters/Animators");
            Directory.CreateDirectory("Assets/PREFABS/Players");
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Rebuild AssetLibrary prefabs & materials (including our 8 new props)
            AssetLibraryImport.Run();

            // 2. Configure Corvo texture, matte URP material, Humanoid avatar
            ConfigureTexture(CorvoTex);
            Material matCorvo = CreateOrUpdateMatteMaterial(CorvoMat, "M_Rogue_Corvo", CorvoTex);
            Avatar corvoAvatar = ConfigureHeroModel(CorvoFbx, "M_Rogue_Corvo", matCorvo);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3. Collect clips (prefer UAL if present on branch, otherwise MirrorTwin Humanoid clips on master)
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(Ual1Fbx))
            {
                CollectClips(Ual1Fbx, clips);
                if (File.Exists(Ual2Fbx)) CollectClips(Ual2Fbx, clips);
            }
            if (clips.Count == 0 && File.Exists(MirrorAnimsFbx))
            {
                CollectClips(MirrorAnimsFbx, clips);
            }
            if (clips.Count == 0)
                throw new Exception("No Humanoid animation clips found (checked UAL1/2 and MirrorTwin_Anims.fbx).");

            Debug.Log("[CorvoImportSetup] Collected " + clips.Count + " clips: " + string.Join(", ", clips.Keys.OrderBy(k => k)));

            AnimationClip idle = FindClip(clips, "Idle_Loop", "Idle");
            AnimationClip walk = FindClip(clips, "Walk_Loop", "Walk");
            AnimationClip run = FindClip(clips, "Jog_Fwd_Loop", "Walk_Loop", "Walk", "Run");
            AnimationClip attack = FindClip(clips, "Sword_Attack", "Attack", "Cast");
            AnimationClip cast = FindClip(clips, "Spell_Simple_Shoot", "Cast", "Attack");
            AnimationClip hit = FindClip(clips, "Hit_Chest", "Hit", "TakeHit");
            AnimationClip die = FindClip(clips, "Death01", "Die", "Death");
            AnimationClip victory = FindClip(clips, "Interact", "Laugh", "Idle");
            AnimationClip drink = FindClip(clips, "Potion_Drink", "Cast", "Idle");

            AnimatorController ctrl = BuildHeroController(CorvoCtrl, idle, walk, run, attack, cast, hit, die, victory, drink);

            // 4. Assemble standalone Hero_Rogue_Corvo_UBC.prefab with twin daggers
            BuildCorvoPrefab(CorvoPrefab, "Hero_Rogue_Corvo_UBC", CorvoFbx, corvoAvatar, ctrl, matCorvo);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CorvoImportSetup] Hero_Rogue_Corvo_UBC + 8 AssetLibrary quest props ready.");
        }

        [MenuItem("CastleOfDice/Capture Corvo and Quest Props Shots")]
        public static void CaptureCorvoAndPropsShots()
        {
            Directory.CreateDirectory(ShotsDir);

            var lightKeyGo = new GameObject("CorvoShotKey");
            var lKey = lightKeyGo.AddComponent<Light>();
            lKey.type = LightType.Directional;
            lKey.intensity = 1.65f;
            lKey.color = new Color(1f, 0.97f, 0.92f);
            lightKeyGo.transform.rotation = Quaternion.Euler(42f, 155f, 0f);

            var lightFillGo = new GameObject("CorvoShotFill");
            var lFill = lightFillGo.AddComponent<Light>();
            lFill.type = LightType.Directional;
            lFill.intensity = 0.75f;
            lFill.color = new Color(0.85f, 0.90f, 1f);
            lightFillGo.transform.rotation = Quaternion.Euler(30f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.52f);

            var camGo = new GameObject("CorvoShotCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.66f, 0.70f, 0.76f, 1f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;

            try
            {
                CaptureCorvoShots(cam);
                CaptureQuestItemsLineup(cam);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(lightKeyGo);
                UnityEngine.Object.DestroyImmediate(lightFillGo);
            }

            Debug.Log("[CorvoImportSetup] Captured all 7 verification PNGs to " + ShotsDir);
        }

        private static void CaptureCorvoShots(Camera cam)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorvoPrefab);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CorvoCtrl);
            if (prefab == null || ctrl == null)
                throw new Exception("Missing Corvo prefab or controller for screenshot capture.");

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            try
            {
                var anim = inst.GetComponentInChildren<Animator>();
                var states = ctrl.layers[0].stateMachine.states
                    .Where(s => s.state.motion is AnimationClip)
                    .ToDictionary(s => s.state.name, s => (AnimationClip)s.state.motion);
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                    smr.updateWhenOffscreen = true;

                AnimationMode.StartAnimationMode();
                try
                {
                    if (states.TryGetValue("Idle", out var idleClip) && idleClip != null)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, idleClip, 0.1f);
                        AnimationMode.EndSampling();
                        RenderView(cam, new Vector3(0f, 0.92f, 0f), 180f, 8f, 3.6f, Path.Combine(ShotsDir, "Unity_Corvo_front.png"), 900, 1100);
                        RenderView(cam, new Vector3(0f, 0.92f, 0f), 0f, 8f, 3.6f, Path.Combine(ShotsDir, "Unity_Corvo_back.png"), 900, 1100);
                        RenderView(cam, new Vector3(0f, 0.92f, 0f), 145f, 10f, 3.6f, Path.Combine(ShotsDir, "Unity_Corvo_3q.png"), 900, 1100);
                        RenderView(cam, new Vector3(0f, 1.56f, 0f), 165f, 5f, 1.15f, Path.Combine(ShotsDir, "Unity_Corvo_face.png"), 900, 900);
                        RenderView(cam, new Vector3(0f, 0.92f, 0f), 205f, 10f, 3.4f, Path.Combine(ShotsDir, "Unity_Corvo_pose_idle.png"), 900, 1100);
                    }

                    if (states.TryGetValue("Attack", out var atkClip) && atkClip != null)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, atkClip, atkClip.length * 0.45f);
                        AnimationMode.EndSampling();
                        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                            smr.forceMatrixRecalculationPerRender = true;
                        RenderView(cam, new Vector3(0f, 0.92f, 0f), 145f, 10f, 3.5f, Path.Combine(ShotsDir, "Unity_Corvo_pose_attack.png"), 1000, 1100);
                    }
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
        }

        private static void CaptureQuestItemsLineup(Camera cam)
        {
            var spawned = new List<GameObject>();
            try
            {
                for (int i = 0; i < NewPropPrefabPaths.Length; i++)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>(NewPropPrefabPaths[i]);
                    if (pf == null) throw new Exception("Missing quest prop prefab: " + NewPropPrefabPaths[i]);
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    if (i == 0)
                    {
                        // Black Trident: upright beside small items
                        go.transform.position = new Vector3(-0.35f, 0.95f, 0f);
                        go.transform.rotation = Quaternion.Euler(0f, 0f, 12f);
                    }
                    else
                    {
                        // AssetLibrary items already face +Z toward the camera at rotation identity
                        go.transform.position = new Vector3(0.05f + (i - 1) * 0.34f, 0.25f, 0f);
                        go.transform.localScale = Vector3.one * 2.8f;
                        go.transform.rotation = Quaternion.identity;
                    }
                    spawned.Add(go);
                }

                RenderView(cam, new Vector3(0.85f, 0.72f, 0f), 180f, 10f, 4.9f, Path.Combine(ShotsDir, "Unity_QuestItems_lineup.png"), 1600, 750);
            }
            finally
            {
                foreach (var go in spawned)
                    UnityEngine.Object.DestroyImmediate(go);
            }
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

        private static void ConfigureTexture(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new Exception("Missing texture: " + path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        private static Material CreateOrUpdateMatteMaterial(string matPath, string matName, string texPath)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) throw new Exception("Failed to load texture: " + texPath);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new Exception("URP Lit shader not found");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.0f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0.0f);
            if (mat.HasProperty("_GlossyReflections")) mat.SetFloat("_GlossyReflections", 0.0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Avatar ConfigureHeroModel(string fbxPath, string matSlotName, Material mat)
        {
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null) throw new Exception("Missing FBX: " + fbxPath);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matSlotName), mat);
            mi.SaveAndReimport();

            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new Exception($"Invalid Humanoid avatar on {fbxPath}: valid={avatar?.isValid}, human={avatar?.isHuman}");
            return avatar;
        }

        private static void CollectClips(string fbxPath, Dictionary<string, AnimationClip> outClips)
        {
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>())
            {
                if (c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                string shortName = c.name.Contains("|") ? c.name.Split('|').Last() : c.name;
                if (!outClips.ContainsKey(c.name)) outClips[c.name] = c;
                if (!outClips.ContainsKey(shortName)) outClips[shortName] = c;
            }
        }

        private static AnimationClip FindClip(Dictionary<string, AnimationClip> clips, params string[] candidates)
        {
            foreach (var cand in candidates)
            {
                if (clips.TryGetValue(cand, out var exact)) return exact;
                var partial = clips.FirstOrDefault(kv => kv.Key.IndexOf(cand, StringComparison.OrdinalIgnoreCase) >= 0).Value;
                if (partial != null) return partial;
            }
            return null;
        }

        private static AnimatorController BuildHeroController(
            string ctrlPath,
            AnimationClip idle, AnimationClip walk, AnimationClip run,
            AnimationClip attack, AnimationClip castSpell, AnimationClip takeHit,
            AnimationClip die, AnimationClip victory, AnimationClip drinkPotion)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("CastSpell", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("TakeHit", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Victory", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("DrinkPotion", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
            var sWalk = sm.AddState("Walk"); sWalk.motion = walk;
            var sRun = sm.AddState("Run"); sRun.motion = run;
            var sAtk = sm.AddState("Attack"); sAtk.motion = attack;
            var sCast = sm.AddState("CastSpell"); sCast.motion = castSpell;
            var sHit = sm.AddState("TakeHit"); sHit.motion = takeHit;
            var sDie = sm.AddState("Die"); sDie.motion = die;
            var sVic = sm.AddState("Victory"); sVic.motion = victory;
            var sDrink = sm.AddState("DrinkPotion"); sDrink.motion = drinkPotion;
            sm.defaultState = sIdle;

            var t = sIdle.AddTransition(sWalk); t.hasExitTime = false; t.duration = 0.12f;
            t.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");
            t.AddCondition(AnimatorConditionMode.If, 0, "IsWalking");

            t = sIdle.AddTransition(sRun); t.hasExitTime = false; t.duration = 0.12f;
            t.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWalking");

            t = sWalk.AddTransition(sIdle); t.hasExitTime = false; t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            t = sRun.AddTransition(sIdle); t.hasExitTime = false; t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

            t = sWalk.AddTransition(sRun); t.hasExitTime = false; t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "IsWalking");

            t = sRun.AddTransition(sWalk); t.hasExitTime = false; t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.If, 0, "IsWalking");

            void AddTrigger(AnimatorState st, string trig, bool returnsToIdle)
            {
                var at = sm.AddAnyStateTransition(st);
                at.hasExitTime = false; at.duration = 0.08f; at.canTransitionToSelf = false;
                at.AddCondition(AnimatorConditionMode.If, 0, trig);
                if (returnsToIdle)
                {
                    var rt = st.AddTransition(sIdle);
                    rt.hasExitTime = true; rt.exitTime = 0.90f; rt.duration = 0.12f;
                }
            }

            AddTrigger(sAtk, "Attack", true);
            AddTrigger(sCast, "CastSpell", true);
            AddTrigger(sHit, "TakeHit", true);
            AddTrigger(sVic, "Victory", true);
            AddTrigger(sDrink, "DrinkPotion", true);
            AddTrigger(sDie, "Die", false);

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static void BuildCorvoPrefab(
            string prefabPath, string rootName, string fbxPath, Avatar avatar, AnimatorController ctrl, Material mat)
        {
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null) throw new Exception("Missing FBX asset: " + fbxPath);

            var root = new GameObject(rootName);
            root.tag = "Player";

            var visuals = new GameObject("Visuals");
            visuals.transform.SetParent(root.transform, false);

            var modelInst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, visuals.transform);
            modelInst.name = Path.GetFileNameWithoutExtension(fbxPath);
            // Rogue_Corvo.fbx (-Y front in Blender) already imports facing +Z in Unity
            modelInst.transform.localEulerAngles = Vector3.zero;

            foreach (var smr in modelInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.sharedMaterial = mat;

            var anim = modelInst.GetComponent<Animator>();
            if (anim == null) anim = modelInst.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var daggerAsset = AssetDatabase.LoadAssetAtPath<GameObject>(DaggerPrefab);
            if (daggerAsset == null) throw new Exception("Missing Dagger prefab: " + DaggerPrefab);

            MountDagger(modelInst.transform, daggerAsset, "hand_r", "lowerarm_r", "Dagger_R");
            MountDagger(modelInst.transform, daggerAsset, "hand_l", "lowerarm_l", "Dagger_L");

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void MountDagger(Transform modelRoot, GameObject daggerAsset, string handName, string forearmName, string instanceName)
        {
            Transform hand = FindChildRecursive(modelRoot, handName);
            Transform forearm = FindChildRecursive(modelRoot, forearmName);
            if (hand == null || forearm == null)
                throw new Exception($"Could not find {handName} or {forearmName} on Rogue_Corvo.");

            Vector3 armOut = (hand.position - forearm.position).normalized;
            var wInst = (GameObject)PrefabUtility.InstantiatePrefab(daggerAsset, hand);
            wInst.name = instanceName;

            // Place grip in palm slightly past wrist and below centerline
            wInst.transform.position = hand.position + armOut * 0.055f + Vector3.down * 0.025f;

            // Blade extends along local +Y in AssetLibrary daggers; orient +Y forward (+Z) & subtly outward/up
            Vector3 bladeDir = (Vector3.forward * 0.92f + armOut * 0.25f + Vector3.up * 0.22f).normalized;
            Vector3 flatNormal = Vector3.Cross(bladeDir, armOut).normalized;
            if (flatNormal.sqrMagnitude < 1e-4f) flatNormal = Vector3.up;
            wInst.transform.rotation = Quaternion.LookRotation(flatNormal, bladeDir);

            Vector3 bs = hand.lossyScale;
            Vector3 targetScale = Vector3.one * 0.85f;
            wInst.transform.localScale = new Vector3(
                Mathf.Abs(bs.x) > 1e-4f ? targetScale.x / bs.x : targetScale.x,
                Mathf.Abs(bs.y) > 1e-4f ? targetScale.y / bs.y : targetScale.y,
                Mathf.Abs(bs.z) > 1e-4f ? targetScale.z / bs.z : targetScale.z);

            Debug.Log($"[CorvoImportSetup] Mounted {instanceName} on {handName}: lossyScale={bs}, pos={wInst.transform.position}");
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
