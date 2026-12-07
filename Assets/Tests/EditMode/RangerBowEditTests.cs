using CastleOfTheD20.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>The ranger's own bow: mounted in the bow hand, strung by <see cref="BowString"/>, drawn by the shot clip.</summary>
    public class RangerBowEditTests
    {
        private const string HeroPrefab = "Assets/PREFABS/Players/Hero_Ranger_Kestrel.prefab";
        private const string Controller = "Assets/Characters/Animators/Hero_Ranger_Kestrel_Animator.controller";
        private const string ShootFbx = "Assets/Characters/Heroes/Ranger_Kestrel/Ranger_BowShoot.fbx";

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        [Test]
        public void HeroPrefab_HoldsItsOwnStrungBow()
        {
            GameObject hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
            Assert.IsNotNull(hero);
            Transform bow = Find(hero.transform, "Kestrel_Bow");
            Assert.IsNotNull(bow, "Kestrel_Bow in the hero prefab");
            Assert.AreEqual("hand_l", bow.parent.name);
            Assert.IsTrue(bow.gameObject.activeSelf);
            BowString s = bow.GetComponentInChildren<BowString>(true);
            Assert.IsNotNull(s, "BowString on the bow");
            Assert.IsNotNull(s.NockTop); Assert.IsNotNull(s.NockBottom);
            Assert.IsNotNull(s.DrawPoint, "the draw hand");
            Assert.IsTrue(s.DrawPoint.name.EndsWith("_r"), "the string is pulled by the right hand, got " + s.DrawPoint.name);
            LineRenderer line = s.GetComponent<LineRenderer>();
            Assert.IsNotNull(line.sharedMaterial, "string material");
            Assert.Greater((s.NockTop.position - s.NockBottom.position).magnitude, 0.5f, "nocks at the two ends of the bow");
        }

        [Test]
        public void ShotClip_DrawsAndReleasesTheString()
        {
            AnimatorController c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            Assert.IsNotNull(c);
            bool hasParam = false;
            foreach (AnimatorControllerParameter p in c.parameters)
                if (p.name == BowString.DrawParameter && p.type == AnimatorControllerParameterType.Float) hasParam = true;
            Assert.IsTrue(hasParam, "float parameter " + BowString.DrawParameter);

            AnimationClip attack = null;
            foreach (ChildAnimatorState st in c.layers[0].stateMachine.states)
                if (st.state.name == "Attack") attack = st.state.motion as AnimationClip;
            Assert.IsNotNull(attack, "Attack state clip");
            Assert.AreEqual(ShootFbx, AssetDatabase.GetAssetPath(attack));

            AnimationCurve draw = null;
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(attack))
                if (b.propertyName == BowString.DrawParameter && b.type == typeof(Animator)) draw = AnimationUtility.GetEditorCurve(attack, b);
            Assert.IsNotNull(draw, "BowDraw curve on " + attack.name);
            float len = attack.length;
            Assert.AreEqual(0f, draw.Evaluate(0f), 0.01f, "loose at the start");
            Assert.AreEqual(1f, draw.Evaluate(len * 0.4f), 0.01f, "fully drawn in the hold");
            Assert.AreEqual(0f, draw.Evaluate(len * 0.75f), 0.01f, "loose after the release");
            Assert.AreEqual(0f, draw.Evaluate(len), 0.01f, "loose at the end");
        }
    }
}
