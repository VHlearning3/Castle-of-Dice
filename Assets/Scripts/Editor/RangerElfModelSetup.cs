using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Ranger elf (2026-12-07: Tripo sculpt baked high to low on the UBC Superhero_Female skeleton, own strung bow) dropped in over
    /// Kestrel Thornwood's files: <c>Ranger_Kestrel.fbx</c> keeps its GUID, rig name (Kestrel_Rig) and material slot,
    /// so <c>PlayerHero</c> (Ranger_Model) and <c>Hero_Ranger_Kestrel</c> keep every reference, also the bow in the hand.
    /// This re-reads the Humanoid mapping from the new skeleton (the old description belonged to the old body) and gives
    /// the material the baked normal map. Not a menu builder: batch
    /// <c>-executeMethod CastleOfTheD20.Editor.RangerElfModelSetup.Setup</c>. Safe to rerun.
    /// Source: D:\Claude blender work\Standard templates 3d\Claude Ranger Elf model (tripo/scripts/x1_unity_export.py).
    /// </summary>
    public static class RangerElfModelSetup
    {
        public const string Dir = "Assets/Characters/Heroes/Ranger_Kestrel";
        public const string Fbx = Dir + "/Ranger_Kestrel.fbx";
        public const string Tex = Dir + "/Kestrel_Atlas_2k.png";
        public const string Nrm = Dir + "/Kestrel_Normal_2k.png";
        public const string Mat = Dir + "/M_Ranger_Kestrel.mat";
        public const string HeroPrefab = "Assets/PREFABS/Players/Hero_Ranger_Kestrel.prefab";
        public const string BowFbx = Dir + "/Kestrel_Bow.fbx";
        public const string BowPrefab = Dir + "/Kestrel_Bow.prefab";
        public const string StringMat = Dir + "/M_Kestrel_BowString.mat";
        public const string ShootFbx = Dir + "/Ranger_BowShoot.fbx";
        public const string Controller = "Assets/Characters/Animators/Hero_Ranger_Kestrel_Animator.controller";

        private static object Call(string name, params object[] args)
        {
            var m = typeof(HeroImportSetup).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
            if (m == null) throw new MissingMethodException("HeroImportSetup." + name);
            return m.Invoke(null, args);
        }

        /// <summary>
        /// The bow shot (Blender action Ranger_BowShoot, a1_bowshoot.py): same file, GUID and clip id as before. The clip
        /// uses the model's own avatar and carries the BowDraw curve the string follows (0 loose, 1 in the fingers from
        /// the moment she takes the string to the release); the controller gets the float parameter of that name.
        /// </summary>
        public static void SetupShootClip()
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Avatar>().First();
            var mi = AssetImporter.GetAtPath(ShootFbx) as ModelImporter;
            if (mi == null) throw new Exception("Missing FBX: " + ShootFbx);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            mi.sourceAvatar = avatar;
            mi.importAnimation = true;
            ModelImporterClipAnimation[] clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0) clips = mi.defaultClipAnimations;
            if (clips.Length != 1) throw new Exception("Expected one take in " + ShootFbx + ", found " + clips.Length);
            ModelImporterClipAnimation c = clips[0];
            c.name = "Ranger_BowShoot"; c.firstFrame = 1; c.lastFrame = 40; c.loopTime = false;
            // the Blender rig faces -Y, which arrives in Unity as facing -Z; the library clips face +Z
            c.keepOriginalOrientation = true; c.rotationOffset = 180f; c.lockRootRotation = true;
            c.lockRootHeightY = true; c.keepOriginalPositionY = true; c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
            // frames 1..40: string taken at 9, released between 24 and 25 (normalized time = (frame - 1) / 39)
            var k = new[]
            {
                new Keyframe(0f, 0f), new Keyframe(7f / 39f, 0f), new Keyframe(8.5f / 39f, 1f), new Keyframe(23f / 39f, 1f),
                new Keyframe(23.6f / 39f, 0f), new Keyframe(1f, 0f),
            };
            var curve = new AnimationCurve(k);
            for (int i = 0; i < k.Length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            c.curves = new[] { new ClipAnimationInfoCurve { name = CastleOfTheD20.Combat.BowString.DrawParameter, curve = curve } };
            mi.clipAnimations = new[] { c };
            mi.SaveAndReimport();

            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(Controller);
            if (ctrl == null) throw new Exception("Missing controller: " + Controller);
            if (!ctrl.parameters.Any(p => p.name == CastleOfTheD20.Combat.BowString.DrawParameter))
                ctrl.AddParameter(CastleOfTheD20.Combat.BowString.DrawParameter, AnimatorControllerParameterType.Float);
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(ShootFbx).OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview__"));
            var st = ctrl.layers[0].stateMachine.states.First(x => x.state.name == "Attack").state;
            Debug.Log($"[RangerElfModelSetup] shoot clip {clip.name} length {clip.length:0.000} human {clip.isHumanMotion} " +
                      $"attack state uses it: {st.motion == clip} curves: {AnimationUtility.GetCurveBindings(clip).Count(b => b.propertyName == CastleOfTheD20.Combat.BowString.DrawParameter)}");
            if (st.motion != clip) throw new Exception("The Attack state lost the shoot clip.");
        }

        public static void Setup()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            Call("ConfigureTexture", Tex);

            var ti = AssetImporter.GetAtPath(Nrm) as TextureImporter;
            if (ti == null) throw new Exception("Missing texture: " + Nrm);
            ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();

            var mat = (Material)Call("CreateOrUpdateHeroMaterial", Mat, "M_Ranger_Kestrel", Tex);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(Nrm);
            if (n == null) throw new Exception("Failed to load normal map: " + Nrm);
            mat.SetTexture("_BumpMap", n);
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);

            // The stored human description (bone rest transforms) is the old body's: clear it so Unity maps the new skeleton.
            var mi = AssetImporter.GetAtPath(Fbx) as ModelImporter;
            if (mi == null) throw new Exception("Missing FBX: " + Fbx);
            mi.humanDescription = new HumanDescription
            {
                human = new HumanBone[0], skeleton = new SkeletonBone[0],
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
            mi.SaveAndReimport();
            var avatar = (Avatar)Call("ConfigureHeroModel", Fbx, "M_Ranger_Kestrel", mat);
            AssetDatabase.SaveAssets();

            // Report what the prefabs now hold.
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var smrs = fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int tris = smrs.Sum(s => s.sharedMesh.triangles.Length / 3);
            Transform head = fbx.GetComponentsInChildren<Transform>(true).First(t => t.name == "Head");
            Debug.Log($"[RangerElfModelSetup] avatar human={avatar.isHuman} valid={avatar.isValid} renderers={smrs.Length} tris={tris} " +
                      $"headY={head.position.y:0.000} mats={string.Join(",", smrs.SelectMany(s => s.sharedMaterials).Select(m => m ? m.name : "null"))}");
            var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            Transform bow = hero.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Bow_"));
            Debug.Log("[RangerElfModelSetup] bow parent in Hero_Ranger_Kestrel: " + (bow ? bow.parent.name : "MISSING") +
                      " missing scripts/refs: " + hero.GetComponentsInChildren<Animator>(true).Count(a => a.avatar == null));
            if (bow == null) throw new Exception("The bow lost its hand mount.");

            // Her own bow (Tripo sculpt, strung in Blender) is a separate mesh (Kestrel_Bow.fbx, same atlas and material).
            // Its vertices are in the same T-pose space as the body, so it is placed like Kestrel_Body under the model root
            // and then parented to hand_l with the world pose kept. The library longbow is switched off (kept as an
            // inactive child: nothing loses a reference).
            var mm = AssetImporter.GetAtPath(BowFbx) as ModelImporter;
            if (mm == null) throw new Exception("Missing FBX: " + BowFbx);
            mm.globalScale = mi.globalScale; mm.useFileScale = mi.useFileScale;
            mm.animationType = ModelImporterAnimationType.None; mm.importAnimation = false;
            mm.materialImportMode = ModelImporterMaterialImportMode.None;
            mm.isReadable = false;
            mm.SaveAndReimport();
            GameObject bowTmp = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BowFbx));
            foreach (MeshRenderer r in bowTmp.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = mat;
            PrefabUtility.UnpackPrefabInstance(bowTmp, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            bowTmp.name = "Kestrel_Bow";
            // The string is drawn at run time (BowString): a line from nock to nock that follows the draw hand in the shot.
            var strMat = AssetDatabase.LoadAssetAtPath<Material>(StringMat);
            if (strMat == null)
            {
                strMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_Kestrel_BowString" };
                AssetDatabase.CreateAsset(strMat, StringMat);
            }
            strMat.SetColor("_BaseColor", new Color(0.80f, 0.78f, 0.68f));
            EditorUtility.SetDirty(strMat);
            Transform nTop = bowTmp.GetComponentsInChildren<Transform>(true).First(t => t.name == "Nock_Top");
            Transform nBot = bowTmp.GetComponentsInChildren<Transform>(true).First(t => t.name == "Nock_Bottom");
            var lr = bowTmp.GetComponent<LineRenderer>(); if (lr == null) lr = bowTmp.AddComponent<LineRenderer>();
            lr.sharedMaterial = strMat; lr.positionCount = 3; lr.useWorldSpace = true; lr.numCapVertices = 0; lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            lr.alignment = LineAlignment.View; lr.textureMode = LineTextureMode.Stretch;
            var bsT = bowTmp.GetComponent<CastleOfTheD20.Combat.BowString>(); if (bsT == null) bsT = bowTmp.AddComponent<CastleOfTheD20.Combat.BowString>();
            bsT.Configure(nTop, nBot, null, 0.5f);
            GameObject bowPrefab = PrefabUtility.SaveAsPrefabAsset(bowTmp, BowPrefab);
            UnityEngine.Object.DestroyImmediate(bowTmp);

            foreach (string path in new[] { HeroPrefab, "Assets/PREFABS/Players/PlayerHero.prefab" })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                Transform rigT = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Kestrel_Rig");
                Transform model = rigT.parent;
                Transform bodyT = model.Find("Kestrel_Body");
                Transform handL = rigT.GetComponentsInChildren<Transform>(true).First(t => t.name == "hand_l");
                foreach (Transform old in handL.Cast<Transform>().Where(t => t.name == "Kestrel_Bow").ToList())
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                var own = (GameObject)PrefabUtility.InstantiatePrefab(bowPrefab, model);
                own.name = "Kestrel_Bow";
                own.transform.localPosition = bodyT.localPosition;
                own.transform.localRotation = bodyT.localRotation;
                own.transform.localScale = bodyT.localScale;
                own.transform.SetParent(handL, true);
                // the string's pull point: the draw hand's middle finger root; the arrow is nocked level with the grip
                Transform finger = rigT.GetComponentsInChildren<Transform>(true).First(t => t.name == "middle_01_r");
                var bs = own.GetComponent<CastleOfTheD20.Combat.BowString>();
                Vector3 a0 = bs.NockTop.position, b0 = bs.NockBottom.position;
                float nocking = Mathf.Clamp01(Vector3.Dot(handL.position - a0, b0 - a0) / (b0 - a0).sqrMagnitude);
                bs.Configure(bs.NockTop, bs.NockBottom, finger, nocking);
                bs.Apply(0f);
                Debug.Log("[RangerElfModelSetup] string in " + path + ": nocking " + nocking.ToString("0.000") + " length " + (b0 - a0).magnitude.ToString("0.000"));
                int off = 0;
                foreach (Transform t in rigT.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Bow_01_Longbow") || t.parent == null || !t.parent.name.StartsWith("hand_")) continue;
                    if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
                    off++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                Debug.Log("[RangerElfModelSetup] library bow switched off in " + path + ": " + off);
                if (off != 1) throw new Exception("Expected exactly one library bow under Kestrel's hand in " + path + ", found " + off);
            }
            SetupShootClip();
        }
    }
}
