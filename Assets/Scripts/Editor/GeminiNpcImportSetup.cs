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
    /// Isolated importer, target-prefab visual swapper, and URP screenshot renderer for Gemini's 16 NPCs.
    /// Does not modify Claude's NpcImportSetup.cs, NPC_SharedKit, or any scene files.
    /// </summary>
    public static class GeminiNpcImportSetup
    {
        public const string Root = "Assets/Characters/NPC_UBC";
        public const string AnimatorsDir = "Assets/Characters/Animators/NPC_UBC";
        public const string ShotsDir = @"D:\Unity\_shots\2026-11-30_npc-gemini";
        private const string Ual1 = "Assets/Characters/Animations/UAL/UAL1_Standard.fbx";
        private const string Ual2 = "Assets/Characters/Animations/UAL/UAL2_Standard.fbx";

        public class PropMount
        {
            public string PrefabPath;
            public string BoneName = "hand_r";
            public Vector3 LocalPos;
            public Vector3 LocalEuler;
            public float Scale = 1f;
        }

        public class Entry
        {
            public string Name;
            public string TargetPrefab;
            public float TargetWorldHeight; // 0 = auto-match old target prefab visual height
            public float ModelYawOffset = 180f; // Blender -Y -> Unity +Z (180 for UAL; 0 for Tavern_Patrons clips)
            public bool PreserveTargetController;
            public string[] Idle = { "Idle_Loop" };
            public string[] Walk = { "Walk_Loop" };
            public string[] Run = { "Jog_Fwd_Loop", "Walk_Loop" };
            public string[] Attack = { "Punch_Cross", "Melee_Hook", "Sword_Attack" };
            public string[] Cast = { "Spell_Simple_Shoot", "Spell_Simple_Idle_Loop" };
            public string[] Hit = { "Hit_Chest", "Hit_Head" };
            public string[] Die = { "Death01" };
            public string[] Victory = { "Idle_Talking_Loop", "Interact" };
            public PropMount[] Props = Array.Empty<PropMount>();
            public bool HasGrinVariant;

            public string Dir => Root + "/" + Name;
            public string Fbx => Dir + "/" + Name + ".fbx";
            public string Tex => Dir + "/" + Name + "_Atlas.png";
            public string GrinTex => Dir + "/" + Name + "_Grin_Atlas.png";
            public string Mat => Dir + "/M_NPC_" + Name + ".mat";
            public string GrinMat => Dir + "/M_NPC_" + Name + "_Grin.mat";
            public string Ctrl => AnimatorsDir + "/NPC_" + Name + "_Animator.controller";
            public string Prefab => Dir + "/NPC_" + Name + ".prefab";
        }

        public static readonly List<Entry> Entries = new List<Entry>
        {
            new Entry
            {
                Name = "PrisonerA",
                TargetPrefab = "Assets/PREFABS/Characters/NewZones/Visual_PrisonerA.prefab",
                TargetWorldHeight = 2.40f,
                Idle = new[] { "Idle_Loop" },
            },
            new Entry
            {
                Name = "PrisonerB",
                TargetPrefab = "Assets/PREFABS/Characters/NewZones/Visual_PrisonerB.prefab",
                TargetWorldHeight = 2.30f,
            },
            new Entry
            {
                Name = "PatronFarmer",
                TargetPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Farmer.prefab",
                TargetWorldHeight = 3.0f,
                ModelYawOffset = 0f,
                PreserveTargetController = true,
            },
            new Entry
            {
                Name = "PatronElder",
                TargetPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Elder.prefab",
                TargetWorldHeight = 2.9f,
                ModelYawOffset = 0f,
                PreserveTargetController = true,
            },
            new Entry
            {
                Name = "PatronSellsword",
                TargetPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Sellsword.prefab",
                TargetWorldHeight = 3.1f,
                ModelYawOffset = 0f,
                PreserveTargetController = true,
                Props = new[]
                {
                    new PropMount
                    {
                        PrefabPath = "Assets/PREFABS/AssetLibrary/Swords/Sword_01_Longsword.prefab",
                        BoneName = "spine_03",
                        LocalPos = new Vector3(0.115f, 0.24f, -0.145f),
                        LocalEuler = new Vector3(6f, 0f, 152f),
                        Scale = 0.85f,
                    }
                },
            },
            new Entry
            {
                Name = "PatronLass",
                TargetPrefab = "Assets/PREFABS/NPCs/Tavern/Patron_Lass.prefab",
                TargetWorldHeight = 2.8f,
                ModelYawOffset = 0f,
                PreserveTargetController = true,
            },
            new Entry
            {
                Name = "Baldur",
                TargetPrefab = "Assets/PREFABS/NPCs/NPC_Baldur_Smith.prefab",
                TargetWorldHeight = 2.85f,
                ModelYawOffset = 0f,
                PreserveTargetController = true,
                Props = new[]
                {
                    new PropMount
                    {
                        PrefabPath = "Assets/PREFABS/AssetLibrary/Hammers/Hammer_06_IronMallet.prefab",
                        BoneName = "hand_r",
                        LocalPos = new Vector3(-0.04f, 0.08f, 0.02f),
                        LocalEuler = new Vector3(0f, 90f, 90f),
                        Scale = 0.72f,
                    }
                },
            },
            new Entry
            {
                Name = "Barnaby",
                TargetPrefab = "Assets/PREFABS/NPCs/NPC_Barnaby_3dmodel.prefab",
                TargetWorldHeight = 2.65f,
                PreserveTargetController = false,
            },
            new Entry
            {
                Name = "Othelia",
                TargetPrefab = "Assets/PREFABS/NPCs/NPC_Othelia_3dmodel.prefab",
                TargetWorldHeight = 2.60f,
                PreserveTargetController = false,
            },
            new Entry
            {
                Name = "Mirabel",
                TargetPrefab = "Assets/PREFABS/NPCs/NPC_Mirabel_3dmodel.prefab",
                TargetWorldHeight = 2.65f,
                PreserveTargetController = false,
            },
            new Entry
            {
                Name = "Tilda",
                TargetPrefab = "Assets/Resources/VargraveCharacters/Visual_Tilda.prefab",
                TargetWorldHeight = 2.30f,
            },
            new Entry
            {
                Name = "GrannyBramble",
                TargetPrefab = "Assets/PREFABS/Characters/NewZones/Visual_GrannyBramble.prefab",
                TargetWorldHeight = 2.40f,
            },
            new Entry
            {
                Name = "Elowen",
                TargetPrefab = "Assets/PREFABS/Characters/NewZones/Visual_Elowen.prefab",
                TargetWorldHeight = 2.45f,
            },
            new Entry
            {
                Name = "ElfWaitress",
                TargetPrefab = "Assets/PREFABS/NPCs/NPC_Elf_Waitress.prefab",
                TargetWorldHeight = 2.95f,
                ModelYawOffset = 0f,
                PreserveTargetController = true,
            },
            new Entry
            {
                Name = "BlondeElf",
                TargetPrefab = "Assets/Characters/BlondeElf/BlondeElf.prefab",
                PreserveTargetController = true,
                HasGrinVariant = true,
            },
            new Entry
            {
                Name = "MirrorTwin",
                TargetPrefab = "Assets/Characters/MirrorTwin/MirrorTwin.prefab",
                PreserveTargetController = true,
                HasGrinVariant = true,
            },
        };

        private static object CallHero(string name, params object[] args)
        {
            var m = typeof(HeroImportSetup).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
            if (m == null) throw new MissingMethodException("HeroImportSetup." + name);
            return m.Invoke(null, args);
        }

        public static void SetupFromArgs()
        {
            var a = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(a, "-npc");
            if (idx < 0 || idx + 1 >= a.Length) throw new ArgumentException("-npc <Name[,Name2,...]> missing");
            bool skipShots = Array.IndexOf(a, "-noshots") >= 0;
            string[] names = a[idx + 1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            foreach (string raw in names)
            {
                SetupOne(raw.Trim(), !skipShots, refreshFirst: false);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        }

        public static void SetupOne(string name, bool captureShots = true, bool refreshFirst = true)
        {
            var e = Entries.FirstOrDefault(x => x.Name == name) ?? throw new ArgumentException("Unknown Gemini NPC: " + name);
            if (refreshFirst) AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            if (e.Name == "BlondeElf")
            {
                SetupBlondeElf(e, captureShots);
                return;
            }
            if (e.Name == "MirrorTwin")
            {
                SetupMirrorTwin(e, captureShots);
                return;
            }

            if (!File.Exists(e.Fbx)) throw new FileNotFoundException("Missing FBX: " + e.Fbx);
            if (!File.Exists(e.Tex)) throw new FileNotFoundException("Missing Atlas: " + e.Tex);

            if (!AssetDatabase.IsValidFolder(AnimatorsDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Characters/Animators"))
                    AssetDatabase.CreateFolder("Assets/Characters", "Animators");
                AssetDatabase.CreateFolder("Assets/Characters/Animators", "NPC_UBC");
            }

            CallHero("ConfigureTexture", e.Tex);
            var mat = (Material)CallHero("CreateOrUpdateHeroMaterial", e.Mat, "M_NPC_" + e.Name, e.Tex);
            if (e.HasGrinVariant && File.Exists(e.GrinTex))
            {
                CallHero("ConfigureTexture", e.GrinTex);
                CallHero("CreateOrUpdateHeroMaterial", e.GrinMat, "M_NPC_" + e.Name + "_Grin", e.GrinTex);
            }

            var avatar = (Avatar)CallHero("ConfigureHeroModel", e.Fbx, "M_NPC_" + e.Name, mat);
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            CallHero("CollectClips", Ual1, clips);
            CallHero("CollectClips", Ual2, clips);
            AnimationClip F(string[] names) => (AnimationClip)CallHero("FindClip", clips, names);
            var ctrl = (AnimatorController)CallHero(
                "BuildHeroController",
                e.Ctrl,
                F(e.Idle), F(e.Walk), F(e.Run), F(e.Attack), F(e.Cast), F(e.Hit), F(e.Die), F(e.Victory), F(e.Victory));

            BuildStandalonePrefab(e, avatar, ctrl, mat);
            if (!string.IsNullOrEmpty(e.TargetPrefab) && File.Exists(e.TargetPrefab))
            {
                SwapIntoTargetPrefab(e, avatar, ctrl, mat);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            if (captureShots)
            {
                CaptureComparisonShots(e);
            }
            Debug.Log($"[GeminiNpcImportSetup] Completed {e.Name}");
        }

        private static void SetupBlondeElf(Entry e, bool captureShots)
        {
            const string fbxPath = "Assets/Characters/BlondeElf/BlondeElf.fbx";
            const string texPath = "Assets/Characters/BlondeElf/BlondeElf_BaseColor.png";
            const string grinTexPath = "Assets/Characters/BlondeElf/BlondeElf_BaseColor_Grin.png";
            const string matPath = "Assets/Characters/Materials/M_BlondeElf.mat";
            const string grinMatPath = "Assets/Characters/Materials/M_BlondeElf_Grin.mat";
            if (!File.Exists(fbxPath)) throw new FileNotFoundException("Missing FBX: " + fbxPath);

            CallHero("ConfigureTexture", texPath);
            CallHero("ConfigureTexture", grinTexPath);
            var mat = (Material)CallHero("CreateOrUpdateHeroMaterial", matPath, "M_BlondeElf", texPath);
            CallHero("CreateOrUpdateHeroMaterial", grinMatPath, "M_BlondeElf_Grin", grinTexPath);
            var preMi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (preMi != null)
            {
                preMi.humanDescription = new HumanDescription();
                preMi.SaveAndReimport();
            }
            var avatar = (Avatar)CallHero("ConfigureHeroModel", fbxPath, "M_BlondeElf", mat);

            var targetRoot = PrefabUtility.LoadPrefabContents(e.TargetPrefab);
            try
            {
                var anim = targetRoot.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.avatar = avatar;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
                ApplyMatAndSkinnedSettings(targetRoot, mat);
                PrefabUtility.SaveAsPrefabAsset(targetRoot, e.TargetPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(targetRoot);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            if (captureShots) CaptureComparisonShots(e);
            Debug.Log("[GeminiNpcImportSetup] Completed BlondeElf");
        }

        private static void SetupMirrorTwin(Entry e, bool captureShots)
        {
            const string fbxPath = MirrorTwinSetup.ModelPath;
            const string texPath = MirrorTwinSetup.TexturePath;
            const string grinTexPath = MirrorTwinSetup.GrinTexturePath;
            const string skirtTexPath = MirrorTwinSetup.SkirtTexturePath;
            const string matPath = MirrorTwinSetup.MaterialFolder + "/M_MirrorTwin.mat";
            const string grinMatPath = MirrorTwinSetup.MaterialFolder + "/M_MirrorTwin_Grin.mat";
            const string clothMatPath = MirrorTwinSetup.MaterialFolder + "/M_Twin_Cloth.mat";
            if (!File.Exists(fbxPath)) throw new FileNotFoundException("Missing FBX: " + fbxPath);

            CallHero("ConfigureTexture", texPath);
            CallHero("ConfigureTexture", grinTexPath);
            if (File.Exists(skirtTexPath)) CallHero("ConfigureTexture", skirtTexPath);
            var mat = (Material)CallHero("CreateOrUpdateHeroMaterial", matPath, "M_MirrorTwin", texPath);
            CallHero("CreateOrUpdateHeroMaterial", grinMatPath, "M_MirrorTwin_Grin", grinTexPath);
            var clothMat = (Material)CallHero("CreateOrUpdateHeroMaterial", clothMatPath, "M_Twin_Cloth", File.Exists(skirtTexPath) ? skirtTexPath : texPath);
            var preMi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (preMi != null)
            {
                preMi.humanDescription = new HumanDescription();
                preMi.SaveAndReimport();
            }
            var avatar = (Avatar)CallHero("ConfigureHeroModel", fbxPath, "M_MirrorTwin", mat);

            // Bind MirrorTwin's Prefab Model cleanly (keeping SkirtSway + TridentLightning + controller)
            var targetRoot = PrefabUtility.LoadPrefabContents(e.TargetPrefab);
            try
            {
                var model = targetRoot.transform.Find("Model")?.gameObject;
                if (model != null)
                {
                    foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sharedMaterial = r.name == "Twin_Skirt" ? clothMat : mat;
                        if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                        if (r.name == "Twin_Trident") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    }
                    var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                    anim.avatar = avatar;
                    anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(MirrorTwinSetup.ControllerPath);
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                    var sway = targetRoot.GetComponent<CastleOfTheD20.World.SkirtSway>();
                    if (sway != null) sway.Animator = anim;

                    var head = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Trident_Head");
                    var lightning = targetRoot.GetComponentInChildren<CastleOfTheD20.World.TridentLightning>(true);
                    if (lightning != null && head != null)
                    {
                        lightning.Head = head;
                        var lightComp = targetRoot.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.name == "Trident_Light");
                        if (lightComp != null && lightComp.transform.parent != head)
                        {
                            lightComp.transform.SetParent(head, false);
                            lightComp.transform.localPosition = Vector3.zero;
                        }
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(targetRoot, e.TargetPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(targetRoot);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            if (captureShots) CaptureComparisonShots(e);
            Debug.Log("[GeminiNpcImportSetup] Completed MirrorTwin");
        }

        private static void BuildStandalonePrefab(Entry e, Avatar avatar, AnimatorController ctrl, Material mat)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(e.Fbx);
            var root = new GameObject("NPC_" + e.Name);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
                model.name = e.Name;
                model.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
                ApplyMatAndSkinnedSettings(model, mat);

                var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
                anim.avatar = avatar;
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                MountProps(model, e);
                PrefabUtility.SaveAsPrefabAsset(root, e.Prefab);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void SwapIntoTargetPrefab(Entry e, Avatar avatar, AnimatorController ctrl, Material mat)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(e.Fbx);
            var targetRoot = PrefabUtility.LoadPrefabContents(e.TargetPrefab);
            try
            {
                // Measure old visual bounds height before replacing
                float desiredHeight = e.TargetWorldHeight;
                if (desiredHeight <= 0.01f)
                {
                    Bounds oldB = ComputeWorldBounds(targetRoot);
                    desiredHeight = oldB.size.y > 0.25f ? oldB.size.y : 2.0f;
                }

                // Determine visual container ("Visuals" child if it exists, otherwise root)
                Transform visualsParent = targetRoot.transform.Find("Visuals") ?? targetRoot.transform;
                Animator rootAnim = targetRoot.GetComponent<Animator>();
                RuntimeAnimatorController savedTargetCtrl = targetRoot.GetComponentInChildren<Animator>(true)?.runtimeAnimatorController;

                // Capture Mesh + Material of Tray_Beer / Tray_Bread (on ElfWaitress) without restructuring nested PrefabInstance
                var savedTrays = new List<(string name, Mesh mesh, Material[] mats, string bone, Vector3 worldScale)>();
                if (e.Name == "ElfWaitress")
                {
                    foreach (string trayName in new[] { "Tray_Beer", "Tray_Bread" })
                    {
                        var mr = targetRoot.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == trayName);
                        var mf = mr != null ? mr.GetComponent<MeshFilter>() : null;
                        if (mr != null && mf != null && mf.sharedMesh != null)
                        {
                            Vector3 ws = mr.transform.lossyScale;
                            string bname = trayName == "Tray_Beer" ? "hand_l" : "hand_r";
                            savedTrays.Add((trayName, mf.sharedMesh, mr.sharedMaterials, bname, ws));
                        }
                    }
                }

                // Destroy old visual children under visualsParent (leaving non-visual sibling components untouched when parent is root)
                var toRemove = new List<GameObject>();
                for (int i = 0; i < visualsParent.childCount; i++)
                {
                    var child = visualsParent.GetChild(i);
                    if (child.name == "Visuals") continue;
                    // Remove only visual subtrees (has Renderer, Animator, or SkinnedMesh/armature bones)
                    if (child.GetComponentInChildren<Renderer>(true) != null ||
                        child.GetComponentInChildren<Animator>(true) != null ||
                        child.name.Contains("Model") ||
                        child.name.Contains(e.Name))
                    {
                        toRemove.Add(child.gameObject);
                    }
                }
                foreach (var go in toRemove)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }

                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, visualsParent);
                model.name = e.Name;
                model.transform.localRotation = Quaternion.Euler(0f, e.ModelYawOffset, 0f);
                model.transform.localPosition = Vector3.zero;
                model.transform.localScale = Vector3.one;
                ApplyMatAndSkinnedSettings(model, mat);

                // Scale uniformly so world height equals desiredHeight, and seat minY cleanly at y=0
                Bounds newB = ComputeWorldBounds(model);
                float rawH = newB.size.y > 0.1f ? newB.size.y : 1.8f;
                float scale = desiredHeight / rawH;
                model.transform.localScale = Vector3.one * scale;
                Bounds scaledB = ComputeWorldBounds(model);
                model.transform.localPosition = new Vector3(0f, -scaledB.min.y, 0f);

                Animator childAnim = model.GetComponent<Animator>();
                if (rootAnim != null)
                {
                    rootAnim.avatar = avatar;
                    if (!e.PreserveTargetController || rootAnim.runtimeAnimatorController == null)
                        rootAnim.runtimeAnimatorController = ctrl;
                    rootAnim.applyRootMotion = false;
                    rootAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    if (childAnim != null) UnityEngine.Object.DestroyImmediate(childAnim);
                }
                else
                {
                    if (childAnim == null) childAnim = model.AddComponent<Animator>();
                    childAnim.avatar = avatar;
                    if (!e.PreserveTargetController || childAnim.runtimeAnimatorController == null)
                    {
                        if (e.PreserveTargetController && savedTargetCtrl != null)
                        {
                            childAnim.runtimeAnimatorController = savedTargetCtrl;
                        }
                        else if (e.PreserveTargetController && e.TargetPrefab.Contains("/Tavern/"))
                        {
                            var tavernCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                                "Assets/Characters/Animators/NPC_Tavern_Patron_Animator.controller");
                            childAnim.runtimeAnimatorController = tavernCtrl != null ? tavernCtrl : ctrl;
                        }
                        else
                        {
                            childAnim.runtimeAnimatorController = ctrl;
                        }
                    }
                    childAnim.applyRootMotion = false;
                    childAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }

                MountProps(model, e);

                foreach (var (tName, tMesh, tMats, boneName, worldScale) in savedTrays)
                {
                    var bone = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == boneName);
                    if (bone != null)
                    {
                        var trayGo = new GameObject(tName);
                        trayGo.transform.SetParent(bone, false);
                        trayGo.transform.localPosition = new Vector3(0.02f, 0.04f, 0.01f);
                        trayGo.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);
                        Vector3 bs = bone.lossyScale;
                        trayGo.transform.localScale = new Vector3(
                            worldScale.x / Mathf.Max(1e-4f, Mathf.Abs(bs.x)),
                            worldScale.y / Mathf.Max(1e-4f, Mathf.Abs(bs.y)),
                            worldScale.z / Mathf.Max(1e-4f, Mathf.Abs(bs.z)));
                        trayGo.AddComponent<MeshFilter>().sharedMesh = tMesh;
                        trayGo.AddComponent<MeshRenderer>().sharedMaterials = tMats;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(targetRoot, e.TargetPrefab);
                Debug.Log($"[GeminiNpcImportSetup] Swapped visual into {e.TargetPrefab} (desiredH={desiredHeight:F2}m, rawH={rawH:F2}m, scale={scale:F3})");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(targetRoot);
            }
        }

        private static void ApplyMatAndSkinnedSettings(GameObject model, Material mat)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                }
            }
        }

        private static void MountProps(GameObject model, Entry e)
        {
            if (e.Props == null) return;
            foreach (var p in e.Props)
            {
                var propAsset = AssetDatabase.LoadAssetAtPath<GameObject>(p.PrefabPath);
                var bone = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == p.BoneName);
                if (propAsset == null || bone == null)
                {
                    Debug.LogWarning($"[GeminiNpcImportSetup] {e.Name}: prop or bone missing ({p.PrefabPath}, {p.BoneName})");
                    continue;
                }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(propAsset, bone);
                inst.name = Path.GetFileNameWithoutExtension(p.PrefabPath);
                inst.transform.localPosition = p.LocalPos;
                inst.transform.localEulerAngles = p.LocalEuler;
                Vector3 bs = bone.lossyScale;
                inst.transform.localScale = new Vector3(
                    p.Scale / Mathf.Max(1e-4f, Mathf.Abs(bs.x)),
                    p.Scale / Mathf.Max(1e-4f, Mathf.Abs(bs.y)),
                    p.Scale / Mathf.Max(1e-4f, Mathf.Abs(bs.z)));
            }
        }

        private static Bounds ComputeWorldBounds(GameObject root)
        {
            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        public static void CaptureComparisonShots(Entry e)
        {
            Directory.CreateDirectory(ShotsDir);
            string prefabPath = (!string.IsNullOrEmpty(e.TargetPrefab) && File.Exists(e.TargetPrefab)) ? e.TargetPrefab : e.Prefab;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return;

            var keyGo = new GameObject("GKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.65f; key.color = new Color(1f, 0.97f, 0.92f);
            keyGo.transform.rotation = Quaternion.Euler(42f, 155f, 0f);

            var fillGo = new GameObject("GFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.75f; fill.color = new Color(0.85f, 0.90f, 1f);
            fillGo.transform.rotation = Quaternion.Euler(28f, -35f, 0f);

            var prevAmbientMode = RenderSettings.ambientMode;
            var prevAmbient = RenderSettings.ambientLight;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.49f, 0.54f);

            var camGo = new GameObject("GNpcCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.66f, 0.70f, 0.76f, 1f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;

            try
            {
                var anim = inst.GetComponentInChildren<Animator>();
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = true;
                    smr.forceMatrixRecalculationPerRender = true;
                }

                AnimationClip sampleClip = null;
                if (anim != null && anim.runtimeAnimatorController is AnimatorController ac)
                {
                    var states = ac.layers[0].stateMachine.states;
                    var idle = states.FirstOrDefault(s =>
                        s.state.name.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
                        s.state.name.Equals("Stand_Idle", StringComparison.OrdinalIgnoreCase) ||
                        s.state.name.Equals("Sit_Idle", StringComparison.OrdinalIgnoreCase));
                    sampleClip = (idle.state != null ? idle.state.motion : states.FirstOrDefault().state?.motion) as AnimationClip;
                }

                if (anim != null && sampleClip != null)
                {
                    AnimationMode.StartAnimationMode();
                    try
                    {
                        AnimationMode.BeginSampling();
                        AnimationMode.SampleAnimationClip(anim.gameObject, sampleClip, 0.1f);
                        AnimationMode.EndSampling();
                        RenderAllViews(cam, inst, e.Name);
                    }
                    finally
                    {
                        AnimationMode.StopAnimationMode();
                    }
                }
                else
                {
                    RenderAllViews(cam, inst, e.Name);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inst);
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(keyGo);
                UnityEngine.Object.DestroyImmediate(fillGo);
                RenderSettings.ambientMode = prevAmbientMode;
                RenderSettings.ambientLight = prevAmbient;
            }
        }

        private static void RenderAllViews(Camera cam, GameObject inst, string name)
        {
            Bounds b = ComputeWorldBounds(inst);
            float h = Mathf.Max(1.0f, b.size.y);
            Vector3 mid = b.center;
            float dist = h * 2.15f;

            RenderView(cam, mid, 180f, 8f, dist, Path.Combine(ShotsDir, $"unity_{name}_front.png"), 768, 960);
            RenderView(cam, mid, 90f, 8f, dist, Path.Combine(ShotsDir, $"unity_{name}_side.png"), 768, 960);
            RenderView(cam, mid, 0f, 8f, dist, Path.Combine(ShotsDir, $"unity_{name}_back.png"), 768, 960);
            // Typical isometric/top-down BG3-style gameplay angle
            RenderView(cam, mid, 155f, 36f, dist * 1.45f, Path.Combine(ShotsDir, $"unity_{name}_gamecam.png"), 900, 900);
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
    }
}
