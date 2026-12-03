using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Imports and builds the 10 EnemiesV2 prefabs under <c>Assets/PREFABS/Characters/EnemiesV2</c>
    /// (4 NPC_UBC humanoids, 4 animated Generic creatures/props, and 2 variant reskins),
    /// then renders studio URP review PNGs (front + 3/4 game camera) without modifying any saved scene.
    /// </summary>
    public static class EnemiesV2ImportSetup
    {
        private const string KitDir = "Assets/Characters/NPC_UBC";
        private const string V2Dir = "Assets/Characters/EnemiesV2";
        private const string AnimatorsDir = "Assets/Characters/Animators/EnemiesV2";
        private const string MatsDir = "Assets/Materials/EnemiesV2";
        private const string PrefabsDir = "Assets/PREFABS/Characters/EnemiesV2";
        private const string BasePrefabsDir = "Assets/PREFABS/Characters";
        private const string Ual1Fbx = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
        private const string Ual2Fbx = "Assets/Characters/Animations/UAL/UAL2_Standard.fbx";
        private const string Lib = "Assets/PREFABS/AssetLibrary/";
        private const string ShotsDir = @"D:\Unity\_shots\2026-12-03_enemies\unity";

        private struct KitSpec
        {
            public string Name;
            public float Scale;
            public string PropPath;
            public GripKind Grip;
            public float PropScale;
            public float EmitIntensity;
        }

        private enum GripKind { None, Blade, Staff, Bomb }

        private static readonly KitSpec[] KitSpecs =
        {
            new KitSpec { Name = "Thornling",         Scale = 1.42f, PropPath = null,                                            Grip = GripKind.None,  PropScale = 1f,    EmitIntensity = 2.0f },
            new KitSpec { Name = "SmugglerCutthroat", Scale = 1.60f, PropPath = Lib + "Swords/Sword_02_Falchion.prefab",         Grip = GripKind.Blade, PropScale = 0.95f, EmitIntensity = 0f },
            new KitSpec { Name = "SmugglerPowderman", Scale = 1.65f, PropPath = Lib + "Items/Bomb_02_Banded.prefab",             Grip = GripKind.Bomb,  PropScale = 2.00f, EmitIntensity = 2.4f },
            new KitSpec { Name = "PactAcolyte",       Scale = 1.65f, PropPath = Lib + "Staves/Staff_04_CrescentOrb.prefab",      Grip = GripKind.Staff, PropScale = 1.00f, EmitIntensity = 2.2f },
        };

        private static readonly string[] AllNames =
        {
            "Thornling", "SmugglerCutthroat", "SmugglerPowderman", "PactAcolyte",
            "BatSwarm", "CaveBatSwarm", "BogWisp", "BoundTome",
            "MoonfangWolf", "DeadMiner",
        };

        public static void BatchSetupAndShots()
        {
            bool ok = true;
            try
            {
                SetupAll();
                CaptureAllShots();
            }
            catch (Exception ex)
            {
                ok = false;
                Debug.LogException(ex);
            }
            finally
            {
                if (Application.isBatchMode)
                    EditorApplication.Exit(ok ? 0 : 1);
            }
        }

        public static void SetupAll()
        {
            Directory.CreateDirectory(AnimatorsDir);
            Directory.CreateDirectory(MatsDir);
            Directory.CreateDirectory(PrefabsDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            var ualClips = LoadUalClips();

            foreach (var spec in KitSpecs)
                BuildKitEnemy(spec, ualClips);

            BuildCreatureEnemy(
                "BatSwarm", "BatSwarm",
                $"{V2Dir}/BatSwarm/BatSwarm.fbx",
                $"{V2Dir}/BatSwarm/BatSwarm_Atlas.png",
                $"{V2Dir}/BatSwarm/BatSwarm_Emit.png",
                Color.white, Color.white * 2.2f, 1.25f, null);

            BuildCreatureEnemy(
                "CaveBatSwarm", "BatSwarm",
                $"{V2Dir}/BatSwarm/BatSwarm.fbx",
                $"{V2Dir}/BatSwarm/BatSwarm_Atlas.png",
                $"{V2Dir}/BatSwarm/BatSwarm_Emit.png",
                new Color(0.58f, 0.50f, 0.78f, 1f), new Color(1.6f, 0.45f, 2.2f), 1.25f,
                $"{AnimatorsDir}/Enemy_BatSwarm_Animator.controller");

            BuildCreatureEnemy(
                "BogWisp", "BogWisp",
                $"{V2Dir}/BogWisp/BogWisp.fbx",
                $"{V2Dir}/BogWisp/BogWisp_Atlas.png",
                $"{V2Dir}/BogWisp/BogWisp_Emit.png",
                Color.white, Color.white * 2.2f, 1.20f, null);

            BuildCreatureEnemy(
                "BoundTome", "BoundTome",
                $"{V2Dir}/BoundTome/BoundTome.fbx",
                $"{V2Dir}/BoundTome/BoundTome_Atlas.png",
                $"{V2Dir}/BoundTome/BoundTome_Emit.png",
                Color.white, Color.white * 2.0f, 1.35f, null);

            BuildMoonfangWolf();
            BuildDeadMiner();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Debug.Log("[EnemiesV2ImportSetup] Built all 10 EnemiesV2 prefabs.");
        }

        private static object CallHero(string name, params object[] args)
        {
            var m = typeof(HeroImportSetup).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (m == null) throw new MissingMethodException("HeroImportSetup." + name);
            return m.Invoke(null, args);
        }

        private static Dictionary<string, AnimationClip> LoadUalClips()
        {
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            CallHero("CollectClips", Ual1Fbx, clips);
            CallHero("CollectClips", Ual2Fbx, clips);
            return clips;
        }

        private static AnimationClip FindUal(Dictionary<string, AnimationClip> clips, params string[] names)
            => (AnimationClip)CallHero("FindClip", clips, names);

        private static void ConfigureTex(string path, bool srgb = true)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.sRGBTexture = srgb;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        private static Material CreateLitMaterial(string matPath, string matName, string baseTexPath, string emitTexPath, Color baseTint, Color emitColor)
        {
            ConfigureTex(baseTexPath, true);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);
            if (tex == null) throw new Exception("Missing base texture: " + baseTexPath);

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? throw new Exception("URP Lit shader not found");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else mat.shader = shader;

            mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");

            if (!string.IsNullOrEmpty(emitTexPath) && File.Exists(emitTexPath))
            {
                ConfigureTex(emitTexPath, true);
                var etex = AssetDatabase.LoadAssetAtPath<Texture2D>(emitTexPath);
                if (etex != null)
                {
                    mat.SetTexture("_EmissionMap", etex);
                    mat.SetColor("_EmissionColor", emitColor);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildKitEnemy(KitSpec s, Dictionary<string, AnimationClip> ualClips)
        {
            string fbxPath = $"{KitDir}/{s.Name}/{s.Name}.fbx";
            string texPath = $"{KitDir}/{s.Name}/{s.Name}_Atlas.png";
            string emitPath = $"{KitDir}/{s.Name}/{s.Name}_Emit.png";
            string matPath = $"{MatsDir}/M_{s.Name}.mat";
            string ctrlPath = $"{AnimatorsDir}/Enemy_{s.Name}_Animator.controller";
            string prefabPath = $"{PrefabsDir}/Visual_Enemy_{s.Name}.prefab";

            Color emitCol = s.EmitIntensity > 0f ? Color.white * s.EmitIntensity : Color.black;
            Material mat = CreateLitMaterial(matPath, "M_" + s.Name, texPath, emitPath, Color.white, emitCol);

            var avatar = (Avatar)CallHero("ConfigureHeroModel", fbxPath, "M_NPC_" + s.Name, mat);

            string[] atk = s.Grip switch
            {
                GripKind.Staff => new[] { "Spell_Simple_Shoot", "Spell_Cast", "Melee_Hook" },
                GripKind.Bomb => new[] { "Sword_Attack", "Melee_Hook", "Punch_Cross" },
                GripKind.Blade => new[] { "Sword_Attack", "Melee_Hook", "Punch_Cross" },
                _ => new[] { "Melee_Hook", "Punch_Cross", "Zombie_Attack" },
            };

            var ctrl = (AnimatorController)CallHero("BuildHeroController", ctrlPath,
                FindUal(ualClips, "Idle_Loop", "Idle_No_Weapon_Loop"),
                FindUal(ualClips, "Walk_Loop"),
                FindUal(ualClips, "Jog_Fwd_Loop", "Sprint_Loop", "Walk_Loop"),
                FindUal(ualClips, atk),
                FindUal(ualClips, "Spell_Simple_Shoot", "Spell_Simple_Idle_Loop", "Spell_Cast"),
                FindUal(ualClips, "Hit_Chest", "Hit_Head"),
                FindUal(ualClips, "Death01", "Death02", "Death_01"),
                FindUal(ualClips, "Dance_Loop", "Idle_Loop"),
                FindUal(ualClips, "Idle_Loop"));

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var root = new GameObject("Visual_Enemy_" + s.Name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
            model.name = "Model";
            model.transform.localScale = Vector3.one * s.Scale;
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;

            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Verify animated forward & ground contact under UAL Idle (mirrors EnemyVisualFix)
            EnemyVisualAudit.SampleIdle(root);
            Vector3 fwd = EnemyVisualAudit.ModelForward(root, out _);
            if (Vector3.Dot(fwd, Vector3.forward) < 0f)
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
            EnemyVisualAudit.SampleIdle(root);
            var ib = EnemyVisualAudit.VisualBounds(root, out bool anyB);
            if (anyB && Mathf.Abs(ib.min.y) > 0.01f)
                model.transform.localPosition += Vector3.up * (-ib.min.y);
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();

            if (!string.IsNullOrEmpty(s.PropPath))
            {
                var bone = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "hand_r");
                var propAsset = AssetDatabase.LoadAssetAtPath<GameObject>(s.PropPath);
                if (bone != null && propAsset != null)
                {
                    var prop = (GameObject)PrefabUtility.InstantiatePrefab(propAsset, bone);
                    prop.name = Path.GetFileNameWithoutExtension(s.PropPath);
                    if (s.Grip == GripKind.Blade)
                    {
                        prop.transform.position = bone.position + new Vector3(0.055f, -0.025f, 0f);
                        prop.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.95f, 0.30f), new Vector3(0.55f, 0.30f, 0.78f));
                    }
                    else if (s.Grip == GripKind.Staff)
                    {
                        prop.transform.position = bone.position + new Vector3(-0.055f, -0.045f, 0.025f);
                        prop.transform.rotation = Quaternion.LookRotation(new Vector3(-0.30f, 0.82f, -0.48f), new Vector3(0.62f, 0.62f, -0.48f));
                    }
                    else if (s.Grip == GripKind.Bomb)
                    {
                        prop.transform.position = bone.position + new Vector3(-0.02f, -0.085f, 0.095f);
                        prop.transform.rotation = Quaternion.identity;
                    }
                    Vector3 bs = bone.lossyScale;
                    float div = Mathf.Max(0.001f, bs.x);
                    prop.transform.localScale = Vector3.one * (s.PropScale / div);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void BuildCreatureEnemy(
            string enemyName, string animPrefix, string fbxPath, string texPath, string emitPath,
            Color tint, Color emitCol, float scale, string sharedCtrlPath)
        {
            string matPath = $"{MatsDir}/M_{enemyName}.mat";
            string ctrlPath = sharedCtrlPath ?? $"{AnimatorsDir}/Enemy_{animPrefix}_Animator.controller";
            string prefabPath = $"{PrefabsDir}/Visual_Enemy_{enemyName}.prefab";

            Material mat = CreateLitMaterial(matPath, "M_" + enemyName, texPath, emitPath, tint, emitCol);

            // Configure Generic FBX & looping clips only once per shared FBX
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.SaveAndReimport();

            var defs = mi.defaultClipAnimations;
            if (defs != null && defs.Length > 0)
            {
                for (int i = 0; i < defs.Length; i++)
                {
                    var d = defs[i];
                    string cn = d.name.Contains("|") ? d.name.Split('|').Last() : d.name;
                    d.name = cn;
                    bool loop = cn.Equals("Idle", StringComparison.OrdinalIgnoreCase) || cn.Equals("Walk", StringComparison.OrdinalIgnoreCase);
                    d.loopTime = loop;
                    d.loopPose = loop;
                    defs[i] = d;
                }
                mi.clipAnimations = defs;
                mi.SaveAndReimport();
            }

            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (sharedCtrlPath == null || ctrl == null)
            {
                var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__")).ToList();
                AnimationClip Pick(params string[] cands)
                {
                    foreach (var n in cands)
                    {
                        var f = clips.FirstOrDefault(c => c.name.Equals(n, StringComparison.OrdinalIgnoreCase))
                             ?? clips.FirstOrDefault(c => c.name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);
                        if (f != null) return f;
                    }
                    return clips.FirstOrDefault();
                }

                if (ctrl != null) AssetDatabase.DeleteAsset(ctrlPath);
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
                ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
                ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("TakeHit", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

                var sm = ctrl.layers[0].stateMachine;
                var sIdle = sm.AddState("Idle");   sIdle.motion = Pick("Idle");
                var sWalk = sm.AddState("Walk");   sWalk.motion = Pick("Walk", "Idle");
                var sAtk  = sm.AddState("Attack"); sAtk.motion  = Pick("Attack", "Idle");
                var sHit  = sm.AddState("Hit");    sHit.motion  = Pick("Hit", "Idle");
                var sDie  = sm.AddState("Die");    sDie.motion  = Pick("Die", "Idle");
                sm.defaultState = sIdle;

                var t1 = sIdle.AddTransition(sWalk); t1.hasExitTime = false; t1.duration = 0.12f;
                t1.AddCondition(AnimatorConditionMode.If, 0, "IsMoving");
                var t2 = sWalk.AddTransition(sIdle); t2.hasExitTime = false; t2.duration = 0.15f;
                t2.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");

                void AddTrig(AnimatorState st, string trig, bool ret)
                {
                    var at = sm.AddAnyStateTransition(st);
                    at.hasExitTime = false; at.duration = 0.08f; at.canTransitionToSelf = false;
                    at.AddCondition(AnimatorConditionMode.If, 0, trig);
                    if (ret) { var rt = st.AddTransition(sIdle); rt.hasExitTime = true; rt.exitTime = 0.90f; rt.duration = 0.12f; }
                }
                AddTrig(sAtk, "Attack", true);
                AddTrig(sHit, "Hit", true);
                AddTrig(sHit, "TakeHit", true);
                AddTrig(sDie, "Die", false);
                EditorUtility.SetDirty(ctrl);
            }

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var root = new GameObject("Visual_Enemy_" + enemyName);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
            model.name = "Model";
            model.transform.localScale = Vector3.one * scale;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;

            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void BuildMoonfangWolf()
        {
            var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{BasePrefabsDir}/Visual_Enemy_Wolf.prefab");
            if (srcPrefab == null) throw new Exception("Missing base Wolf prefab");

            Material mat = CreateLitMaterial(
                $"{MatsDir}/M_MoonfangWolf.mat", "M_MoonfangWolf",
                $"{V2Dir}/MoonfangWolf/MoonfangWolf_Painted.png", null,
                new Color(0.95f, 0.98f, 1.05f, 1f), Color.black);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            inst.name = "Visual_Enemy_MoonfangWolf";

            if (inst.transform.childCount > 0)
                inst.transform.GetChild(0).localScale *= 1.15f;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;

            PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabsDir}/Visual_Enemy_MoonfangWolf.prefab");
            UnityEngine.Object.DestroyImmediate(inst);
        }

        private static void BuildDeadMiner()
        {
            var srcPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{BasePrefabsDir}/Visual_Enemy_Zombie.prefab");
            if (srcPrefab == null) throw new Exception("Missing base Zombie prefab");

            // Clone zombie material with cold pale-soot tint
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(srcPrefab);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            inst.name = "Visual_Enemy_DeadMiner";

            var firstRend = inst.GetComponentInChildren<Renderer>(true);
            Material zMat = firstRend != null ? firstRend.sharedMaterial : null;
            string dmMatPath = $"{MatsDir}/M_DeadMiner.mat";
            Material dmMat = AssetDatabase.LoadAssetAtPath<Material>(dmMatPath);
            if (dmMat == null && zMat != null)
            {
                dmMat = new Material(zMat) { name = "M_DeadMiner" };
                AssetDatabase.CreateAsset(dmMat, dmMatPath);
            }
            if (dmMat != null)
            {
                if (dmMat.HasProperty("_BaseColor")) dmMat.SetColor("_BaseColor", new Color(0.68f, 0.74f, 0.80f, 1f));
                EditorUtility.SetDirty(dmMat);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = dmMat;
            }

            // Prepare MinerHelmet material & asset
            string helmetFbxPath = $"{V2Dir}/MinerHelmet/MinerHelmet.fbx";
            var hmi = (ModelImporter)AssetImporter.GetAtPath(helmetFbxPath);
            if (hmi != null) { hmi.animationType = ModelImporterAnimationType.None; hmi.importAnimation = false; hmi.SaveAndReimport(); }
            Material hMat = CreateLitMaterial(
                $"{MatsDir}/M_MinerHelmet.mat", "M_MinerHelmet",
                $"{V2Dir}/MinerHelmet/MinerHelmet_Atlas.png",
                $"{V2Dir}/MinerHelmet/MinerHelmet_Emit.png",
                Color.white, Color.white * 2.5f);

            var anim = inst.GetComponentInChildren<Animator>(true);
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Transform[] allBones = (smr != null && smr.bones != null && smr.bones.Length > 0)
                ? smr.bones
                : inst.GetComponentsInChildren<Transform>(true);

            // Sample Zombie's Idle pose BEFORE attaching props so local bone offsets align in the actual animated idle/walk pose
            EnemyVisualAudit.SampleIdle(inst);
            Bounds zb = ComputeBounds(inst);

            Transform head = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            head ??= allBones.FirstOrDefault(t => t != null && t.name.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0 && t.name.IndexOf("End", StringComparison.OrdinalIgnoreCase) < 0);
            var helmetAsset = AssetDatabase.LoadAssetAtPath<GameObject>(helmetFbxPath);
            if (head != null && helmetAsset != null)
            {
                var hPivot = new GameObject("MinerHelmet");
                hPivot.transform.SetParent(head, false);
                hPivot.transform.position = new Vector3(head.position.x + 0.01f, zb.max.y - 0.16f, head.position.z + 0.02f);
                hPivot.transform.rotation = Quaternion.Euler(-10f, 0f, 0f);
                float div = Mathf.Max(0.001f, head.lossyScale.x);
                hPivot.transform.localScale = Vector3.one * (1.75f / div);

                var hInst = (GameObject)PrefabUtility.InstantiatePrefab(helmetAsset, hPivot.transform);
                hInst.name = "Model";
                hInst.transform.localPosition = Vector3.zero;
                foreach (var r in hInst.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = hMat;
            }
            else Debug.LogWarning($"[EnemiesV2ImportSetup] DeadMiner head bone not found (head={head?.name})");

            Transform handR = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            handR ??= allBones.FirstOrDefault(t => t != null && (
                t.name.Equals("hand_r", StringComparison.OrdinalIgnoreCase) ||
                (t.name.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0 &&
                 (t.name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.EndsWith("_R", StringComparison.OrdinalIgnoreCase) || t.name.EndsWith(".R", StringComparison.OrdinalIgnoreCase)))));
            var pickAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Lib + "Hammers/Hammer_03_WarPick.prefab");
            if (handR != null && pickAsset != null)
            {
                var pInst = (GameObject)PrefabUtility.InstantiatePrefab(pickAsset, handR);
                pInst.name = "Hammer_03_WarPick";
                pInst.transform.position = handR.position + new Vector3(-0.04f, 0.04f, 0.18f);
                pInst.transform.rotation = Quaternion.LookRotation(new Vector3(0.05f, 0.55f, 0.83f), Vector3.up);
                float div = Mathf.Max(0.001f, handR.lossyScale.x);
                pInst.transform.localScale = Vector3.one * (1.45f / div);
            }
            else Debug.LogWarning($"[EnemiesV2ImportSetup] DeadMiner right hand bone not found (bones: {string.Join(",", allBones.Where(b => b != null).Take(25).Select(b => b.name))})");

            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();

            PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabsDir}/Visual_Enemy_DeadMiner.prefab");
            UnityEngine.Object.DestroyImmediate(inst);
        }

        private static void CaptureAllShots()
        {
            Directory.CreateDirectory(ShotsDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.60f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.38f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.18f, 0.22f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 3f;
            var fMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            fMat.SetColor("_BaseColor", new Color(0.22f, 0.24f, 0.28f));
            floor.GetComponent<Renderer>().sharedMaterial = fMat;

            var key = new GameObject("KeyLight").AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.6f; key.color = new Color(1f, 0.96f, 0.90f);
            key.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.7f; fill.color = new Color(0.62f, 0.74f, 0.95f);
            fill.transform.rotation = Quaternion.Euler(20f, 140f, 0f);

            var cam = new GameObject("ShotCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.18f, 0.22f, 1f);
            cam.fieldOfView = 34f;

            foreach (var name in AllNames)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/Visual_Enemy_{name}.prefab");
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.position = Vector3.zero;
                EnemyVisualAudit.SampleIdle(inst);
                var b = ComputeBounds(inst);
                float dist = Mathf.Max(2.2f, b.size.magnitude * 1.45f);

                var front = RenderTex(cam, b.center, 180f, 8f, dist, 560, 560);
                var iso   = RenderTex(cam, b.center, 215f, 24f, dist * 1.1f, 560, 560);
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();

                var combo = new Texture2D(1120, 560, TextureFormat.RGB24, false);
                combo.SetPixels(0, 0, 560, 560, front.GetPixels());
                combo.SetPixels(560, 0, 560, 560, iso.GetPixels());
                combo.Apply();
                File.WriteAllBytes(Path.Combine(ShotsDir, $"Visual_Enemy_{name}.png"), combo.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(front);
                UnityEngine.Object.DestroyImmediate(iso);
                UnityEngine.Object.DestroyImmediate(combo);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            Debug.Log("[EnemiesV2ImportSetup] Rendered all 10 URP preview PNGs to " + ShotsDir);
        }

        private static Texture2D RenderTex(Camera cam, Vector3 target, float yaw, float pitch, float dist, int w, int h)
        {
            Vector3 dir = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
            cam.transform.position = target + dir * dist;
            cam.transform.LookAt(target);
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            return t;
        }

        private static Bounds ComputeBounds(GameObject go)
        {
            var b = EnemyVisualAudit.VisualBounds(go, out bool any);
            if (any && b.size.magnitude >= 0.1f) return b;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(Vector3.up, Vector3.one * 2f);
            Bounds rb = rs[0].bounds;
            foreach (var r in rs) rb.Encapsulate(r.bounds);
            return rb.size.magnitude < 0.1f ? new Bounds(Vector3.up, Vector3.one * 2f) : rb;
        }
    }
}
