using System.Linq;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>
    /// Scholar Elisa's staff grip (2026-11-30, fist in front of the right hip) on her new UBC model (2026-12-06):
    /// every state of her old controller was baked into a Humanoid clip, so the new model keeps the same motions,
    /// and the staff hangs on hand_r.
    /// </summary>
    public class ElisaStaffGripTests
    {
        private const string OldCtrl = "Assets/Characters/Animators/Hero_Mage_Elira_Animator.controller";
        private const string NewCtrl = "Assets/Characters/Animators/Hero_Mage_Elisa_Web_Animator.controller";
        private const string PlayerHero = "Assets/PREFABS/Players/PlayerHero.prefab";

        private static AnimationClip StateClip(AnimatorController ctrl, string state)
        {
            foreach (ChildAnimatorState s in ctrl.layers[0].stateMachine.states)
                if (s.state.name == state) return s.state.motion as AnimationClip;
            return null;
        }

        [Test]
        public void NewModel_PlaysHumanoidCopiesOfEveryOldState()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHero);
            GameObject model = prefab.GetComponent<HeroClassModels>().ModelOf(CharacterClassType.Mage);
            Assert.AreEqual("Mage_Model", model.name);
            Animator animator = model.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(animator.avatar);
            Assert.IsTrue(animator.avatar.isHuman, "the new Elisa is a Humanoid");
            Assert.AreEqual(NewCtrl, AssetDatabase.GetAssetPath(animator.runtimeAnimatorController));

            var oldCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(OldCtrl);
            var newCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(NewCtrl);
            var oldStates = oldCtrl.layers[0].stateMachine.states.Select(s => s.state.name).OrderBy(n => n).ToArray();
            var newStates = newCtrl.layers[0].stateMachine.states.Select(s => s.state.name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(oldStates, newStates, "same states (the game fires the same triggers)");
            CollectionAssert.AreEquivalent(oldCtrl.parameters.Select(p => p.name).ToArray(), newCtrl.parameters.Select(p => p.name).ToArray());
            foreach (string state in newStates)
            {
                AnimationClip clip = StateClip(newCtrl, state);
                Assert.IsNotNull(clip, state);
                Assert.IsTrue(clip.humanMotion, state + " must be a Humanoid clip");
                StringAssert.Contains("/Player_mage_web/Clips/", AssetDatabase.GetAssetPath(clip), state);
                Assert.AreEqual(AnimationUtility.GetAnimationClipSettings(StateClip(oldCtrl, state)).loopTime,
                    AnimationUtility.GetAnimationClipSettings(clip).loopTime, state + " loops like before");
            }
        }

        [Test]
        public void Idle_IsCalm_LegsAndBodyRootHoldStill()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(NewCtrl);
            AnimationClip idle = StateClip(ctrl, "Idle");
            Assert.AreEqual("Elisa_Idle_Calm", idle.name, "Vili 2026-12-06: the old idle swayed the legs through the skirt");
            Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(idle).loopTime);
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(idle))
            {
                string n = b.propertyName;
                if (!(n.StartsWith("Root") || n.Contains("Leg") || n.Contains("Foot") || n.Contains("Toes"))) continue;
                AnimationCurve c = AnimationUtility.GetEditorCurve(idle, b);
                float min = float.MaxValue, max = float.MinValue;
                for (float t = 0f; t <= idle.length; t += 0.1f) { float v = c.Evaluate(t); min = Mathf.Min(min, v); max = Mathf.Max(max, v); }
                Assert.Less(max - min, 0.001f, n + " must hold still in the calm idle");
            }
        }

        [Test]
        public void Idle_HoldsTheStaffUprightBesideTheBody_WithBothHandsClearOfTheDress()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(NewCtrl);
            GameObject hero = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHero));
            try
            {
                hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                HeroClassModels models = hero.GetComponent<HeroClassModels>();
                GameObject model = models.ModelOf(CharacterClassType.Mage);
                foreach (CharacterClassType t in System.Enum.GetValues(typeof(CharacterClassType)))
                {
                    GameObject other = models.ModelOf(t);
                    if (other != null && other != model) other.SetActive(false);
                }
                model.SetActive(true);
                HeroWeaponMountsSO.Instance.AttachTo(model, CharacterClassType.Mage);
                Animator animator = model.GetComponentInChildren<Animator>(true);
                AnimationClip idle = StateClip(ctrl, "Idle");

                AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(animator.gameObject, idle, idle.length * 0.5f);
                AnimationMode.EndSampling();

                Transform hips = HeroWeaponMountsSO.FindDeep(animator.transform, "pelvis");
                Transform right = HeroWeaponMountsSO.FindDeep(animator.transform, "hand_r");
                Transform left = HeroWeaponMountsSO.FindDeep(animator.transform, "hand_l");
                Transform head = HeroWeaponMountsSO.FindDeep(animator.transform, "Head");
                float height = head.position.y;
                Assert.Greater(height, 2.4f, "Elisa keeps her in-game height");
                // The hero faces +Z; her right is +X
                Assert.Greater((right.position.x - hips.position.x) / height, 0.15f, "right hand must be out beside the hip");
                Assert.Greater((hips.position.x - left.position.x) / height, 0.13f, "left hand must hang clear of the dress");
                Assert.Greater((right.position.z - hips.position.z) / height, 0.02f, $"the staff hand is held in front of the hip (hand {right.position:F2}, hips {hips.position:F2})");

                Transform staff = right.Find("Weapon_MageStaff");
                Assert.IsNotNull(staff, "staff must hang on hand_r");
                Bounds b = new Bounds(staff.position, Vector3.zero);
                foreach (Renderer r in staff.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Assert.Greater(b.size.y / height, 0.9f, "staff stands upright in idle");
                Assert.Less(Mathf.Abs(b.min.y), 0.12f, $"the staff's foot rests on the ground in idle (foot y {b.min.y:F2})");
            }
            finally
            {
                if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(hero);
            }
        }
    }
}
