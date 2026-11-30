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
    /// Configures Humanoid avatars, URP Lit materials, UAL+custom Animator Controllers,
    /// and player-ready prefabs for Sister Maren (Cleric) and Kestrel Thornwood (Ranger),
    /// plus renders URP review screenshots without modifying any saved scene.
    /// </summary>
    public static class HeroImportSetup
    {
        private const string MarenDir = "Assets/Characters/Heroes/Cleric_Maren";
        private const string KestrelDir = "Assets/Characters/Heroes/Ranger_Kestrel";
        private const string UalDir = "Assets/Characters/Animations/UAL";
        private const string AnimatorsDir = "Assets/Characters/Animators";
        private const string PrefabsDir = "Assets/PREFABS/Players";
        private const string ShotsDir = @"D:\Unity\_shots\2026-11-30_heroes";

        private const string MarenFbx = MarenDir + "/Cleric_Maren.fbx";
        private const string MarenTex = MarenDir + "/Maren_Atlas_2k.png";
        private const string MarenMat = MarenDir + "/M_Cleric_Maren.mat";
        private const string MarenCtrl = AnimatorsDir + "/Hero_Cleric_Maren_Animator.controller";
        private const string MarenPrefab = PrefabsDir + "/Hero_Cleric_Maren.prefab";

        private const string KestrelFbx = KestrelDir + "/Ranger_Kestrel.fbx";
        private const string KestrelTex = KestrelDir + "/Kestrel_Atlas_2k.png";
        private const string KestrelBowFbx = KestrelDir + "/Ranger_BowShoot.fbx";
        private const string KestrelMat = KestrelDir + "/M_Ranger_Kestrel.mat";
        private const string KestrelCtrl = AnimatorsDir + "/Hero_Ranger_Kestrel_Animator.controller";
        private const string KestrelPrefab = PrefabsDir + "/Hero_Ranger_Kestrel.prefab";

        private const string GrisaDir = "Assets/Characters/Heroes/Barbarian_Grisa";
        private const string GrisaFbx = GrisaDir + "/Barbarian_Grisa.fbx";
        private const string GrisaTex = GrisaDir + "/Grisa_Atlas_2k.png";
        private const string GrisaMat = GrisaDir + "/M_Barbarian_Grisa.mat";
        private const string GrisaCtrl = AnimatorsDir + "/Hero_Barbarian_Grisa_Animator.controller";
        private const string GrisaPrefab = PrefabsDir + "/Hero_Barbarian_Grisa.prefab";

        private const string FennickDir = "Assets/Characters/Heroes/Bard_Fennick";
        private const string FennickFbx = FennickDir + "/Bard_Fennick.fbx";
        private const string FennickTex = FennickDir + "/Fennick_Atlas_2k.png";
        private const string FennickPlayFbx = FennickDir + "/Bard_PlayLute.fbx";
        private const string FennickMat = FennickDir + "/M_Bard_Fennick.mat";
        private const string LuteFbx = FennickDir + "/Bard_Lute.fbx";
        private const string LuteTex = FennickDir + "/Bard_Lute_1k.png";
        private const string LuteMat = FennickDir + "/M_Bard_Lute.mat";
        private const string LutePrefab = FennickDir + "/Bard_Lute.prefab";
        private const string FennickCtrl = AnimatorsDir + "/Hero_Bard_Fennick_Animator.controller";
        private const string FennickPrefab = PrefabsDir + "/Hero_Bard_Fennick.prefab";

        private const string WrenDir = "Assets/Characters/Heroes/Druid_Wren";
        private const string WrenFbx = WrenDir + "/Druid_Wren.fbx";
        private const string WrenTex = WrenDir + "/Wren_Atlas_2k.png";
        private const string WrenMat = WrenDir + "/M_Druid_Wren.mat";
        private const string WrenCtrl = AnimatorsDir + "/Hero_Druid_Wren_Animator.controller";
        private const string WrenPrefab = PrefabsDir + "/Hero_Druid_Wren.prefab";

        private const string VesperDir = "Assets/Characters/Heroes/Warlock_Vesper";
        private const string VesperFbx = VesperDir + "/Warlock_Vesper.fbx";
        private const string VesperTex = VesperDir + "/Vesper_Atlas_2k.png";
        private const string VesperMat = VesperDir + "/M_Warlock_Vesper.mat";
        private const string VesperCtrl = AnimatorsDir + "/Hero_Warlock_Vesper_Animator.controller";
        private const string VesperPrefab = PrefabsDir + "/Hero_Warlock_Vesper.prefab";

        private const string Ual1Fbx = UalDir + "/UAL1_Standard.fbx";
        private const string Ual2Fbx = UalDir + "/UAL2_Standard.fbx";

        private const string MacePrefab = "Assets/PREFABS/AssetLibrary/Hammers/Hammer_04_FlangedMace.prefab";
        private const string BowPrefab = "Assets/PREFABS/AssetLibrary/Bows/Bow_01_Longbow.prefab";
        private const string AxePrefab = "Assets/PREFABS/AssetLibrary/Axes/Axe_01_Bearded.prefab";
        private const string StaffPrefab = "Assets/PREFABS/AssetLibrary/Staves/Staff_05_AntlerEmerald.prefab";
        private const string WarlockCastClip = "Spell_Simple_Idle_Loop";
        private const string TomePrefab = "Assets/PREFABS/AssetLibrary/Items/Book_02_ArcaneTome.prefab";

        public static void SetupMarenAndKestrel()
        {
            SetupAllHeroes();
        }

        public static void SetupAllHeroes()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Directory.CreateDirectory(AnimatorsDir);
            Directory.CreateDirectory(PrefabsDir);

            // 1. Textures (2048 sRGB)
            ConfigureTexture(MarenTex);
            ConfigureTexture(KestrelTex);
            ConfigureTexture(GrisaTex);
            ConfigureTexture(FennickTex);
            ConfigureTexture(LuteTex);
            ConfigureTexture(WrenTex);
            ConfigureTexture(VesperTex);

            // 2. Materials (URP Lit matte matching M_BlondeElf)
            Material matMaren = CreateOrUpdateHeroMaterial(MarenMat, "M_Cleric_Maren", MarenTex);
            Material matKestrel = CreateOrUpdateHeroMaterial(KestrelMat, "M_Ranger_Kestrel", KestrelTex);
            Material matGrisa = CreateOrUpdateHeroMaterial(GrisaMat, "M_Barbarian_Grisa", GrisaTex);
            Material matFennick = CreateOrUpdateHeroMaterial(FennickMat, "M_Bard_Fennick", FennickTex);
            Material matLute = CreateOrUpdateHeroMaterial(LuteMat, "M_Bard_Lute", LuteTex);
            Material matWren = CreateOrUpdateHeroMaterial(WrenMat, "M_Druid_Wren", WrenTex);
            Material matVesper = CreateOrUpdateHeroMaterial(VesperMat, "M_Warlock_Vesper", VesperTex);

            // 3. Hero FBXs -> Humanoid Avatar + Material Remap
            Avatar marenAvatar = ConfigureHeroModel(MarenFbx, "M_Cleric_Maren", matMaren);
            Avatar kestrelAvatar = ConfigureHeroModel(KestrelFbx, "M_Ranger_Kestrel", matKestrel);
            Avatar grisaAvatar = ConfigureHeroModel(GrisaFbx, "M_Barbarian_Grisa", matGrisa);
            Avatar fennickAvatar = ConfigureHeroModel(FennickFbx, "M_Bard_Fennick", matFennick);
            ConfigurePropPrefab(LuteFbx, "M_Bard_Lute", matLute, LutePrefab, "Bard_Lute");
            Avatar wrenAvatar = ConfigureHeroModel(WrenFbx, "M_Druid_Wren", matWren);
            Avatar vesperAvatar = ConfigureHeroModel(VesperFbx, "M_Warlock_Vesper", matVesper);

            // 4. Animation FBXs -> Humanoid
            ConfigureAnimFbx(Ual1Fbx, null, new HashSet<string> { "Idle_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Idle_Talking_Loop" });
            ConfigureAnimFbx(Ual2Fbx, null, new HashSet<string>());
            ConfigureAnimFbx(KestrelBowFbx, null, new HashSet<string>());
            ConfigureAnimFbx(FennickPlayFbx, null, new HashSet<string> { "Bard_PlayLute" });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Collect UAL clips + BowShoot + PlayLute clips
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            CollectClips(Ual1Fbx, clips);
            CollectClips(Ual2Fbx, clips);
            CollectClips(KestrelBowFbx, clips);
            CollectClips(FennickPlayFbx, clips);
            Debug.Log("[HeroImportSetup] Collected " + clips.Count + " clips: " + string.Join(", ", clips.Keys.OrderBy(k => k)));

            // 5. Build Animator Controllers
            AnimationClip idle = FindClip(clips, "Idle_Loop", "Idle");
            AnimationClip walk = FindClip(clips, "Walk_Loop", "Walk");
            AnimationClip run = FindClip(clips, "Jog_Fwd_Loop", "Sprint_Loop", "Run");
            AnimationClip melee = FindClip(clips, "Sword_Attack", "Sword_Regular_Combo", "Melee_Hook", "Punch_Jab");
            AnimationClip cast = FindClip(clips, "Spell_Simple_Shoot", "Spell_Simple_Idle_Loop", "Spell");
            AnimationClip hit = FindClip(clips, "Hit_Chest", "Hit_Head");
            AnimationClip die = FindClip(clips, "Death01", "Death");
            AnimationClip victory = FindClip(clips, "Interact", "Idle_Talking_Loop");
            AnimationClip drink = FindClip(clips, "Potion_Drink", "Drink", "Fixing_Kneeling", "PickUp_Table");
            AnimationClip bowShoot = FindClip(clips, "Ranger_BowShoot", "BowShoot", "Armature");

            if (bowShoot == null)
            {
                // Fallback: load single clip directly from KestrelBowFbx
                bowShoot = AssetDatabase.LoadAllAssetsAtPath(KestrelBowFbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            }

            AnimationClip heavyAtk = FindClip(clips, "Sword_Heavy_Combo", "Melee_Hook", "Sword_Attack");
            AnimationClip brawlCast = FindClip(clips, "Melee_Hook", "Spell_Simple_Shoot", "Sword_Attack");
            AnimationClip playLute = FindClip(clips, "Bard_PlayLute", "PlayLute");
            if (playLute == null)
                playLute = AssetDatabase.LoadAllAssetsAtPath(FennickPlayFbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            AnimationClip druidCast = FindClip(clips, "Farm_PlantSeed", "Spell_Simple_Shoot");
            Debug.Log($"[HeroImportSetup] Wren clips: Attack={cast?.name}, CastSpell={druidCast?.name}");
            // CastSpell = channelled hex (left palm out, right fist keeps the tome). OverhandThrow opened the tome hand and crouched low.
            AnimationClip warlockThrow = FindClip(clips, WarlockCastClip, "Spell_Simple_Shoot");
            Debug.Log($"[HeroImportSetup] Vesper clips: Attack={cast?.name}, CastSpell={warlockThrow?.name}");

            AnimatorController marenCtrl = BuildHeroController(MarenCtrl, idle, walk, run, melee, cast, hit, die, victory, drink);
            AnimatorController kestrelCtrl = BuildHeroController(KestrelCtrl, idle, walk, run, bowShoot, cast, hit, die, victory, drink);
            AnimatorController grisaCtrl = BuildHeroController(GrisaCtrl, idle, walk, run, heavyAtk, brawlCast, hit, die, victory, drink);
            AnimatorController fennickCtrl = BuildHeroController(FennickCtrl, idle, walk, run, playLute, playLute, hit, die, victory, drink);
            AnimatorController wrenCtrl = BuildHeroController(WrenCtrl, idle, walk, run, cast, druidCast, hit, die, victory, drink);
            AnimatorController vesperCtrl = BuildHeroController(VesperCtrl, idle, walk, run, cast, warlockThrow, hit, die, victory, drink);

            // 6. Build Prefabs with mounted AssetLibrary weapons (world-aligned grip in T-pose!)
            BuildHeroPrefab(MarenPrefab, "Hero_Cleric_Maren", MarenFbx, marenAvatar, marenCtrl,
                MacePrefab, "hand_r",
                new Vector3(0.055f, -0.025f, 0.0f),
                Quaternion.LookRotation(new Vector3(0.0f, -0.95f, 0.30f).normalized, new Vector3(0.55f, 0.30f, 0.78f).normalized),
                Vector3.one * 0.85f);

            BuildHeroPrefab(KestrelPrefab, "Hero_Ranger_Kestrel", KestrelFbx, kestrelAvatar, kestrelCtrl,
                BowPrefab, "hand_l",
                new Vector3(-0.050f, -0.020f, 0.005f),
                Quaternion.Euler(25f, 0f, 0f),
                Vector3.one * 0.90f);

            BuildHeroPrefab(GrisaPrefab, "Hero_Barbarian_Grisa", GrisaFbx, grisaAvatar, grisaCtrl,
                AxePrefab, "hand_r",
                new Vector3(-0.055f, -0.025f, 0.0f),
                Quaternion.LookRotation(new Vector3(0.0f, -0.95f, -0.30f).normalized, new Vector3(-0.55f, 0.30f, -0.78f).normalized),
                Vector3.one * 0.85f,
                180f);

            BuildHeroPrefab(FennickPrefab, "Hero_Bard_Fennick", FennickFbx, fennickAvatar, fennickCtrl,
                LutePrefab, "hand_l",
                new Vector3(0.035f, -0.025f, 0.015f),
                Quaternion.LookRotation(new Vector3(0.20f, -0.50f, 0.84f).normalized, new Vector3(0.55f, 0.20f, 0.81f).normalized),
                Vector3.one * 0.88f,
                180f);

            BuildHeroPrefab(WrenPrefab, "Hero_Druid_Wren", WrenFbx, wrenAvatar, wrenCtrl,
                StaffPrefab, "hand_l",
                new Vector3(0.055f, -0.045f, 0.025f),
                Quaternion.LookRotation(new Vector3(0.30f, 0.82f, -0.48f).normalized, new Vector3(-0.62f, 0.62f, -0.48f).normalized),
                Vector3.one * 0.80f,
                180f);

            BuildVesperPrefab(vesperAvatar, vesperCtrl);

            AssetDatabase.SaveAssets();
            Debug.Log("[HeroImportSetup] SetupAllHeroes completed cleanly.");
        }

        // Tome in the RIGHT hand: Spell_Simple_Shoot (Attack) opens and extends the left hand, which left the
        // book stuck to the back of the open palm. Values mirror the old hand_l grip across X.
        private static void BuildVesperPrefab(Avatar vesperAvatar, AnimatorController vesperCtrl)
        {
            BuildHeroPrefab(VesperPrefab, "Hero_Warlock_Vesper", VesperFbx, vesperAvatar, vesperCtrl,
                TomePrefab, "hand_r",
                new Vector3(-0.055f, -0.052f, 0.022f),
                Quaternion.LookRotation(new Vector3(-0.20f, 0.90f, -0.38f).normalized, new Vector3(0.75f, 0.35f, -0.56f).normalized),
                Vector3.one * 0.78f,
                180f);
        }

        /// <summary>Re-imports Vesper only (texture, material, FBX avatar) and rebuilds her prefab with the existing controller.</summary>
        public static void SetupVesper()
        {
            ConfigureTexture(VesperTex);
            Material matVesper = CreateOrUpdateHeroMaterial(VesperMat, "M_Warlock_Vesper", VesperTex);
            Avatar vesperAvatar = ConfigureHeroModel(VesperFbx, "M_Warlock_Vesper", matVesper);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(VesperCtrl);
            if (ctrl == null) throw new Exception("Missing controller " + VesperCtrl);
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            CollectClips(Ual1Fbx, clips);
            CollectClips(Ual2Fbx, clips);
            AnimationClip castClip = FindClip(clips, WarlockCastClip, "Spell_Simple_Shoot");
            var castState = ctrl.layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "CastSpell");
            if (castState == null || castClip == null) throw new Exception("Vesper CastSpell state or clip missing");
            castState.motion = castClip;
            EditorUtility.SetDirty(ctrl);
            Debug.Log($"[HeroImportSetup] Vesper CastSpell = {castClip.name}");
            BuildVesperPrefab(vesperAvatar, ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[HeroImportSetup] SetupVesper completed cleanly.");
        }

        /// <summary>Review shots for Vesper only (includes the CastSpell pose) into D:\Unity\_shots\2026-11-30_vesper_fix.</summary>
        public static void CaptureVesperShots()
        {
            CaptureShots(@"D:\Unity\_shots\2026-11-30_vesper_fix", () => CaptureHeroSet("Vesper", VesperPrefab, VesperCtrl, "Attack", "CastSpell", null));
        }

        public static void CaptureHeroReviewShots()
        {
            CaptureShots(ShotsDir, () =>
            {
                CaptureHeroSet("Maren", MarenPrefab, MarenCtrl, "Attack", "CastSpell", null);
                CaptureHeroSet("Kestrel", KestrelPrefab, KestrelCtrl, "Attack", "Idle", null);
                CaptureHeroSet("Grisa", GrisaPrefab, GrisaCtrl, "Attack", "CastSpell", null);
                CaptureHeroSet("Fennick", FennickPrefab, FennickCtrl, "Attack", "Idle", null);
                CaptureHeroSet("Wren", WrenPrefab, WrenCtrl, "Attack", "CastSpell", null);
                CaptureHeroSet("Vesper", VesperPrefab, VesperCtrl, "Attack", "CastSpell", null);
            });
        }

        private static Camera s_cam;
        private static string s_shotsDir = ShotsDir;

        private static void CaptureShots(string dir, Action body)
        {
            s_shotsDir = dir;
            Directory.CreateDirectory(dir);

            // Create clean lighting in active untitled scene (never saved!)
            var lightKeyGo = new GameObject("PreviewKey");
            var lKey = lightKeyGo.AddComponent<Light>();
            lKey.type = LightType.Directional; lKey.intensity = 1.6f; lKey.color = new Color(1f, 0.97f, 0.92f);
            lightKeyGo.transform.rotation = Quaternion.Euler(42f, 155f, 0f);

            var lightFillGo = new GameObject("PreviewFill");
            var lFill = lightFillGo.AddComponent<Light>();
            lFill.type = LightType.Directional; lFill.intensity = 0.7f; lFill.color = new Color(0.85f, 0.9f, 1f);
            lightFillGo.transform.rotation = Quaternion.Euler(30f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.52f);

            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.68f, 0.72f, 0.77f, 1f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;

            s_cam = cam;
            try
            {
                body();
            }
            finally
            {
                s_cam = null;
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(lightKeyGo);
                UnityEngine.Object.DestroyImmediate(lightFillGo);
            }
            Debug.Log("[HeroImportSetup] Review shots completed to " + dir);
        }

        private static void CaptureHeroSet(string label, string prefabPath, string ctrlPath, string combatState, string altState, Camera cam)
        {
            if (cam == null) cam = s_cam;
            string shotsDir = s_shotsDir;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (prefab == null || ctrl == null) throw new Exception("Missing prefab or controller for " + label);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;

            try
            {
                var anim = inst.GetComponentInChildren<Animator>();
                var states = ctrl.layers[0].stateMachine.states.ToDictionary(s => s.state.name, s => s.state.motion as AnimationClip);
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                    smr.updateWhenOffscreen = true;

                AnimationMode.StartAnimationMode();
                try
                {
                    // Sample Idle pose for turnaround + face close-up (models now face +Z forward)
                    if (states.TryGetValue("Idle", out var idleClip) && idleClip != null)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, idleClip, 0.1f);
                        AnimationMode.EndSampling();
                    }
                    RenderView(cam, new Vector3(0f, 0.90f, 0f), 180f, 8f, 3.6f, Path.Combine(shotsDir, $"Unity_{label}_front.png"), 900, 1100);
                    RenderView(cam, new Vector3(0f, 0.90f, 0f), 145f, 10f, 3.6f, Path.Combine(shotsDir, $"Unity_{label}_3quarter.png"), 900, 1100);
                    RenderView(cam, new Vector3(0f, 0.90f, 0f), 0f, 8f, 3.6f, Path.Combine(shotsDir, $"Unity_{label}_back.png"), 900, 1100);
                    RenderView(cam, new Vector3(0f, 1.56f, 0f), 165f, 5f, 1.15f, Path.Combine(shotsDir, $"Unity_{label}_face.png"), 900, 900);

                    // Sample Combat / Attack pose (peak frame) using fresh instance so EditMode skinning never stalls
                    if (states.TryGetValue(combatState, out var atkClip) && atkClip != null)
                    {
                        float t = atkClip.length * 0.45f;
                        Debug.Log($"[HeroImportSetup] Sampling {label} {combatState}: clip={atkClip.name}, isHuman={atkClip.isHumanMotion}, len={atkClip.length:F2}s");
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, atkClip, t);
                        AnimationMode.EndSampling();
                        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>())
                            smr.forceMatrixRecalculationPerRender = true;
                        RenderView(cam, new Vector3(0f, 0.92f, 0f), 215f, 10f, 3.5f, Path.Combine(shotsDir, $"Unity_{label}_combat.png"), 1000, 1100);
                    }

                    // Sample Walk / Alt pose
                    if (states.TryGetValue("Walk", out var walkClip) && walkClip != null)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, walkClip, walkClip.length * 0.35f);
                        AnimationMode.EndSampling();
                        RenderView(cam, new Vector3(0f, 0.90f, 0f), 145f, 10f, 3.6f, Path.Combine(shotsDir, $"Unity_{label}_walk.png"), 900, 1100);
                        // Second walk phase (other leg forward) for the long-coat heroes
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, walkClip, walkClip.length * 0.85f);
                        AnimationMode.EndSampling();
                        RenderView(cam, new Vector3(0f, 0.90f, 0f), 215f, 10f, 3.6f, Path.Combine(shotsDir, $"Unity_{label}_walk2.png"), 900, 1100);
                    }

                    // Sample the alternate combat state (CastSpell) when it differs from Idle
                    if (altState != "Idle" && states.TryGetValue(altState, out var altClip) && altClip != null)
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, altClip, altClip.length * 0.45f);
                        AnimationMode.EndSampling();
                        RenderView(cam, new Vector3(0f, 0.92f, 0f), 150f, 10f, 3.5f, Path.Combine(shotsDir, $"Unity_{label}_cast.png"), 1000, 1100);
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

        private static Material CreateOrUpdateHeroMaterial(string matPath, string matName, string texPath)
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
            mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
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

        private static void ConfigurePropPrefab(string fbxPath, string matSlotName, Material mat, string prefabPath, string propName)
        {
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null) throw new Exception("Missing prop FBX: " + fbxPath);
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matSlotName), mat);
            mi.SaveAndReimport();

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null) throw new Exception("Failed to load prop FBX: " + fbxPath);
            var root = new GameObject(propName);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
            inst.name = "Model";
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void ConfigureAnimFbx(string fbxPath, Avatar sourceAvatar, HashSet<string> loopNames)
        {
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (mi == null) throw new Exception("Missing anim FBX: " + fbxPath);

            mi.animationType = ModelImporterAnimationType.Human;
            if (sourceAvatar != null)
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = sourceAvatar;
            }
            else
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }
            mi.importAnimation = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;

            // Configure default clips first so clipAnimations populates cleanly
            mi.SaveAndReimport();

            var defs = mi.defaultClipAnimations;
            if (defs != null && defs.Length > 0)
            {
                for (int i = 0; i < defs.Length; i++)
                {
                    var d = defs[i];
                    // Strip armature prefix like "Armature|" if present
                    string cleanName = d.name.Contains("|") ? d.name.Split('|').Last() : d.name;
                    if (fbxPath == KestrelBowFbx) cleanName = "Ranger_BowShoot";
                    if (fbxPath == FennickPlayFbx) cleanName = "Bard_PlayLute";
                    d.name = cleanName;
                    bool isLoop = loopNames.Contains(cleanName) || cleanName.EndsWith("_Loop", StringComparison.OrdinalIgnoreCase);
                    d.loopTime = isLoop;
                    d.loopPose = isLoop;
                    d.lockRootRotation = true;
                    d.lockRootHeightY = true;
                    d.lockRootPositionXZ = true;
                    d.keepOriginalOrientation = true;
                    d.keepOriginalPositionY = true;
                    d.keepOriginalPositionXZ = true;
                    defs[i] = d;
                }
                mi.clipAnimations = defs;
                mi.SaveAndReimport();
            }

            if (sourceAvatar == null)
            {
                var av = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Avatar>().FirstOrDefault();
                if (av == null || !av.isValid || !av.isHuman)
                    throw new Exception($"Invalid Humanoid avatar on UAL FBX {fbxPath}");
            }
        }

        private static void CollectClips(string fbxPath, Dictionary<string, AnimationClip> outClips)
        {
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>())
            {
                if (c.name.StartsWith("__preview__")) continue;
                if (!outClips.ContainsKey(c.name)) outClips[c.name] = c;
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

            // Locomotion transitions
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

            // Action triggers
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

        private static void BuildHeroPrefab(
            string prefabPath, string rootName, string fbxPath, Avatar avatar, AnimatorController ctrl,
            string weaponPrefabPath, string mountBoneName, Vector3 worldHandOffset, Quaternion worldWeaponRot, Vector3 weaponLocalScale,
            float modelYawDeg = 180f)
        {
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null) throw new Exception("Missing FBX asset: " + fbxPath);

            var root = new GameObject(rootName);
            root.tag = "Player";

            var visuals = new GameObject("Visuals");
            visuals.transform.SetParent(root.transform, false);

            var modelInst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, visuals.transform);
            modelInst.name = Path.GetFileNameWithoutExtension(fbxPath);
            // Align hero model facing +Z forward in Unity
            modelInst.transform.localEulerAngles = new Vector3(0f, modelYawDeg, 0f);

            var anim = modelInst.GetComponent<Animator>();
            if (anim == null) anim = modelInst.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Mount AssetLibrary weapon onto hand bone using world-space T-pose alignment
            var weaponAsset = AssetDatabase.LoadAssetAtPath<GameObject>(weaponPrefabPath);
            if (weaponAsset != null)
            {
                Transform bone = FindChildRecursive(modelInst.transform, mountBoneName);
                if (bone == null) Debug.LogWarning($"[HeroImportSetup] Bone '{mountBoneName}' not found on {rootName}");
                else
                {
                    var wInst = (GameObject)PrefabUtility.InstantiatePrefab(weaponAsset, bone);
                    wInst.name = Path.GetFileNameWithoutExtension(weaponPrefabPath);
                    wInst.transform.position = bone.position + worldHandOffset;
                    wInst.transform.rotation = worldWeaponRot;
                    Vector3 bs = bone.lossyScale;
                    wInst.transform.localScale = new Vector3(
                        Mathf.Abs(bs.x) > 1e-4f ? weaponLocalScale.x / bs.x : weaponLocalScale.x,
                        Mathf.Abs(bs.y) > 1e-4f ? weaponLocalScale.y / bs.y : weaponLocalScale.y,
                        Mathf.Abs(bs.z) > 1e-4f ? weaponLocalScale.z / bs.z : weaponLocalScale.z);
                    Debug.Log($"[HeroImportSetup] Mounted {wInst.name} on {rootName}/{mountBoneName}: boneLossyScale={bs}, worldHand={bone.position}");
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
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
