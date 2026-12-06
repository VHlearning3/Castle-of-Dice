using System.Linq;
using CastleOfTheD20.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>The Orc Barbarian display prefab: budget, Humanoid rig, clips on every state, axe in the right hand.</summary>
    public class OrcBarbarianAssetTests
    {
        private static GameObject Prefab => AssetDatabase.LoadAssetAtPath<GameObject>(OrcBarbarianImportSetup.Prefab);

        [Test]
        public void Prefab_IsWithinTheHeroBudget_WithOneSkinnedMesh()
        {
            Assert.IsNotNull(Prefab, OrcBarbarianImportSetup.Prefab);
            var smrs = Prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(1, smrs.Length, "one skinned mesh, one material");
            Assert.AreEqual(1, smrs[0].sharedMaterials.Length);
            Assert.IsNotNull(smrs[0].sharedMaterial.GetTexture("_BaseMap"), "albedo");
            Assert.IsNotNull(smrs[0].sharedMaterial.GetTexture("_BumpMap"), "normal map");
            int tris = (int)(smrs[0].sharedMesh.GetIndexCount(0) / 3);
            Assert.LessOrEqual(tris, 9000, "hero budget 8-9k triangles");
            Assert.AreEqual(65, smrs[0].bones.Length, "UBC skeleton");
        }

        [Test]
        public void Animator_IsHumanoid_AndEveryStateHasAClip()
        {
            var anim = Prefab.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(anim);
            Assert.IsTrue(anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman, "Humanoid avatar");
            Assert.IsFalse(anim.applyRootMotion);
            var ctrl = anim.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(ctrl, "controller");
            var states = ctrl.layers[0].stateMachine.states;
            foreach (var (state, _) in OrcBarbarianImportSetup.StateClips)
            {
                var s = states.FirstOrDefault(x => x.state.name == state).state;
                Assert.IsNotNull(s, "state " + state);
                Assert.IsNotNull(s.motion, state + " has no clip");
            }
        }

        [Test]
        public void Axe_HangsFromTheRightHand_AtModelScale()
        {
            var axe = Prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Orc_Axe");
            Assert.IsNotNull(axe, "Orc_Axe");
            Assert.AreEqual("hand_r", axe.parent.name);
            Assert.AreEqual(OrcBarbarianImportSetup.ModelScale, axe.lossyScale.x, 0.02f);
            Assert.Less(axe.localPosition.magnitude * axe.parent.lossyScale.x, 0.4f, "grip is inside the hand, not somewhere else");
        }
    }
}
