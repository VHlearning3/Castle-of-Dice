using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>
    /// Scholar Elisa's staff grip (2026-11-30): on the UBC body her hands sank into the dress in Idle / Walk / Run and
    /// the staff ran through her hip. She now carries it in a closed fist in front of her right hip.
    /// </summary>
    public class ElisaStaffGripTests
    {
        private const string Ctrl = "Assets/Characters/Animators/Hero_Mage_Elira_Animator.controller";
        private const string PlayerHero = "Assets/PREFABS/Players/PlayerHero.prefab";

        private static AnimationClip StateClip(AnimatorController ctrl, string state)
        {
            foreach (ChildAnimatorState s in ctrl.layers[0].stateMachine.states)
                if (s.state.name == state) return s.state.motion as AnimationClip;
            return null;
        }

        [Test]
        public void LocomotionStates_UseTheStaffCarryClips()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Ctrl);
            Assert.IsNotNull(ctrl);
            foreach (string state in new[] { "Idle", "Walk", "Run" })
            {
                AnimationClip clip = StateClip(ctrl, state);
                Assert.IsNotNull(clip, state + " has no clip");
                StringAssert.Contains("/StaffGrip/", AssetDatabase.GetAssetPath(clip), state + " must play its staff-carry copy");
            }
            Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(StateClip(ctrl, "Idle")).loopTime, "Idle must still loop");
            Assert.IsTrue(AnimationUtility.GetAnimationClipSettings(StateClip(ctrl, "Walk")).loopTime, "Walk must still loop");
        }

        [Test]
        public void FistLayer_ClosesOnlyTheRightHandsFingers()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Ctrl);
            AnimatorControllerLayer layer = System.Array.Find(ctrl.layers, l => l.name == "StaffHand");
            Assert.IsNotNull(layer, "StaffHand layer missing");
            Assert.AreEqual(1f, layer.defaultWeight);
            Assert.IsNotNull(layer.avatarMask);
            Assert.IsNotNull(layer.stateMachine.defaultState);
            Assert.IsNotNull(layer.stateMachine.defaultState.motion);
            int active = 0;
            for (int i = 0; i < layer.avatarMask.transformCount; i++)
            {
                if (!layer.avatarMask.GetTransformActive(i)) continue;
                active++;
                StringAssert.Contains("RightHand", layer.avatarMask.GetTransformPath(i), "only right-hand finger bones may be in the mask");
                StringAssert.DoesNotMatch("RightHand$", layer.avatarMask.GetTransformPath(i), "the hand bone itself stays with the base layer");
            }
            Assert.AreEqual(15, active, "five fingers, three joints each");
        }

        [Test]
        public void Idle_HoldsTheStaffUprightBesideTheBody_WithBothHandsClearOfTheDress()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Ctrl);
            GameObject hero = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerHero));
            try
            {
                hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                HeroClassModels models = hero.GetComponent<HeroClassModels>();
                GameObject model = models.ModelOf(CharacterClassType.Mage);
                model.SetActive(true);
                HeroWeaponMountsSO.Instance.AttachTo(model, CharacterClassType.Mage);
                Animator animator = model.GetComponentInChildren<Animator>(true);
                AnimationClip idle = StateClip(ctrl, "Idle");
                idle.SampleAnimation(animator.gameObject, idle.length * 0.5f);

                Transform hips = HeroWeaponMountsSO.FindDeep(animator.transform, "mixamorig:Hips");
                Transform right = HeroWeaponMountsSO.FindDeep(animator.transform, "mixamorig:RightHand");
                Transform left = HeroWeaponMountsSO.FindDeep(animator.transform, "mixamorig:LeftHand");
                Transform head = HeroWeaponMountsSO.FindDeep(animator.transform, "mixamorig:Head");
                float height = head.position.y;
                // The old clip had both hands 0.11 body heights from the centre line, inside the dress.
                Assert.Greater((right.position.x - hips.position.x) / height, 0.17f, "right hand must be out beside the hip");
                Assert.Greater((hips.position.x - left.position.x) / height, 0.15f, "left hand must hang clear of the dress");
                Assert.Greater((right.position.z - hips.position.z) / height, 0.04f, "the staff hand is held in front of the hip");

                Transform staff = right.Find("Weapon_MageStaff");
                Assert.IsNotNull(staff, "staff must hang on the right hand");
                Assert.Greater(Vector3.Dot(staff.up, Vector3.up), 0.97f, "staff stands upright in idle (was leaning through the body)");
                Bounds b = new Bounds(staff.position, Vector3.zero);
                foreach (Renderer r in staff.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Assert.Less(Mathf.Abs(b.min.y), 0.12f, "the staff's foot rests on the ground in idle");
            }
            finally
            {
                Object.DestroyImmediate(hero);
            }
        }
    }
}
