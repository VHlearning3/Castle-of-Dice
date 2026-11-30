using System;
using System.Collections.Generic;
using System.IO;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Scholar Elisa's staff grip (2026-11-30). Her Idle / Walk / Run clips were made for the old, slimmer model: on
    /// the UBC body both hands sank into the dress and the staff ran through her hip. This tool
    ///  - writes edited copies of Idle / Walk / Run (StaffGrip folder): the right arm carries the staff in front of
    ///    the hip (two-bone IK per frame, the rest of the clip untouched), the left arm hangs clear of the dress;
    ///  - writes a one-pose "fist" clip and puts it on a masked override layer, so the right hand's fingers close
    ///    around the shaft in every state;
    ///  - refits the staff mount so the shaft runs through the closed fist and its foot rests on the ground in Idle.
    /// Batch: -executeMethod CastleOfTheD20.Editor.ElisaStaffGripSetup.Apply (touches only Elisa's controller, the
    /// StaffGrip folder and the Mage entry of HeroWeaponMounts). Shots: ...ElisaStaffGripSetup.Shots.
    /// </summary>
    public static class ElisaStaffGripSetup
    {
        private const string PlayerHeroPrefab = "Assets/PREFABS/Players/PlayerHero.prefab";
        private const string CtrlPath = "Assets/Characters/Animators/Hero_Mage_Elira_Animator.controller";
        private const string MountsPath = "Assets/Resources/HeroWeaponMounts.asset";
        private const string OutDir = "Assets/Characters/Player_mage_new/StaffGrip";
        private const string IdleSource = "Assets/Characters/Player_mage_new/Mage_Unity.fbx";
        private const string MoveSource = "Assets/Characters/Player_mage_new/Elira_Anims.fbx";
        private const string Prefix = "mixamorig:";
        private const string LayerName = "StaffHand";
        private const float Rate = 30f;

        private class Carry
        {
            public string state, sourcePath, clipName;
            public Vector3 handDir;      // shoulder -> wrist, hero space (right, up, forward)
            public float reach;          // fraction of the arm's length
            public Vector3 pole;         // where the elbow points, hero space
            public Vector3 staffUp;      // staff direction (foot -> head), hero space
            public float leftOut;        // degrees the left arm swings out from the body
            public bool fixedTarget;     // the hand stays put in hero space (staff planted) instead of following the shoulder
        }

        private static readonly Carry[] Carries =
        {
            new Carry { state = "Idle", sourcePath = IdleSource, clipName = "Idle", handDir = new Vector3(0.58f, -0.72f, 0.42f), reach = 0.78f,
                        pole = new Vector3(0.6f, -0.2f, -0.8f), staffUp = new Vector3(0.07f, 1f, -0.02f), leftOut = 12f, fixedTarget = true },
            new Carry { state = "Walk", sourcePath = MoveSource, clipName = "Walk", handDir = new Vector3(0.58f, -0.55f, 0.50f), reach = 0.76f,
                        pole = new Vector3(0.6f, -0.2f, -0.8f), staffUp = new Vector3(0.07f, 1f, 0.14f), leftOut = 10f },
            new Carry { state = "Run", sourcePath = MoveSource, clipName = "Run", handDir = new Vector3(0.60f, -0.40f, 0.62f), reach = 0.72f,
                        pole = new Vector3(0.6f, -0.2f, -0.8f), staffUp = new Vector3(0.12f, 1f, 0.60f), leftOut = 6f },
        };

        // Curl of the four fingers' three joints and of the thumb's, degrees
        private static readonly float[] FingerCurl = { 62f, 78f, 48f };
        private static readonly float[] ThumbCurl = { 22f, 28f, 30f };
        private const float PalmDepth = 0.34f;     // staff centre off the palm, in hand lengths (wrist -> middle knuckle)
        private const float PalmAlong = 0.88f;     // staff centre along wrist -> middle knuckle
        private const float FootClearance = 0.03f;

        private class Rig
        {
            public GameObject hero, model;
            public Animator animator;
            public Transform root, hips, lArm, lFore, lHand, rArm, rFore, rHand, head;
            public Transform[] all;
            public Vector3[] restPos; public Quaternion[] restRot;
            public List<Transform> fingers = new List<Transform>();
            public Vector3 across, along, palm;     // hand-local unit vectors: pinky -> index, wrist -> knuckles, out of the palm
            public float handLength;                // world
            public Vector3 Right => hero.transform.right;
            public Vector3 Up => hero.transform.up;
            public Vector3 Fwd => hero.transform.forward;
            public Vector3 Hero(Vector3 v) => Right * v.x + Up * v.y + Fwd * v.z;
        }

        [MenuItem("CastleOfDice/Heroes/Refit Elisa's Staff Grip")]
        public static void Apply()
        {
            Rig rig = BuildRig();
            try
            {
                if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(OutDir).Replace('\\', '/'), Path.GetFileName(OutDir));

                AnimationClip fist = SaveClip(BuildFistClip(rig), OutDir + "/Elisa_StaffFist.anim");
                HeroWeaponMountsSO mounts = AssetDatabase.LoadAssetAtPath<HeroWeaponMountsSO>(MountsPath);
                HeroWeaponMountsSO.Mount mount = null;
                foreach (HeroWeaponMountsSO.Mount m in mounts.mounts)
                    if (m.heroClass == CharacterClassType.Mage && m.weaponPrefab != null) mount = m;
                if (mount == null) throw new Exception("No mage staff mount.");

                var made = new Dictionary<string, AnimationClip>();
                float slide = 0f;
                foreach (Carry c in Carries)
                {
                    AnimationClip src = LoadClip(c.sourcePath, c.clipName);
                    if (src == null) throw new Exception("Missing clip " + c.clipName + " in " + c.sourcePath);
                    if (c.fixedTarget)
                    {
                        // Where the fist ends up decides how far up the shaft she holds it: the foot rests on the ground
                        Pose(rig, src, fist, src.length * 0.5f, c, null);
                        Vector3 grip = GripPoint(rig);
                        Vector3 up = rig.Hero(c.staffUp).normalized;
                        StaffExtents(mount, rig, out float below, out _);
                        slide = (grip.y - rig.hero.transform.position.y - FootClearance) / Mathf.Max(0.2f, up.y) - below;
                        Debug.Log($"[ElisaStaffGrip] grip height {grip.y:F2}, shaft below the pivot {below:F2}, slide {slide:F2}");
                    }
                    made[c.state] = SaveClip(BuildCarryClip(rig, src, fist, c), OutDir + "/Elisa_" + c.state + "_Staff.anim");
                }

                FitMount(rig, mount, slide);
                EditorUtility.SetDirty(mounts);

                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
                foreach (ChildAnimatorState s in ctrl.layers[0].stateMachine.states)
                    if (made.TryGetValue(s.state.name, out AnimationClip clip)) { s.state.motion = clip; EditorUtility.SetDirty(s.state); }
                EnsureFistLayer(ctrl, rig, fist);
                EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssets();
                Debug.Log("[ElisaStaffGrip] Applied.");
            }
            finally
            {
                Object.DestroyImmediate(rig.hero);
            }
        }

        public static void ApplyAndShots()
        {
            Apply();
            Shots();
        }

        #region Rig

        private static Rig BuildRig()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHeroPrefab);
            var rig = new Rig { hero = (GameObject)PrefabUtility.InstantiatePrefab(prefab) };
            rig.hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            HeroClassModels models = rig.hero.GetComponent<HeroClassModels>();
            rig.model = models.ModelOf(CharacterClassType.Mage);
            foreach (CharacterClassType t in Enum.GetValues(typeof(CharacterClassType)))
            {
                GameObject m = models.ModelOf(t);
                if (m != null && m != rig.model) m.SetActive(false);
            }
            rig.model.SetActive(true);
            rig.animator = rig.model.GetComponentInChildren<Animator>(true);
            rig.root = rig.animator.transform;
            rig.all = rig.root.GetComponentsInChildren<Transform>(true);
            rig.restPos = new Vector3[rig.all.Length];
            rig.restRot = new Quaternion[rig.all.Length];
            for (int i = 0; i < rig.all.Length; i++) { rig.restPos[i] = rig.all[i].localPosition; rig.restRot[i] = rig.all[i].localRotation; }

            rig.hips = Bone(rig, "Hips"); rig.head = Bone(rig, "Head");
            rig.lArm = Bone(rig, "LeftArm"); rig.lFore = Bone(rig, "LeftForeArm"); rig.lHand = Bone(rig, "LeftHand");
            rig.rArm = Bone(rig, "RightArm"); rig.rFore = Bone(rig, "RightForeArm"); rig.rHand = Bone(rig, "RightHand");
            foreach (string f in new[] { "Index", "Middle", "Ring", "Pinky", "Thumb" })
                for (int j = 1; j <= 3; j++) rig.fingers.Add(Bone(rig, "RightHand" + f + j));

            // Hand frame from the rest pose (T-pose, palms down)
            Transform h = rig.rHand;
            Vector3 along = Bone(rig, "RightHandMiddle1").position - h.position;
            rig.handLength = along.magnitude;
            Vector3 across = (Bone(rig, "RightHandIndex1").position - Bone(rig, "RightHandPinky1").position).normalized;
            along = Vector3.ProjectOnPlane(along, across).normalized;
            Vector3 palm = Vector3.Cross(along, across).normalized;
            if (Vector3.Dot(palm, Vector3.up) > 0f) { palm = -palm; Debug.LogWarning("[ElisaStaffGrip] Palm normal flipped (rest pose is not palms-down?)."); }
            rig.across = h.InverseTransformDirection(across);
            rig.along = h.InverseTransformDirection(along);
            rig.palm = h.InverseTransformDirection(palm);
            Debug.Log($"[ElisaStaffGrip] rest: hand length {rig.handLength:F3}, across {across:F2}, along {along:F2}, palm {palm:F2}, head y {rig.head.position.y:F2}");
            foreach (SkinnedMeshRenderer smr in rig.hero.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }
            return rig;
        }

        private static Transform Bone(Rig rig, string name)
        {
            Transform t = HeroWeaponMountsSO.FindDeep(rig.root, Prefix + name);
            if (t == null) throw new Exception("Bone not found: " + name);
            return t;
        }

        private static void Rest(Rig rig)
        {
            for (int i = 0; i < rig.all.Length; i++)
            {
                if (rig.all[i] == rig.root) continue;
                rig.all[i].localPosition = rig.restPos[i];
                rig.all[i].localRotation = rig.restRot[i];
            }
        }

        private static Quaternion RestRot(Rig rig, Transform t) => rig.restRot[Array.IndexOf(rig.all, t)];

        private static AnimationClip LoadClip(string path, string name)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && c.name == name && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        private static AnimationClip SaveClip(AnimationClip clip, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null) { AssetDatabase.CreateAsset(clip, path); return clip; }
            string name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.CopySerialized(clip, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(clip);
            return existing;
        }

        #endregion

        #region Fist

        private static Quaternion[] FistRotations(Rig rig)
        {
            Rest(rig);
            var result = new Quaternion[rig.fingers.Count];
            Vector3 palm = rig.rHand.TransformDirection(rig.palm);
            Vector3 across = rig.rHand.TransformDirection(rig.across);
            Vector3 along = rig.rHand.TransformDirection(rig.along);
            for (int i = 0; i < rig.fingers.Count; i++)
            {
                Transform b = rig.fingers[i];
                bool thumb = i >= 12;
                int joint = i % 3;
                Vector3 dir = (b.GetChild(0).position - b.position).normalized;
                Vector3 towards = thumb ? (palm + along * 0.6f - across * 0.5f).normalized : palm;
                Vector3 axis = Vector3.Cross(dir, towards).normalized;
                float angle = thumb ? ThumbCurl[joint] : FingerCurl[joint];
                result[i] = RestRot(rig, b) * Quaternion.AngleAxis(angle, Quaternion.Inverse(b.rotation) * axis);
            }
            return result;
        }

        private static AnimationClip BuildFistClip(Rig rig)
        {
            Quaternion[] rots = FistRotations(rig);
            var clip = new AnimationClip { name = "Elisa_StaffFist", frameRate = Rate };
            for (int i = 0; i < rig.fingers.Count; i++)
            {
                string path = AnimationUtility.CalculateTransformPath(rig.fingers[i], rig.root);
                SetRotation(clip, path, new[] { 0f, 1f }, new[] { rots[i], rots[i] });
            }
            AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            return clip;
        }

        private static void SetRotation(AnimationClip clip, string path, float[] times, Quaternion[] rots)
        {
            var cx = new AnimationCurve(); var cy = new AnimationCurve(); var cz = new AnimationCurve(); var cw = new AnimationCurve();
            Quaternion prev = rots[0];
            for (int i = 0; i < times.Length; i++)
            {
                Quaternion q = rots[i];
                if (Quaternion.Dot(prev, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                prev = q;
                cx.AddKey(times[i], q.x); cy.AddKey(times[i], q.y); cz.AddKey(times[i], q.z); cw.AddKey(times[i], q.w);
            }
            foreach (AnimationCurve c in new[] { cx, cy, cz, cw })
                for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            clip.SetCurve(path, typeof(Transform), "localRotation.x", cx);
            clip.SetCurve(path, typeof(Transform), "localRotation.y", cy);
            clip.SetCurve(path, typeof(Transform), "localRotation.z", cz);
            clip.SetCurve(path, typeof(Transform), "localRotation.w", cw);
        }

        private static void EnsureFistLayer(AnimatorController ctrl, Rig rig, AnimationClip fist)
        {
            string maskPath = OutDir + "/Elisa_StaffHand.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, maskPath); }
            var fingerPaths = new HashSet<string>();
            foreach (Transform f in rig.fingers) fingerPaths.Add(AnimationUtility.CalculateTransformPath(f, rig.root));
            // Paths relative to the Animator (AddTransformPath would write them from the top of the hero prefab)
            mask.transformCount = rig.all.Length;
            for (int i = 0; i < rig.all.Length; i++)
            {
                string path = AnimationUtility.CalculateTransformPath(rig.all[i], rig.root);
                mask.SetTransformPath(i, path);
                mask.SetTransformActive(i, fingerPaths.Contains(path));
            }
            EditorUtility.SetDirty(mask);

            AnimatorControllerLayer[] layers = ctrl.layers;
            int idx = Array.FindIndex(layers, l => l.name == LayerName);
            if (idx < 0)
            {
                ctrl.AddLayer(LayerName);
                layers = ctrl.layers;
                idx = layers.Length - 1;
            }
            AnimatorControllerLayer layer = layers[idx];
            layer.avatarMask = mask;
            layer.defaultWeight = 1f;
            layer.blendingMode = AnimatorLayerBlendingMode.Override;
            AnimatorState state = null;
            foreach (ChildAnimatorState s in layer.stateMachine.states) if (s.state.name == "Fist") state = s.state;
            if (state == null) state = layer.stateMachine.AddState("Fist");
            state.motion = fist;
            state.writeDefaultValues = true;
            layer.stateMachine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(layer.stateMachine);
            layers[idx] = layer;
            ctrl.layers = layers;
        }

        #endregion

        #region Carry pose

        /// <summary>Samples <paramref name="src"/> and lays the staff arm and the left arm over it. A fixed target is kept in hero space.</summary>
        private static void Pose(Rig rig, AnimationClip src, AnimationClip fist, float time, Carry c, Vector3? fixedTarget)
        {
            Rest(rig);
            src.SampleAnimation(rig.root.gameObject, time);
            if (fist != null) fist.SampleAnimation(rig.root.gameObject, 0f);
            if (c == null) return;

            // Left arm: swing out from the body about the forward axis
            if (c.leftOut > 0f)
            {
                Vector3 s = rig.lArm.position, h = rig.lHand.position;
                Quaternion a = Quaternion.AngleAxis(c.leftOut, rig.Fwd), b = Quaternion.AngleAxis(-c.leftOut, rig.Fwd);
                float da = Vector3.Dot(a * (h - s), -rig.Right), db = Vector3.Dot(b * (h - s), -rig.Right);
                rig.lArm.rotation = (da > db ? a : b) * rig.lArm.rotation;
            }

            // Right arm: two-bone IK from the rest pose, so the roll of the arm is the same on every frame
            rig.rArm.localRotation = RestRot(rig, rig.rArm);
            rig.rFore.localRotation = RestRot(rig, rig.rFore);
            rig.rHand.localRotation = RestRot(rig, rig.rHand);
            Vector3 S = rig.rArm.position;
            float l1 = Vector3.Distance(rig.rFore.position, S), l2 = Vector3.Distance(rig.rHand.position, rig.rFore.position);
            Vector3 T = fixedTarget ?? S + rig.Hero(c.handDir).normalized * (c.reach * (l1 + l2));
            Vector3 to = T - S;
            float d = Mathf.Min(to.magnitude, (l1 + l2) * 0.985f);
            Vector3 along = to.normalized;
            T = S + along * d;
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            Vector3 pole = Vector3.ProjectOnPlane(rig.Hero(c.pole), along).normalized;
            Vector3 E = S + along * (l1 * cosA) + pole * (l1 * Mathf.Sqrt(1f - cosA * cosA));
            rig.rArm.rotation = Quaternion.FromToRotation(rig.rFore.position - S, E - S) * rig.rArm.rotation;
            rig.rFore.rotation = Quaternion.FromToRotation(rig.rHand.position - rig.rFore.position, T - rig.rFore.position) * rig.rFore.rotation;

            // Hand: the staff (across the palm) stands along staffUp, the knuckles carry on from the forearm
            Vector3 up = rig.Hero(c.staffUp).normalized;
            Vector3 knuckles = Vector3.ProjectOnPlane((T - rig.rFore.position).normalized + rig.Fwd * 0.35f, up).normalized;
            Quaternion want = Quaternion.LookRotation(up, knuckles) * Quaternion.Inverse(Quaternion.LookRotation(rig.across, rig.along));
            // Part of the wrist's roll goes to the forearm, so the wrist does not wring
            Quaternion rel = Quaternion.Inverse(rig.rFore.rotation) * want * Quaternion.Inverse(RestRot(rig, rig.rHand));
            Vector3 axis = rig.rHand.localPosition.normalized;
            Vector3 v = Vector3.Project(new Vector3(rel.x, rel.y, rel.z), axis);
            var twist = new Quaternion(v.x, v.y, v.z, rel.w);
            float mag = Mathf.Sqrt(Quaternion.Dot(twist, twist));
            if (mag > 1e-5f)
            {
                twist = new Quaternion(twist.x / mag, twist.y / mag, twist.z / mag, twist.w / mag);
                rig.rFore.localRotation = rig.rFore.localRotation * Quaternion.Slerp(Quaternion.identity, twist, 0.6f);
            }
            rig.rHand.rotation = want;
        }

        private static Vector3 GripPoint(Rig rig)
        {
            Transform h = rig.rHand;
            return h.position + h.TransformDirection(rig.along) * (rig.handLength * PalmAlong) + h.TransformDirection(rig.palm) * (rig.handLength * PalmDepth);
        }

        private static AnimationClip BuildCarryClip(Rig rig, AnimationClip src, AnimationClip fist, Carry c)
        {
            Vector3? target = null;
            if (c.fixedTarget)
            {
                Pose(rig, src, fist, src.length * 0.5f, c, null);
                target = rig.rHand.position;
            }
            int n = Mathf.Max(2, Mathf.CeilToInt(src.length * Rate) + 1);
            var times = new float[n];
            Transform[] bones = { rig.lArm, rig.rArm, rig.rFore, rig.rHand };
            var rots = new Quaternion[bones.Length][];
            for (int b = 0; b < bones.Length; b++) rots[b] = new Quaternion[n];
            for (int i = 0; i < n; i++)
            {
                times[i] = Mathf.Min(src.length, i / Rate);
                Pose(rig, src, fist, times[i], c, target);
                for (int b = 0; b < bones.Length; b++) rots[b][i] = bones[b].localRotation;
            }
            if (src.isLooping || AnimationUtility.GetAnimationClipSettings(src).loopTime)
                for (int b = 0; b < bones.Length; b++) rots[b][n - 1] = rots[b][0];

            AnimationClip clip = Object.Instantiate(src);
            clip.name = "Elisa_" + c.state + "_Staff";
            for (int b = 0; b < bones.Length; b++)
                SetRotation(clip, AnimationUtility.CalculateTransformPath(bones[b], rig.root), times, rots[b]);
            AnimationUtility.SetAnimationClipSettings(clip, AnimationUtility.GetAnimationClipSettings(src));
            return clip;
        }

        #endregion

        #region Mount

        private static void PrefabAxes(GameObject weapon, out Vector3 lengthAxis, out Vector3 widthAxis, out float below, out float above)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (MeshFilter mf in weapon.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 toRoot = weapon.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Bounds b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1)));
                    min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                }
            }
            Vector3 size = max - min, centre = (max + min) * 0.5f;
            int k = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int a = (k + 1) % 3, b2 = (k + 2) % 3;
            int w = size[a] >= size[b2] ? a : b2;
            float sign = centre[k] >= 0f ? 1f : -1f;
            lengthAxis = Vector3.zero; lengthAxis[k] = sign;
            widthAxis = Vector3.zero; widthAxis[w] = 1f;
            below = sign > 0f ? -min[k] : max[k];
            above = sign > 0f ? max[k] : -min[k];
        }

        private static void StaffExtents(HeroWeaponMountsSO.Mount mount, Rig rig, out float below, out float above)
        {
            PrefabAxes(mount.weaponPrefab, out _, out _, out below, out above);
            float scale = mount.localScale.y * rig.rHand.lossyScale.y;
            below *= scale; above *= scale;
        }

        private static void FitMount(Rig rig, HeroWeaponMountsSO.Mount mount, float slideWorld)
        {
            PrefabAxes(mount.weaponPrefab, out Vector3 lengthAxis, out Vector3 widthAxis, out _, out _);
            // Shaft across the palm (head on the thumb's side), the crescent's width along the palm normal
            mount.localRotation = Quaternion.LookRotation(rig.across, rig.palm) * Quaternion.Inverse(Quaternion.LookRotation(lengthAxis, widthAxis));
            float handScale = rig.rHand.lossyScale.y;
            Vector3 grip = rig.along * (rig.handLength * PalmAlong) + rig.palm * (rig.handLength * PalmDepth);   // world lengths, hand-local directions
            mount.localPosition = (grip - rig.across * slideWorld) / handScale;
            mount.boneName = Prefix + "RightHand";
            Debug.Log($"[ElisaStaffGrip] mount pos {mount.localPosition:F3} rot {mount.localRotation:F4} (length axis {lengthAxis}, width axis {widthAxis})");
        }

        #endregion

        #region Shots

        /// <summary>Review shots of every state with the saved clips, fist and mount (edit-mode sampling; the bench is the final word).</summary>
        public static void Shots()
        {
            string dir = Environment.GetEnvironmentVariable("ELISA_SHOT_DIR");
            if (string.IsNullOrEmpty(dir)) dir = @"D:\Unity\_shots\2026-11-30_elisa-fix\grip";
            Directory.CreateDirectory(dir);
            Rig rig = BuildRig();
            var made = new List<Object>();
            try
            {
                var key = new GameObject("Key").AddComponent<Light>();
                key.type = LightType.Directional; key.intensity = 1.5f; key.color = new Color(1f, 0.97f, 0.92f);
                key.transform.rotation = Quaternion.Euler(42f, 155f, 0f);
                var fill = new GameObject("Fill").AddComponent<Light>();
                fill.type = LightType.Directional; fill.intensity = 0.7f; fill.color = new Color(0.85f, 0.9f, 1f);
                fill.transform.rotation = Quaternion.Euler(30f, -35f, 0f);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.52f);
                var cam = new GameObject("Cam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.66f, 0.71f);
                cam.fieldOfView = 25f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.transform.localScale = Vector3.one * 0.5f;
                made.Add(key.gameObject); made.Add(fill.gameObject); made.Add(cam.gameObject); made.Add(ground);

                HeroWeaponMountsSO mounts = AssetDatabase.LoadAssetAtPath<HeroWeaponMountsSO>(MountsPath);
                mounts.AttachTo(rig.model, CharacterClassType.Mage);

                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
                AnimationClip fist = null;
                foreach (AnimatorControllerLayer l in ctrl.layers)
                    if (l.name == LayerName) fist = l.stateMachine.defaultState != null ? l.stateMachine.defaultState.motion as AnimationClip : null;

                float H = 2.93f;
                var views = new (float yaw, float pitch)[] { (180f, 8f), (225f, 8f), (270f, 8f), (0f, 8f), (90f, 8f), (210f, 48f) };
                const int TW = 420, TH = 560;
                float[] times = { 0f, 0.25f, 0.5f, 0.75f };
                foreach (ChildAnimatorState cs in ctrl.layers[0].stateMachine.states)
                {
                    var clip = cs.state.motion as AnimationClip;
                    if (clip == null) continue;
                    var sheet = new Texture2D(TW * views.Length, TH * times.Length, TextureFormat.RGB24, false);
                    for (int k = 0; k < times.Length; k++)
                    {
                        Pose(rig, clip, fist, clip.length * times[k], null, null);
                        Vector3 target = new Vector3(rig.hips.position.x, H * 0.5f, rig.hips.position.z);
                        for (int v = 0; v < views.Length; v++)
                            Render(cam, target, views[v].yaw, views[v].pitch, H * 3.3f, sheet, v * TW, (times.Length - 1 - k) * TH, TW, TH);
                    }
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "state_" + cs.state.name + ".png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                }

                // Close-ups of the grip in Idle, Walk and a spell
                cam.fieldOfView = 20f;
                foreach (string stateName in new[] { "Idle", "Walk", "Run", "mage_frostbite", "mage_fireball" })
                {
                    AnimationClip clip = null;
                    foreach (ChildAnimatorState cs in ctrl.layers[0].stateMachine.states) if (cs.state.name == stateName) clip = cs.state.motion as AnimationClip;
                    if (clip == null) continue;
                    Pose(rig, clip, fist, clip.length * 0.5f, null, null);
                    var sheet = new Texture2D(700 * 4, 700, TextureFormat.RGB24, false);
                    float[] yaws = { 180f, 250f, 320f, 60f };
                    for (int v = 0; v < 4; v++) Render(cam, rig.rHand.position, yaws[v], 12f, 2.4f, sheet, v * 700, 0, 700, 700);
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "grip_" + stateName + ".png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                }
                Debug.Log("[ElisaStaffGrip] Shots written to " + dir);
            }
            finally
            {
                foreach (Object o in made) Object.DestroyImmediate(o);
                Object.DestroyImmediate(rig.hero);
            }
        }

        private static void Render(Camera cam, Vector3 lookAt, float yaw, float pitch, float dist, Texture2D sheet, int x, int y, int w, int h)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            cam.transform.SetPositionAndRotation(lookAt - rot * Vector3.forward * dist, rot);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, w, h), x, y);
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
        }

        #endregion
    }
}
